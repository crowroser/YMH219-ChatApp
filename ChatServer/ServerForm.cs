using System.Diagnostics;
using System.Net.Sockets;

namespace ChatServer;

public sealed class ServerForm : Form
{
    private readonly ChatServerHost _server = new();
    private readonly TextBox _portBox;
    private readonly Button _startButton;
    private readonly Button _stopButton;
    private readonly Label _statusLabel;
    private readonly Label _clientNameLabel;
    private readonly Label _clientEndpointLabel;
    private readonly Label _clientTimeLabel;
    private readonly TextBox _broadcastBox;
    private readonly Button _broadcastButton;
    private readonly ListBox _logList;

    public ServerForm()
    {
        Text = "YMH219 - Sohbet Sunucusu";
        ClientSize = new Size(800, 640);
        MinimumSize = new Size(700, 540);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(244, 247, 250);

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 78,
            BackColor = Color.White,
            Padding = new Padding(22, 14, 22, 10)
        };
        header.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "Sohbet Sunucusu",
            Font = new Font("Segoe UI", 18f, FontStyle.Bold),
            ForeColor = Color.FromArgb(28, 42, 58),
            Location = new Point(20, 12)
        });
        header.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "Tek istemci kabul eden yerel TCP sunucusu. Varsayılan uç: 127.0.0.1:5050",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(95, 110, 125),
            Location = new Point(22, 48)
        });

        var connectionPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = Color.FromArgb(244, 247, 250),
            Padding = new Padding(20, 12, 20, 10)
        };

        connectionPanel.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "Port:",
            Location = new Point(20, 23),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(50, 65, 80)
        });

        _portBox = new TextBox
        {
            Location = new Point(68, 20),
            Size = new Size(80, 26),
            Font = new Font("Consolas", 10f, FontStyle.Regular),
            Text = "5050"
        };

        _startButton = CreateButton("Başlat", 170, 16, 100, Color.FromArgb(46, 160, 92));
        _stopButton = CreateButton("Durdur", 280, 16, 100, Color.FromArgb(205, 76, 76));

        _statusLabel = new Label
        {
            AutoSize = false,
            Location = new Point(400, 20),
            Size = new Size(360, 24),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(190, 65, 65),
            Text = "Sunucu durduruldu",
            TextAlign = ContentAlignment.MiddleLeft
        };

        connectionPanel.Controls.Add(_portBox);
        connectionPanel.Controls.Add(_startButton);
        connectionPanel.Controls.Add(_stopButton);
        connectionPanel.Controls.Add(_statusLabel);

        var clientGroup = new GroupBox
        {
            Dock = DockStyle.Top,
            Height = 164,
            Text = "Bağlı İstemci",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(45, 60, 75),
            Padding = new Padding(16, 10, 16, 10),
            Margin = new Padding(20, 0, 20, 0)
        };

        _clientNameLabel = CreateInfoLabel("İstemci: -", 18, 28);
        _clientEndpointLabel = CreateInfoLabel("Uç nokta: -", 18, 54);
        _clientTimeLabel = CreateInfoLabel("Bağlanma: -", 18, 80);

        _broadcastBox = new TextBox
        {
            Location = new Point(18, 112),
            Size = new Size(520, 26),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            PlaceholderText = "İstemciye sistem duyurusu yazın..."
        };

        _broadcastButton = CreateButton("İstemciye Gönder", 550, 108, 160, Color.FromArgb(45, 108, 180));
        _broadcastButton.Enabled = false;

        clientGroup.Controls.Add(_clientNameLabel);
        clientGroup.Controls.Add(_clientEndpointLabel);
        clientGroup.Controls.Add(_clientTimeLabel);
        clientGroup.Controls.Add(_broadcastBox);
        clientGroup.Controls.Add(_broadcastButton);

        var logHost = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20, 0, 20, 18),
            BackColor = Color.FromArgb(244, 247, 250)
        };

        var logGroup = new GroupBox
        {
            Dock = DockStyle.Fill,
            Text = "Olay Günlüğü",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(45, 60, 75),
            Padding = new Padding(12, 10, 12, 12)
        };

        _logList = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 9.5f, FontStyle.Regular),
            BackColor = Color.White,
            ForeColor = Color.FromArgb(35, 45, 55),
            BorderStyle = BorderStyle.FixedSingle,
            HorizontalScrollbar = true,
            IntegralHeight = false
        };

        logGroup.Controls.Add(_logList);
        logHost.Controls.Add(logGroup);

        Controls.Add(logHost);
        Controls.Add(clientGroup);
        Controls.Add(connectionPanel);
        Controls.Add(header);

        _startButton.Click += StartButton_Click;
        _stopButton.Click += StopButton_Click;
        _broadcastButton.Click += BroadcastButton_Click;

        _server.Log += text => RunOnUi(() => AppendLog(text));
        _server.ClientChanged += session => RunOnUi(() => UpdateClient(session));

        connectionPanel.Resize += (_, _) => _statusLabel.Width = Math.Max(200, connectionPanel.ClientSize.Width - 420);
        FormClosing += ServerForm_FormClosing;
        FormClosed += (_, _) => _server.DisposeAsync().AsTask().GetAwaiter().GetResult();
        SetRunning(false);
    }

    private static Button CreateButton(string text, int x, int y, int width, Color backColor)
    {
        var button = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            TabStop = false,
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private static void SetButtonEnabled(Button button, bool enabled, Color activeColor)
    {
        button.Enabled = enabled;
        button.BackColor = enabled ? activeColor : Color.FromArgb(190, 198, 205);
        button.ForeColor = enabled ? Color.White : Color.FromArgb(120, 130, 140);
    }

    private static Label CreateInfoLabel(string text, int x, int y)
    {
        return new Label
        {
            AutoSize = true,
            Text = text,
            Location = new Point(x, y),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(55, 70, 85)
        };
    }

    private void StartButton_Click(object? sender, EventArgs e)
    {
        if (_server.IsRunning)
        {
            return;
        }

        if (!int.TryParse(_portBox.Text.Trim(), out var port) || port is < 1 or > 65535)
        {
            SetStatus("Geçerli bir port girin (1-65535).", Color.FromArgb(205, 76, 76));
            MessageBox.Show(
                this,
                "Port 1 ile 65535 arasında bir sayı olmalıdır.",
                "Geçersiz port",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            _portBox.Focus();
            return;
        }

        try
        {
            _server.Start(port);
            SetRunning(true);
        }
        catch (SocketException ex)
        {
            SetStatus("Port kullanılamıyor.", Color.FromArgb(205, 76, 76));
            MessageBox.Show(
                this,
                "Sunucu başlatılamadı. Port başka bir uygulama tarafından kullanılıyor olabilir.\n\n" + ex.Message,
                "Sunucu hatası",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException)
        {
            SetStatus("Sunucu başlatılamadı.", Color.FromArgb(205, 76, 76));
            MessageBox.Show(this, ex.Message, "Sunucu hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void StopButton_Click(object? sender, EventArgs e)
    {
        if (!_server.IsRunning)
        {
            return;
        }

        SetButtonEnabled(_stopButton, false, Color.FromArgb(205, 76, 76));
        SetStatus("Durduruluyor...", Color.FromArgb(190, 140, 40));

        try
        {
            await _server.StopAsync();
        }
        catch (Exception ex) when (ex is SocketException or IOException)
        {
            SetStatus("Durdurma hatası: " + ex.Message, Color.FromArgb(205, 76, 76));
        }

        SetRunning(false);
        UpdateClient(null);
    }

    private async void BroadcastButton_Click(object? sender, EventArgs e)
    {
        var text = _broadcastBox.Text.Trim();
        if (text.Length == 0)
        {
            SetStatus("Duyuru metni boş olamaz.", Color.FromArgb(190, 140, 40));
            _broadcastBox.Focus();
            return;
        }

        try
        {
            await _server.SendSystemToClientAsync(text);
            _broadcastBox.Clear();
            SetStatus("Duyuru gönderildi.", Color.FromArgb(46, 140, 82));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or SocketException or ObjectDisposedException)
        {
            SetStatus("Duyuru gönderilemedi: " + ex.Message, Color.FromArgb(205, 76, 76));
        }
        finally
        {
            _broadcastBox.Focus();
        }
    }

    private void SetRunning(bool running)
    {
        SetButtonEnabled(_startButton, !running, Color.FromArgb(46, 160, 92));
        SetButtonEnabled(_stopButton, running, Color.FromArgb(205, 76, 76));
        _portBox.Enabled = !running;

        if (running)
        {
            _statusLabel.Text = $"Dinliyor - port {_server.Port}";
            _statusLabel.ForeColor = Color.FromArgb(36, 145, 80);
        }
        else
        {
            _statusLabel.Text = "Sunucu durduruldu";
            _statusLabel.ForeColor = Color.FromArgb(190, 65, 65);
        }
    }

    private void UpdateClient(ClientSession? session)
    {
        if (session is null)
        {
            _clientNameLabel.Text = "İstemci: -";
            _clientEndpointLabel.Text = "Uç nokta: -";
            _clientTimeLabel.Text = "Bağlanma: -";
            SetButtonEnabled(_broadcastButton, false, Color.FromArgb(45, 108, 180));
            return;
        }

        _clientNameLabel.Text = "İstemci: " + session.UserName;
        _clientEndpointLabel.Text = "Uç nokta: " + session.Endpoint;
        _clientTimeLabel.Text = "Bağlanma: " + session.ConnectedAt.ToString("dd.MM.yyyy HH:mm:ss");
        SetButtonEnabled(_broadcastButton, session.IsConnected, Color.FromArgb(45, 108, 180));
    }

    private void AppendLog(string text)
    {
        var oneLine = text.Replace("\r", " ").Replace("\n", " ");
        _logList.Items.Add($"[{DateTime.Now:HH:mm:ss}] {oneLine}");
        _logList.TopIndex = Math.Max(0, _logList.Items.Count - 1);
    }

    private void SetStatus(string text, Color color)
    {
        _statusLabel.Text = text;
        _statusLabel.ForeColor = color;
    }

    private void RunOnUi(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine("Arayüz güncellemesi kuyruğa alınamadı: " + ex.Message);
            }
        }
        else
        {
            action();
        }
    }

    private void ServerForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_server.IsRunning)
        {
            return;
        }

        try
        {
            _server.StopAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is SocketException or IOException)
        {
            Debug.WriteLine("Sunucu kapatılırken hata: " + ex.Message);
        }
    }

    internal void PrepareCapture()
    {
        _portBox.Text = "5050";
        SetRunning(true);
        _statusLabel.Text = "Dinliyor - port 5050";
        _clientNameLabel.Text = "İstemci: Ayşe";
        _clientEndpointLabel.Text = "Uç nokta: 127.0.0.1:52431";
        _clientTimeLabel.Text = "Bağlanma: 29.11.2026 11:04:12";
        SetButtonEnabled(_broadcastButton, true, Color.FromArgb(45, 108, 180));
        _broadcastBox.Text = "Ders sunucusu çalışıyor.";
        _logList.Items.Clear();
        AppendLog("Sunucu 5050 portunda dinlemeye başladı.");
        AppendLog("Ayşe bağlandı (127.0.0.1:52431).");
        AppendLog("[11:04:20] Ayşe: Merhaba, sunucu çalışıyor mu?");
        AppendLog("[11:04:26] Ayşe: İki yönlü mesaj testi tamam.");
    }
}
