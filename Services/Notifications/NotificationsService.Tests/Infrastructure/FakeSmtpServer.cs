using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace NotificationsService.Tests.Infrastructure;

// Najmanji SMTP server za testove odbijanja (Mailpit prima sve). Odgovor na RCPT TO i na
// kraj poruke (DATA) bira test; primljeni primaoci su u Accepted.
public sealed class FakeSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Func<string, string> _onRecipient;
    private readonly string _onData;
    private readonly Task _loop;
    private int _connections;

    public FakeSmtpServer(Func<string, string>? onRecipient = null, string onData = "250 OK")
    {
        _onRecipient = onRecipient ?? (_ => "250 OK");
        _onData = onData;
        _listener.Start();
        _loop = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public int Connections => _connections;
    public ConcurrentQueue<string> Accepted { get; } = new();

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                Interlocked.Increment(ref _connections);
                _ = ServeAsync(client);
            }
        }
        catch (OperationCanceledException)
        {
            // kraj testa
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var _ = client;
        try
        {
            using var reader = new StreamReader(client.GetStream());
            await using var writer = new StreamWriter(client.GetStream()) { NewLine = "\r\n", AutoFlush = true };
            var recipient = "";
            await writer.WriteLineAsync("220 fake");
            while (await reader.ReadLineAsync(_stop.Token) is { } line)
            {
                if (line.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase))
                {
                    recipient = line[8..].Trim().Trim('<', '>');
                    await writer.WriteLineAsync(_onRecipient(recipient));
                }
                else if (line.Equals("DATA", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("354 go");
                    while (await reader.ReadLineAsync(_stop.Token) is { } body && body != ".") { }
                    if (_onData.StartsWith('2')) Accepted.Enqueue(recipient);
                    await writer.WriteLineAsync(_onData);
                }
                else if (line.Equals("QUIT", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("221 bye");
                    return;
                }
                else
                {
                    await writer.WriteLineAsync("250 OK");
                }
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException)
        {
            // klijent je prekinuo vezu
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _loop;
        _listener.Stop();
    }
}
