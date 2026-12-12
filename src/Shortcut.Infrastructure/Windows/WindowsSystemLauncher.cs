using System.Diagnostics;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;

namespace Shortcut.Infrastructure.Windows;

public sealed class WindowsSystemLauncher : ISystemLauncher
{
    public Func<string, Task>? ClipboardWriteDelegate { get; set; }

    public Task<ExecutionResult> OpenTargetAsync(string target, string? arguments = null, bool runAsAdmin = false, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return Task.FromResult(ExecutionResult.Fail("Target path is empty."));
        }

        try
        {
            // Verify local file/folder paths before launching so broken links report cleanly instead of throwing dialogs
            bool isUri = target.Contains("://", StringComparison.Ordinal) ||
                         target.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase) ||
                         target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);

            if (!isUri && Path.IsPathRooted(target) && !File.Exists(target) && !Directory.Exists(target))
            {
                return Task.FromResult(ExecutionResult.Fail($"Item no longer exists at: {target}"));
            }

            var psi = new ProcessStartInfo
            {
                FileName = target,
                Arguments = arguments ?? string.Empty,
                UseShellExecute = true
            };

            if (runAsAdmin && !isUri && !Directory.Exists(target))
            {
                psi.Verb = "runas";
            }

            // Set working directory for file targets so apps resolve relative resources cleanly
            if (!isUri && File.Exists(target))
            {
                string? dir = Path.GetDirectoryName(target);
                if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                {
                    psi.WorkingDirectory = dir;
                }
            }

            Process.Start(psi);
            return Task.FromResult(ExecutionResult.Ok());
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // User canceled UAC prompt
            return Task.FromResult(ExecutionResult.Fail("Elevation was cancelled by user.", closeLauncher: false));
        }
        catch (Exception ex)
        {
            return Task.FromResult(ExecutionResult.Fail($"Unable to open target: {ex.Message}"));
        }
    }

    public Task<ExecutionResult> RevealInExplorerAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return Task.FromResult(ExecutionResult.Fail("Path is empty."));
        }

        try
        {
            if (File.Exists(path) || Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{path}\"",
                    UseShellExecute = true
                });
                return Task.FromResult(ExecutionResult.Ok());
            }

            string? parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(parent) && Directory.Exists(parent))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = parent,
                    UseShellExecute = true
                });
                return Task.FromResult(ExecutionResult.Ok());
            }

            return Task.FromResult(ExecutionResult.Fail($"Path not found: {path}"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(ExecutionResult.Fail($"Unable to open File Explorer: {ex.Message}"));
        }
    }

    public async Task<ExecutionResult> CopyTextToClipboardAsync(string text, CancellationToken cancellationToken = default)
    {
        try
        {
            if (ClipboardWriteDelegate is not null)
            {
                await ClipboardWriteDelegate(text).ConfigureAwait(false);
                return ExecutionResult.Ok("Copied to clipboard.", closeLauncher: true, copyToClipboardText: text);
            }

            // STA fallback if called outside WPF UI dispatcher
            var tcs = new TaskCompletionSource<bool>();
            var thread = new Thread(() =>
            {
                try
                {
                    System.Windows.Clipboard.SetText(text);
                    tcs.SetResult(true);
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            await tcs.Task.ConfigureAwait(false);
            return ExecutionResult.Ok("Copied to clipboard.", closeLauncher: true, copyToClipboardText: text);
        }
        catch (Exception ex)
        {
            return ExecutionResult.Fail($"Failed to copy to clipboard: {ex.Message}");
        }
    }

    public Task<ExecutionResult> LockWorkstationAsync(CancellationToken cancellationToken = default)
    {
        bool ok = NativeMethods.LockWorkStation();
        return Task.FromResult(ok
            ? ExecutionResult.Ok("Workstation locked.")
            : ExecutionResult.Fail("Could not lock the workstation."));
    }

    public Task<ExecutionResult> EmptyRecycleBinAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            uint flags = NativeMethods.SHERB_NOCONFIRMATION | NativeMethods.SHERB_NOPROGRESSUI | NativeMethods.SHERB_NOSOUND;
            uint hr = NativeMethods.SHEmptyRecycleBin(IntPtr.Zero, null, flags);
            // 0 = S_OK, 0x8000FFFF = already empty
            if (hr == 0 || hr == 0x8000FFFF)
            {
                return Task.FromResult(ExecutionResult.Ok("Recycle Bin emptied."));
            }
            return Task.FromResult(ExecutionResult.Fail($"Could not empty Recycle Bin (0x{hr:X8})."));
        }
        catch (Exception ex)
        {
            return Task.FromResult(ExecutionResult.Fail($"Could not empty Recycle Bin: {ex.Message}"));
        }
    }

    public Task<ExecutionResult> ExecutePowerActionAsync(PowerAction action, CancellationToken cancellationToken = default)
    {
        try
        {
            switch (action)
            {
                case PowerAction.Sleep:
                    NativeMethods.SetSuspendState(hibernate: false, forceCritical: false, disableWakeEvent: false);
                    return Task.FromResult(ExecutionResult.Ok("Entering sleep mode..."));

                case PowerAction.SignOut:
                    Process.Start(new ProcessStartInfo("shutdown.exe", "/l") { CreateNoWindow = true, UseShellExecute = false });
                    return Task.FromResult(ExecutionResult.Ok("Signing out..."));

                case PowerAction.Restart:
                    Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 0") { CreateNoWindow = true, UseShellExecute = false });
                    return Task.FromResult(ExecutionResult.Ok("Restarting Windows..."));

                case PowerAction.Shutdown:
                    Process.Start(new ProcessStartInfo("shutdown.exe", "/s /t 0") { CreateNoWindow = true, UseShellExecute = false });
                    return Task.FromResult(ExecutionResult.Ok("Shutting down Windows..."));

                default:
                    return Task.FromResult(ExecutionResult.Fail("Unsupported power action."));
            }
        }
        catch (Exception ex)
        {
            return Task.FromResult(ExecutionResult.Fail($"Power action failed: {ex.Message}"));
        }
    }
}
