using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using static SnowMcp.Core.Edge.NativeMethods;

namespace SnowMcp.Core.Edge;

/// <summary>
/// A process started suspended inside its own Job Object with kill-on-close (design D7), then resumed, so neither it
/// nor any child escapes the job. Only this object holds the job handle: when the service ends – also by crash or
/// <c>taskkill /F</c> – Windows closes the handle and ends every process in the job.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class EdgeProcess : IDisposable
{
    private readonly SafeFileHandle _job;
    private readonly SafeProcessHandle _process;

    private EdgeProcess(SafeFileHandle job, SafeProcessHandle process, int processId)
    {
        _job = job;
        _process = process;
        ProcessId = processId;
    }

    public int ProcessId { get; }

    public bool HasExited => WaitForSingleObject(_process, 0) == WaitObject0;

    /// <summary>Exit code of the main process; 259 (still active) while it runs.</summary>
    public uint ExitCode => GetExitCodeProcess(_process, out var code) ? code : 0;

    /// <summary>Processes still running in the job (Edge and its children).</summary>
    public int ActiveProcesses =>
        QueryInformationJobObject(_job, JobObjectBasicAccountingInformation, out var info, Marshal.SizeOf<JobBasicAccountingInformation>(), IntPtr.Zero)
            ? (int)info.ActiveProcesses
            : 0;

    public static EdgeProcess Start(string executable, string arguments)
    {
        var job = CreateJobObjectW(IntPtr.Zero, null);
        if (job.IsInvalid)
        {
            throw new Win32Exception();
        }

        try
        {
            var limits = new JobExtendedLimitInformation();
            limits.BasicLimitInformation.LimitFlags = JobObjectLimitKillOnJobClose;
            if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, ref limits, Marshal.SizeOf<JobExtendedLimitInformation>()))
            {
                throw new Win32Exception();
            }

            var startup = new StartupInfo { Cb = Marshal.SizeOf<StartupInfo>() };
            var commandLine = $"\"{executable}\" {arguments}\0".ToCharArray();
            var environment = Marshal.StringToHGlobalUni(EnvironmentBlock(Environment.GetEnvironmentVariables()));
            ProcessInformation info;
            try
            {
                if (!CreateProcessW(executable, commandLine, IntPtr.Zero, IntPtr.Zero, false, CreateSuspended | CreateUnicodeEnvironment,
                        environment, Path.GetDirectoryName(executable), ref startup, out info))
                {
                    throw new Win32Exception();
                }
            }
            finally
            {
                Marshal.FreeHGlobal(environment);
            }

            var process = new SafeProcessHandle(info.Process, true);
            using var thread = new SafeFileHandle(info.Thread, true);
            if (!AssignProcessToJobObject(job, process))
            {
                var error = new Win32Exception();
                TerminateJobObject(job, 1);

                process.Dispose();
                throw error;
            }

            if (ResumeThread(thread) == uint.MaxValue)
            {
                var error = new Win32Exception();
                TerminateJobObject(job, 1);
                process.Dispose();
                throw error;
            }

            return new EdgeProcess(job, process, info.ProcessId);
        }
        catch
        {
            job.Dispose();
            throw;
        }
    }

    /// <summary>
    /// True for variables that make a new Edge end at once: the compatibility layer a Start menu launch can leave behind
    /// (<c>__COMPAT_LAYER</c>), and the variables of a parent Edge when the app was started from inside Edge.
    /// </summary>
    internal static bool IsInheritedEdgeVariable(string name) =>
        name.Equals("__COMPAT_LAYER", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("EDGE_", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("CHROME_", StringComparison.OrdinalIgnoreCase);

    /// <summary>The environment of Edge: ours without <see cref="IsInheritedEdgeVariable"/>, as a double-null-terminated block.</summary>
    internal static string EnvironmentBlock(System.Collections.IDictionary variables)
    {
        var entries = new List<string>();
        foreach (System.Collections.DictionaryEntry entry in variables)
        {
            if (entry.Key is string name && !IsInheritedEdgeVariable(name))
            {
                entries.Add($"{name}={entry.Value}");
            }
        }

        entries.Sort(StringComparer.OrdinalIgnoreCase);
        return string.Join('\0', entries) + "\0\0";
    }

    /// <summary>Waits until the main process has ended.</summary>
    public bool WaitForExit(TimeSpan timeout) => WaitForSingleObject(_process, (uint)timeout.TotalMilliseconds) == WaitObject0;

    /// <summary>Ends every process of the job at once.</summary>
    public void Kill() => TerminateJobObject(_job, 1);

    public void Dispose()
    {
        Kill();
        _process.Dispose();
        _job.Dispose();
    }
}
