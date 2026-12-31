using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;

namespace DynamicWallpaper.App.Shell;

/// <summary>Carries commands from a second copy of the app to the one already running.</summary>
internal sealed class CommandPipe : IDisposable
{
    // One per signed-in session, so fast user switching does not mix them up.
    static string Name
    {
        get
        {
            using var current = Process.GetCurrentProcess();
            return "DynamicWallpaper.Commands." + current.SessionId;
        }
    }

    readonly CancellationTokenSource stop = new();

    /// <param name="received">Called on a background thread.</param>
    public CommandPipe(Action<AppCommand> received) => _ = ListenAsync(received, stop.Token);

    static async Task ListenAsync(Action<AppCommand> received, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(stop);
                using var reader = new StreamReader(server);
                using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop);
                patience.CancelAfter(5000);
                var line = await reader.ReadLineAsync(patience.Token);
                if (line is not null && JsonSerializer.Deserialize<AppCommand>(line) is { } command) received(command);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                Log.Write("Command failed: " + e.Message);
                await Task.Delay(1000, CancellationToken.None);
            }
        }
    }

    /// <summary>False if the running copy did not take it.</summary>
    public static bool Send(AppCommand command)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", Name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(5000);
            using var writer = new StreamWriter(client);
            writer.WriteLine(JsonSerializer.Serialize(command));
            return true;
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
        {
            Log.Write("Could not reach the running copy: " + e.Message);
            return false;
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        stop.Dispose();
    }
}
