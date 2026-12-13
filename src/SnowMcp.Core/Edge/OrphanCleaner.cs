using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static SnowMcp.Core.Edge.NativeMethods;

namespace SnowMcp.Core.Edge;

/// <summary>
/// Ends Edge processes left over from an earlier run (design D8): every <c>msedge.exe</c> of this user whose command
/// line uses the service's profile folder. Other profiles and other users are never touched.
/// </summary>
[SupportedOSPlatform("windows")]
public static class OrphanCleaner
{
    /// <returns>Number of processes ended.</returns>
    public static int KillEdgeUsing(string profileDirectory)
    {
        var killed = 0;
        foreach (var process in Process.GetProcessesByName("msedge"))
        {
            using (process)
            {
                var commandLine = ReadCommandLine(process.Id);
                if (commandLine is null || !EdgeArguments.SameProfile(EdgeArguments.ProfileOf(commandLine), profileDirectory))
                {
                    continue;
                }

                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                    killed++;
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // Already gone, or not ours to end.
                }
            }
        }

        return killed;
    }

    /// <summary>Command line of a process of the current user, or null when it cannot be read.</summary>
    public static string? ReadCommandLine(int processId)
    {
        using var handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (handle.IsInvalid)
        {
            return null;
        }

        var size = 4096;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                var status = NtQueryInformationProcess(handle, ProcessCommandLineInformation, buffer, size, out var needed);
                if (status == StatusInfoLengthMismatch)
                {
                    size = Math.Max(needed, size * 2);
                    continue;
                }

                if (status != 0)
                {
                    return null;
                }

                // UNICODE_STRING { ushort Length; ushort MaximumLength; IntPtr Buffer } followed by the text.
                var length = Marshal.ReadInt16(buffer);
                var text = Marshal.ReadIntPtr(buffer, IntPtr.Size);
                return text == IntPtr.Zero ? null : Marshal.PtrToStringUni(text, length / 2);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return null;
    }
}
