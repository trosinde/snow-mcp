using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using SnowMcp.Core;
using SnowMcp.Core.Session;

namespace SnowMcp.Server;

/// <summary>Names and pipe creation of the per-user session service (design D3).</summary>
[SupportedOSPlatform("windows")]
internal static class SessionPipe
{
    public static string Sid => WindowsIdentity.GetCurrent().User!.Value;

    public static string PipeName(AppPaths paths) => $"SnowMcp.Session.{Sid}{paths.InstanceSuffix}";

    public static string MutexName(AppPaths paths) => $@"Local\SnowMcp.Session.{Sid}{paths.InstanceSuffix}";

    /// <summary>
    /// Server end: local only, own user only, through the ACL (the own SID allowed, network logons denied).
    /// <see cref="PipeOptions.CurrentUserOnly"/> is set on the client side, which checks the pipe owner.
    /// </summary>
    public static NamedPipeServerStream CreateServer(string name)
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        return NamedPipeServerStreamAcl.Create(
            name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous, 0, 0, security);
    }
}

/// <summary>Client end of the pipe.</summary>
[SupportedOSPlatform("windows")]
internal sealed class NamedPipeConnector(string name) : IPipeConnector
{
    public async Task<Stream?> TryConnectAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(timeout, cancellationToken).ConfigureAwait(false);
            return pipe;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            return null;
        }
        catch (UnauthorizedAccessException ex)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw new SessionException("The session pipe belongs to another user; connection refused.", ex);
        }
    }
}
