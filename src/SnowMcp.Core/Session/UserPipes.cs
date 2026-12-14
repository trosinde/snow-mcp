using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace SnowMcp.Core.Session;

/// <summary>Per-user pipes and mutexes of the session service and the Manager, and server pipe creation.</summary>
[SupportedOSPlatform("windows")]
public static class UserPipes
{
    public static string Sid => WindowsIdentity.GetCurrent().User!.Value;

    public static string SessionPipe(AppPaths paths) => $"SnowMcp.Session.{Sid}{Suffix(paths)}";

    public static string SessionMutex(AppPaths paths) => $@"Local\SnowMcp.Session.{Sid}{Suffix(paths)}";

    public static string ManagerPipe(AppPaths paths) => $"SnowMcp.Manager.{Sid}{Suffix(paths)}";

    public static string ManagerMutex(AppPaths paths) => $@"Local\SnowMcp.Manager.{Sid}{Suffix(paths)}";

    private static string Suffix(AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return paths.InstanceSuffix;
    }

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
public sealed class NamedPipeConnector(string name) : IPipeConnector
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
            throw new SessionException("The pipe belongs to another user; connection refused.", ex);
        }
    }
}
