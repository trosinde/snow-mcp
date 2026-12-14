using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SnowMcp.Core.Session;

/// <summary>One request on the session pipe (design D4): <c>ping</c>, <c>status</c>, <c>stopEdge</c>, <c>forgetSession</c> or <c>call</c>.</summary>
public sealed record SessionRequest
{
    public long Id { get; init; }

    public string Op { get; init; } = "";

    public string? Method { get; init; }

    public string? Path { get; init; }

    /// <summary>JSON text of the request body, or null.</summary>
    public string? Body { get; init; }
}

/// <summary>Answer to one <see cref="SessionRequest"/>; carries never a cookie or token.</summary>
public sealed record SessionResponse
{
    public long Id { get; init; }

    public bool Ok { get; init; }

    public string? Error { get; init; }

    public int? Status { get; init; }

    public string? ContentType { get; init; }

    public string? Body { get; init; }

    /// <summary><see cref="EdgeState"/> name for <c>status</c>.</summary>
    public string? State { get; init; }

    public int? Clients { get; init; }

    public string? Host { get; init; }

    public static SessionResponse Fail(long id, string error) => new() { Id = id, Ok = false, Error = error };
}

public static class SessionOps
{
    public const string Ping = "ping";
    public const string Status = "status";
    public const string StopEdge = "stopEdge";

    /// <summary>Closes Edge and deletes the service's Edge profile folder (spec session-service "Forget the Edge session").</summary>
    public const string ForgetSession = "forgetSession";
    public const string Call = "call";
}

/// <summary>JSON lines over a stream, at most <see cref="MaxMessageBytes"/> per message.</summary>
public static class SessionProtocol
{
    public const int MaxMessageBytes = 8 * 1024 * 1024;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Serialize<T>(T message) => JsonSerializer.Serialize(message, Json);

    public static T? Deserialize<T>(string line) => JsonSerializer.Deserialize<T>(line, Json);

    public static async Task WriteAsync<T>(Stream stream, T message, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(Serialize(message) + "\n");
        if (bytes.Length > MaxMessageBytes)
        {
            throw new InvalidDataException($"Message larger than {MaxMessageBytes / (1024 * 1024)} MiB.");
        }

        await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>Reads newline-terminated UTF-8 messages; null at the end of the stream.</summary>
public sealed class SessionLineReader(Stream stream)
{
    private readonly byte[] _buffer = new byte[64 * 1024];
    private readonly ArrayBufferWriter<byte> _line = new();
    private int _start;
    private int _end;

    public async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        _line.ResetWrittenCount();
        while (true)
        {
            if (_start == _end)
            {
                _start = 0;
                _end = await stream.ReadAsync(_buffer, cancellationToken).ConfigureAwait(false);
                if (_end == 0)
                {
                    return _line.WrittenCount == 0 ? null : throw new EndOfStreamException("Message without line end.");
                }
            }

            var nl = Array.IndexOf(_buffer, (byte)'\n', _start, _end - _start);
            var take = (nl < 0 ? _end : nl) - _start;
            if (_line.WrittenCount + take > SessionProtocol.MaxMessageBytes)
            {
                throw new InvalidDataException($"Message larger than {SessionProtocol.MaxMessageBytes / (1024 * 1024)} MiB.");
            }

            _line.Write(_buffer.AsSpan(_start, take));
            _start += take;
            if (nl >= 0)
            {
                _start++;
                return Encoding.UTF8.GetString(_line.WrittenSpan);
            }
        }
    }
}
