using System.IO.Pipelines;
using System.Threading.Channels;
using SnowMcp.Core.Approval;
using SnowMcp.Core.Session;
using SnowMcp.Manager.Core.Approval;
using SnowMcp.Server;

namespace SnowMcp.Tests;

/// <summary>Connector and acceptor joined in memory: every connect hands the other end to the acceptor.</summary>
internal sealed class MemoryPipe : IPipeConnector, IStreamAcceptor
{
    private readonly Channel<Stream> _accepted = Channel.CreateUnbounded<Stream>();

    public bool Listening { get; set; } = true;

    public int Connects { get; private set; }

    public Task<Stream?> TryConnectAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        Connects++;
        if (!Listening)
        {
            return Task.FromResult<Stream?>(null);
        }

        var toServer = new Pipe();
        var toClient = new Pipe();
        _accepted.Writer.TryWrite(new SessionClientTests.Duplex(toServer.Reader.AsStream(), toClient.Writer.AsStream()));
        return Task.FromResult<Stream?>(new SessionClientTests.Duplex(toClient.Reader.AsStream(), toServer.Writer.AsStream()));
    }

    public async Task<Stream> AcceptAsync(CancellationToken cancellationToken) => await _accepted.Reader.ReadAsync(cancellationToken);
}

public sealed class ApprovalPathTests : IAsyncDisposable
{
    private readonly MemoryPipe _pipe = new();
    private readonly ApprovalHost _host;
    private readonly Channel<ApprovalRequest> _requests = Channel.CreateUnbounded<ApprovalRequest>();
    private readonly Channel<string> _closed = Channel.CreateUnbounded<string>();

    public ApprovalPathTests()
    {
        _host = new ApprovalHost(_pipe);
        _host.Requested += (_, r) => _requests.Writer.TryWrite(r);
        _host.Closed += (_, id) => _closed.Writer.TryWrite(id);
        _host.Start();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ApprovalRequest Request(string item = "Sample item") => ApprovalDemo.Sample() with { ItemName = item, Client = "" };

    private async Task<ApprovalRequest> NextRequest() => await _requests.Reader.ReadAsync(Ct).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Ct);

    [Theory]
    [InlineData(true, ApprovalOutcome.Approved)]
    [InlineData(false, ApprovalOutcome.Denied)]
    public async Task Answer_reaches_the_server(bool approved, ApprovalOutcome expected)
    {
        await using var gate = new ApprovalGate(_pipe, TimeSpan.FromMinutes(2));
        gate.SetClient("Claude Code");
        var outcome = gate.RequestAsync(Request(), Ct);
        var shown = await NextRequest();
        Assert.Equal("Claude Code", shown.Client); // named from register
        Assert.True(shown.ExpiresAt > shown.CreatedAt);
        Assert.True(await _host.AnswerAsync(shown.RequestId, approved));
        Assert.Equal(expected, await outcome.WaitAsync(TimeSpan.FromSeconds(10), Ct));
        Assert.Empty(_host.Pending);
    }

    [Fact]
    public async Task Two_servers_get_their_own_answers()
    {
        await using var a = new ApprovalGate(_pipe, TimeSpan.FromMinutes(2));
        await using var b = new ApprovalGate(_pipe, TimeSpan.FromMinutes(2));
        var ra = a.RequestAsync(Request("A"), Ct);
        var first = await NextRequest();
        var rb = b.RequestAsync(Request("B"), Ct);
        var second = await NextRequest();
        await _host.AnswerAsync(second.RequestId, true);
        await _host.AnswerAsync(first.RequestId, false);
        Assert.Equal(first.ItemName == "A" ? ApprovalOutcome.Denied : ApprovalOutcome.Approved, await ra.WaitAsync(TimeSpan.FromSeconds(10), Ct));
        Assert.Equal(second.ItemName == "B" ? ApprovalOutcome.Approved : ApprovalOutcome.Denied, await rb.WaitAsync(TimeSpan.FromSeconds(10), Ct));
    }

