using System.IO;
using System.IO.Pipes;

namespace Shortcut.App.Services;

public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\Shortcut_SingleInstance_v1";
    private const string PipeName = "Shortcut_Activate_Pipe_v1";

    private Mutex? _mutex;
    private CancellationTokenSource? _cts;
    public event EventHandler? SecondInstanceLaunched;

    public bool TryAcquirePrimaryInstance()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;
            return false;
        }

        _cts = new CancellationTokenSource();
        _ = ListenForActivationAsync(_cts.Token);
        return true;
    }

    public static void SignalExistingInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(400);
            using var writer = new StreamWriter(client);
            writer.WriteLine("ACTIVATE");
            writer.Flush();
        }
        catch { }
    }

    private async Task ListenForActivationAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                using var reader = new StreamReader(server);
                string? msg = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (string.Equals(msg, "ACTIVATE", StringComparison.Ordinal))
                {
                    SecondInstanceLaunched?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(250, ct).ConfigureAwait(false);
            }
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        if (_mutex is not null)
        {
            try { _mutex.ReleaseMutex(); } catch { }
            _mutex.Dispose();
            _mutex = null;
        }
    }
}
