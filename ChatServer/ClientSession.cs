using System.Net.Sockets;
using System.Text;
using Chat.Protocol;

namespace ChatServer;

/// <summary>
/// Sunucu tarafındaki tek istemci oturumu. Soket okuma/yazma ve oturum meta verisini yönetir.
/// </summary>
public sealed class ClientSession : IAsyncDisposable
{
    private readonly TcpClient _client;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private int _disconnectRaised;
    private int _transportClosed;

    internal ClientSession(
        TcpClient client,
        string userName,
        StreamReader reader,
        StreamWriter writer,
        DateTimeOffset connectedAt)
    {
        _client = client;
        _reader = reader;
        _writer = writer;
        UserName = userName;
        ConnectedAt = connectedAt;
        Endpoint = client.Client.RemoteEndPoint?.ToString() ?? "bilinmiyor";
    }

    public string UserName { get; }
    public DateTimeOffset ConnectedAt { get; }
    public string Endpoint { get; }
    public bool IsConnected { get; private set; } = true;

    public event Action<ChatMessage>? MessageReceived;
    public event Action<ClientSession, string>? Disconnected;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var reason = "İstemci bağlantıyı kapattı.";

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await _reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);

                if (line is null)
                {
                    break;
                }

                if (!ChatLineCodec.TryDecode(line, out var message, out var error) || message is null)
                {
                    reason = "Geçersiz istemci iletisi: " + error;
                    break;
                }

                switch (message.Kind)
                {
                    case ChatMessageKind.Message:
                        MessageReceived?.Invoke(message);
                        break;
                    case ChatMessageKind.Leave:
                        reason = "İstemci ayrıldı.";
                        goto done;
                    case ChatMessageKind.Join:
                        // İlk JOIN bağlantı kurulurken işlendi; sonraki JOIN yok sayılır.
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            reason = "Bağlantı iptal edildi.";
        }
        catch (IOException ex)
        {
            reason = "Bağlantı koptu: " + ex.Message;
        }
        catch (SocketException ex)
        {
            reason = "Soket hatası: " + ex.Message;
        }
        catch (ObjectDisposedException)
        {
            reason = "Bağlantı kapandı.";
        }
        finally
        {
            IsConnected = false;
            await CloseAsync().ConfigureAwait(false);
            RaiseDisconnected(reason);
        }

        done:
        ;
    }

    public Task SendSystemAsync(string text) =>
        SendAsync(ChatMessage.System(text));

    public async Task SendAsync(ChatMessage message)
    {
        if (!IsConnected)
        {
            return;
        }

        var line = ChatLineCodec.Encode(message);
        await _writeLock.WaitAsync().ConfigureAwait(false);

        try
        {
            await _writer.WriteLineAsync(line).ConfigureAwait(false);
            await _writer.FlushAsync().ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public Task CloseAsync()
    {
        if (Interlocked.Exchange(ref _transportClosed, 1) == 0)
        {
            IsConnected = false;
            _writer.Dispose();
            _reader.Dispose();
            _client.Dispose();
        }

        return Task.CompletedTask;
    }

    private void RaiseDisconnected(string reason)
    {
        if (Interlocked.Exchange(ref _disconnectRaised, 1) == 0)
        {
            Disconnected?.Invoke(this, reason);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync().ConfigureAwait(false);
        _writeLock.Dispose();
    }
}