    [Fact]
    public async Task Timeout_sends_cancel_and_closes_the_window()
    {
        await using var gate = new ApprovalGate(_pipe, TimeSpan.FromMilliseconds(300));
        var outcome = gate.RequestAsync(Request(), Ct);
        var shown = await NextRequest();
        Assert.Equal(ApprovalOutcome.TimedOut, await outcome.WaitAsync(TimeSpan.FromSeconds(10), Ct));
        Assert.Equal(shown.RequestId, await _closed.Reader.ReadAsync(Ct).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Ct));
        Assert.False(await _host.AnswerAsync(shown.RequestId, true));
    }

    [Fact]
    public async Task No_Manager_is_refused()
    {
        _pipe.Listening = false;
        await using var gate = new ApprovalGate(_pipe, TimeSpan.FromMinutes(2));
        Assert.Equal(ApprovalOutcome.ManagerUnavailable, await gate.RequestAsync(Request(), Ct));
    }

    [Fact]
    public async Task Ended_server_closes_its_windows()
    {
        var gate = new ApprovalGate(_pipe, TimeSpan.FromMinutes(2));
        var outcome = gate.RequestAsync(Request(), Ct);
        var shown = await NextRequest();
        await gate.DisposeAsync(); // server ends: cancel is sent, the window closes
        Assert.Equal(shown.RequestId, await _closed.Reader.ReadAsync(Ct).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Ct));
        Assert.Equal(ApprovalOutcome.Denied, await outcome.WaitAsync(TimeSpan.FromSeconds(10), Ct));
    }

    [Fact]
    public async Task Manager_gone_gives_unavailable()
    {
        await using var gate = new ApprovalGate(_pipe, TimeSpan.FromMinutes(2));
        var outcome = gate.RequestAsync(Request(), Ct);
        await NextRequest();
        await _host.DisposeAsync(); // Manager ends
        Assert.Equal(ApprovalOutcome.ManagerUnavailable, await outcome.WaitAsync(TimeSpan.FromSeconds(10), Ct));
    }

    [Fact]
    public async Task Exit_denies_all()
    {
        await using var gate = new ApprovalGate(_pipe, TimeSpan.FromMinutes(2));
        var outcome = gate.RequestAsync(Request(), Ct);
        await NextRequest();
        await _host.DenyAllAsync();
        Assert.Equal(ApprovalOutcome.Denied, await outcome.WaitAsync(TimeSpan.FromSeconds(10), Ct));
    }

    [Fact]
    public async Task Show_reaches_the_Manager()
    {
        var shown = new TaskCompletionSource();
        _host.ShowRequested += (_, _) => shown.TrySetResult();
        Assert.True(await ManagerShow.SendAsync(_pipe, Ct));
        await shown.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
    }

    [Fact]
    public async Task Demo_prints_the_outcome()
    {
        _pipe.Listening = false;
        await using var gate = new ApprovalGate(_pipe, TimeSpan.FromMinutes(2));
        using var error = new StringWriter();
        Assert.Equal(1, await ApprovalDemo.RunAsync(gate, error, Ct));
        Assert.Equal("Snow MCP Manager is not running – approval not possible.", error.ToString().Trim());
    }

    public async ValueTask DisposeAsync() => await _host.DisposeAsync();
}

public class ApprovalTextTests
{
    [Fact]
    public void Outcome_texts()
    {
        Assert.Equal("Denied by the user.", ApprovalTexts.Of(ApprovalOutcome.Denied, TimeSpan.FromMinutes(2)));
        Assert.Equal("No answer – denied after 2 minutes.", ApprovalTexts.Of(ApprovalOutcome.TimedOut, TimeSpan.FromMinutes(2)));
        Assert.Equal("No answer – denied after 3 seconds.", ApprovalTexts.Of(ApprovalOutcome.TimedOut, TimeSpan.FromSeconds(3)));
        Assert.Equal("Snow MCP Manager is not running – approval not possible.", ApprovalTexts.Of(ApprovalOutcome.ManagerUnavailable, TimeSpan.FromMinutes(2)));
    }

    [Fact]
    public void Window_texts()
    {
        var time = new ManualTimeProvider();
        var now = time.GetUtcNow();
        var vm = new ApprovalViewModel(ApprovalDemo.Sample() with { Client = "Claude Code", CreatedAt = now, ExpiresAt = now + TimeSpan.FromSeconds(102) }, time);
        Assert.Equal("Claude Code wants to order «Sample item» for Max Muster", vm.Title);
        Assert.Equal("Denied in 1:42", vm.Countdown);
        Assert.Equal(new FormValue("Rule", "Ask, set on the item"), vm.Rows[1]);
        Assert.Equal(new FormValue("Ordered as", "You, through your sign-in"), vm.Rows[2]);
        time.Advance(TimeSpan.FromMinutes(5));
        Assert.True(vm.Expired);
        Assert.Equal("Denied in 0:00", vm.Countdown);
    }

    [Fact]
    public void Demo_holds_placeholder_data_only()
    {
        var s = ApprovalDemo.Sample();
        Assert.StartsWith("https://snow.example.local/", s.ItemUrl, StringComparison.Ordinal);
        Assert.Equal("Max Muster", s.Person);
    }

    [Fact]
    public void Approval_timeout_from_testing_settings()
    {
        using var doc = System.Text.Json.JsonDocument.Parse("""{ "instanceUrl": "https://snow.example.local", "testing": { "approvalSeconds": 3 } }""");
        Assert.Equal(TimeSpan.FromSeconds(3), SnowSettings.Parse(doc.RootElement).Timing.Approval);
        Assert.Equal(TimeSpan.FromMinutes(2), SnowSettings.Empty.Timing.Approval);
    }
}
