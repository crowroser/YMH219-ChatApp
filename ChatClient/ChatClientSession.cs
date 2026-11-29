using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using Chat.Protocol;

namespace ChatClient;

/// <summary>
/// İstemci tarafındaki TCP oturumu. Bağlanma, satır okuma/yazma ve kopma bildirimini yönetir.
/// Arayüz güncellemesi yapmaz; olayları form tarafına taşır.
/// </summary>
public sealed class ChatClientSession : IAsyncDisposable
{
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private TcpClient? _client;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private CancellationTokenSource? _cancellation;
    private Task? _readTask;
    private int _disconnectRaised;
    private int _transportClosed;
    private int _disposed;
    private volatile bool _explicitDisconnect;

    public string UserName { get; private set; } = string.Empty;
    public bool IsConnected { get; private set; }

    public event Action<ChatMessage>? MessageReceived;
    public event Action<string>? Disconnected;

    public async Task ConnectAsync(string host, int port, string userName)
    {
        if (IsConnected)
        {
            throw new InvalidOperationException("Zaten bağlısınız.");
        }

        if (!ChatValidation.IsValidHost(host))
        {
            throw new ArgumentException("Sunucu adresi boş olamaz veya çok uzun.", nameof(host));
        }

        if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "Port 1 ile 65535 arasında olmalıdır.");
        }

        if (!ChatValidation.IsValidUserName(userName))
        {
            throw new ArgumentException(
                $"Kullanıcı adı 1-{ChatValidation.MaxUserNameLength} karakter olmalıdır.",
                nameof(userName));
        }

        UserName = userName.Trim();
        _client = new TcpClient();

        try
        {
            await _client.ConnectAsync(host, port).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            _client.NoDelay = true;

            var stream = _client.GetStream();
            _reader = new StreamReader(stream, new UTF8Encoding(false), false, 4096, leaveOpen: true);
            _writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true)
            {
                AutoFlush = true,
                NewLine = "\n"
            };

            IsConnected = true;
            await SendAsync(ChatMessage.Join(UserName)).ConfigureAwait(false);

            _cancellation = new CancellationTokenSource();
            _readTask = ReadLoopAsync(_cancellation.Token);
        }
        catch
        {
            await DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async Task SendMessageAsync(string text)
    {
        if (!IsConnected)
        {
            throw new InvalidOperationException("Bağlı değil.");
        }

        if (!ChatValidation.IsValidMessage(text))
        {
            throw new ArgumentException(
                $"Mesaj boş olamaz ve {ChatValidation.MaxMessageLength} karakteri aşamaz.",
                nameof(text));
        }

        await SendAsync(ChatMessage.Chat(UserName, text.Trim())).ConfigureAwait(false);
    }

    public async Task DisconnectAsync()
    {
        if (!IsConnected)
        {
            return;
        }

        _explicitDisconnect = true;

        try
        {
            await SendAsync(ChatMessage.Leave(UserName)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or InvalidOperationException)
        {
            Debug.WriteLine("Ayrılma iletisi gönderilemedi: " + ex.Message);
        }

        _cancellation?.Cancel();
        CloseTransport();
        IsConnected = false;

        if (_readTask is not null)
        {
            try
            {
                await _readTask.ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException or SocketException)
            {
                Debug.WriteLine("Okuma döngüsü kapatılırken: " + ex.Message);
            }
        }
    }

    private async Task SendAsync(ChatMessage message)
    {
        if (_writer is null)
        {
            throw new InvalidOperationException("Bağlantı hazır değil.");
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

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        var reason = "Sunucu bağlantıyı kapattı.";

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await _reader!.ReadLineAsync(cancellationToken).ConfigureAwait(false);

                if (line is null)
                {
                    break;
                }

                if (!ChatLineCodec.TryDecode(line, out var message, out var error) || message is null)
                {
                    reason = "Sunucudan geçersiz ileti geldi: " + error;
                    break;
                }

                if (message.Kind is ChatMessageKind.System or ChatMessageKind.Message or ChatMessageKind.Leave)
                {
                    MessageReceived?.Invoke(message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            return;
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
            return;
        }
        finally
        {
            if (!_explicitDisconnect && Interlocked.Exchange(ref _disconnectRaised, 1) == 0)
            {
                IsConnected = false;
                Disconnected?.Invoke(reason);
            }
        }
    }

    private void CloseTransport()
    {
        if (Interlocked.Exchange(ref _transportClosed, 1) != 0)
        {
            return;
        }

        _writer?.Dispose();
        _reader?.Dispose();
        _client?.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _explicitDisconnect = true;
        IsConnected = false;
        _cancellation?.Cancel();
        CloseTransport();

        if (_readTask is not null)
        {
            try
            {
                await _readTask.ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException or SocketException)
            {
                Debug.WriteLine("Okuma döngüsü kapatılırken: " + ex.Message);
            }
        }

        _cancellation?.Dispose();
        _writeLock.Dispose();
    }
}
