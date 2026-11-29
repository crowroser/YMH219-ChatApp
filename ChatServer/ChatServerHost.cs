using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Chat.Protocol;

namespace ChatServer;

/// <summary>
/// TCP dinleyicisini, tek istemci kuralını ve oturum yaşam döngüsünü yönetir.
/// Aynı anda yalnızca bir istemci kabul edilir; ikinci istemciye ret iletisi yazılıp soket kapatılır.
/// </summary>
public sealed class ChatServerHost : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _connectionGate = new(1, 1);
    private TcpListener? _listener;
    private CancellationTokenSource? _cancellation;
    private Task? _acceptTask;
    private ClientSession? _session;
    private int _disposed;

    public bool IsRunning { get; private set; }
    public int Port { get; private set; }

    public ClientSession? CurrentClient
    {
        get
        {
            lock (_gate)
            {
                return _session;
            }
        }
    }

    public event Action<string>? Log;
    public event Action<ClientSession?>? ClientChanged;
    public event Action<ChatMessage>? MessageReceived;

    public void Start(int port)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("Sunucu zaten çalışıyor.");
        }

        if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "Port 1 ile 65535 arasında olmalıdır.");
        }

        var listener = new TcpListener(IPAddress.Any, port);
        listener.Start();

        _listener = listener;
        Port = port;
        _cancellation = new CancellationTokenSource();
        IsRunning = true;

        Log?.Invoke($"Sunucu {port} portunda dinlemeye başladı.");
        _acceptTask = AcceptLoopAsync(listener, _cancellation.Token);
    }

    public async Task StopAsync()
    {
        if (!IsRunning && _listener is null)
        {
            return;
        }

        IsRunning = false;
        var listener = _listener;
        var cancellation = _cancellation;
        var acceptTask = _acceptTask;

        cancellation?.Cancel();

        try
        {
            listener?.Stop();
        }
        catch (SocketException ex)
        {
            Debug.WriteLine("Dinleyici durdurulurken soket hatası: " + ex.Message);
        }

        var session = CurrentClient;
        if (session is not null)
        {
            await session.CloseAsync().ConfigureAwait(false);
        }

        try
        {
            if (acceptTask is not null)
            {
                await acceptTask.ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Beklenen iptal.
        }
        catch (ObjectDisposedException)
        {
            // Dinleyici kapandı.
        }
        catch (SocketException ex)
        {
            Debug.WriteLine("Kabul döngüsü kapanırken soket hatası: " + ex.Message);
        }

        lock (_gate)
        {
            _session = null;
        }

        cancellation?.Dispose();
        _listener = null;
        _cancellation = null;
        _acceptTask = null;

        Log?.Invoke("Sunucu durduruldu.");
        ClientChanged?.Invoke(null);
    }

    public async Task SendSystemToClientAsync(string text)
    {
        var session = CurrentClient;
        if (session is null || !session.IsConnected)
        {
            throw new InvalidOperationException("Bağlı istemci yok.");
        }

        await session.SendSystemAsync(text).ConfigureAwait(false);
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;

            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                Log?.Invoke("Bağlantı kabul edilemedi: " + ex.Message);
                continue;
            }

            _ = HandleClientAsync(client, cancellationToken);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        client.NoDelay = true;
        StreamReader? reader = null;
        StreamWriter? writer = null;

        try
        {
            var stream = client.GetStream();
            reader = new StreamReader(stream, new UTF8Encoding(false), false, 4096, leaveOpen: true);
            writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true)
            {
                AutoFlush = true,
                NewLine = "\n"
            };

            var firstLine = await ReadLineWithTimeoutAsync(reader, TimeSpan.FromSeconds(5), cancellationToken)
                .ConfigureAwait(false);

            if (firstLine is null)
            {
                Log?.Invoke("Katılma isteği zaman aşımına uğradı.");
                return;
            }

            if (!ChatLineCodec.TryDecode(firstLine, out var join, out var error) ||
                join is null ||
                join.Kind != ChatMessageKind.Join)
            {
                await RejectAsync(writer, "Geçersiz katılma isteği.").ConfigureAwait(false);
                Log?.Invoke("Geçersiz katılma isteği reddedildi: " + error);
                return;
            }

            ClientSession? session = null;
            await _connectionGate.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                var existing = CurrentClient;
                if (existing is not null && existing.IsConnected)
                {
                    await RejectAsync(writer, "Sunucu dolu. Aynı anda yalnızca bir istemci bağlanabilir.")
                        .ConfigureAwait(false);
                    Log?.Invoke($"İkinci istemci reddedildi: {client.Client.RemoteEndPoint}");
                    return;
                }

                session = new ClientSession(client, join.User, reader, writer, DateTimeOffset.Now);
                session.MessageReceived += OnSessionMessage;
                session.Disconnected += OnSessionDisconnected;

                lock (_gate)
                {
                    _session = session;
                }

                reader = null;
                writer = null;

                ClientChanged?.Invoke(session);
                Log?.Invoke($"{session.UserName} bağlandı ({session.Endpoint}).");
            }
            finally
            {
                _connectionGate.Release();
            }

            if (session is null)
            {
                return;
            }

            try
            {
                await session.SendSystemAsync($"Hoş geldiniz {session.UserName}. Sunucuya bağlandınız.")
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
            {
                Log?.Invoke("Karşılama iletisi gönderilemedi: " + ex.Message);
            }

            await session.RunAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Sunucu durduruluyor.
        }
        catch (IOException ex)
        {
            Log?.Invoke("İstemci bağlantısı okunamadı: " + ex.Message);
        }
        catch (SocketException ex)
        {
            Log?.Invoke("İstemci soket hatası: " + ex.Message);
        }
        catch (ObjectDisposedException)
        {
            // Bağlantı kapandı.
        }
        finally
        {
            writer?.Dispose();
            reader?.Dispose();
            client.Dispose();
        }
    }

    private void OnSessionMessage(ChatMessage message)
    {
        Log?.Invoke($"[{message.Timestamp.ToLocalTime():HH:mm:ss}] {message.User}: {message.Text}");
        MessageReceived?.Invoke(message);
    }

    private void OnSessionDisconnected(ClientSession session, string reason)
    {
        bool cleared;

        lock (_gate)
        {
            cleared = ReferenceEquals(_session, session);
            if (cleared)
            {
                _session = null;
            }
        }

        if (cleared)
        {
            ClientChanged?.Invoke(null);
            Log?.Invoke($"{session.UserName} ayrıldı: {reason}");
        }
    }

    private static async Task<string?> ReadLineWithTimeoutAsync(
        StreamReader reader,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            return await reader.ReadLineAsync(timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private static async Task RejectAsync(StreamWriter writer, string text)
    {
        try
        {
            await writer.WriteLineAsync(ChatLineCodec.Encode(ChatMessage.System(text))).ConfigureAwait(false);
            await writer.FlushAsync().ConfigureAwait(false);
        }
        catch (IOException ex)
        {
            Debug.WriteLine("Ret iletisi yazılamadı: " + ex.Message);
        }
        catch (ObjectDisposedException ex)
        {
            Debug.WriteLine("Ret iletisi yazılamadı: " + ex.Message);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await StopAsync().ConfigureAwait(false);
        _connectionGate.Dispose();
    }
}
