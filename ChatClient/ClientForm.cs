using System.Diagnostics;
using System.Net.Sockets;
using Chat.Protocol;

namespace ChatClient;

public sealed class ClientForm : Form
{
    private readonly TextBox _ipBox;
    private readonly TextBox _portBox;
    private readonly TextBox _userBox;
    private readonly Button _connectButton;
    private readonly Button _disconnectButton;
    private readonly Label _statusLabel;
    private readonly ListBox _messageList;
    private readonly TextBox _messageBox;
    private readonly Button _sendButton;

    private ChatClientSession? _session;
    private bool _closing;

    public ClientForm()
    {
        Text = "YMH219 - Sohbet İstemcisi";
        ClientSize = new Size(820, 660);
        MinimumSize = new Size(720, 540);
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
            Text = "Sohbet İstemcisi",
            Font = new Font("Segoe UI", 18f, FontStyle.Bold),
            ForeColor = Color.FromArgb(28, 42, 58),
            Location = new Point(20, 12)
        });
        header.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "Yerel ağdaki bir sunucuya bağlanın. Varsayılan uç: 127.0.0.1:5050",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(95, 110, 125),
            Location = new Point(22, 48)
        });

        var connectionPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 92,
            BackColor = Color.FromArgb(244, 247, 250),
            Padding = new Padding(20, 12, 20, 10)
        };

        connectionPanel.Controls.Add(CreateFieldLabel("IP:", 20, 23));
        _ipBox = CreateTextBox("127.0.0.1", 50, 20, 130);
        connectionPanel.Controls.Add(_ipBox);

        connectionPanel.Controls.Add(CreateFieldLabel("Port:", 196, 23));
        _portBox = CreateTextBox("5050", 240, 20, 70);
        connectionPanel.Controls.Add(_portBox);

        connectionPanel.Controls.Add(CreateFieldLabel("Kullanıcı:", 326, 23));
        _userBox = CreateTextBox("Ayşe", 400, 20, 140);
        connectionPanel.Controls.Add(_userBox);

        _connectButton = CreateButton("Bağlan", 560, 16, 90, Color.FromArgb(46, 160, 92));
        _disconnectButton = CreateButton("Bağlantıyı Kes", 660, 16, 120, Color.FromArgb(205, 76, 76));

        _statusLabel = new Label
        {
            AutoSize = false,
            Location = new Point(20, 58),
            Size = new Size(780, 20),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(190, 65, 65),
            Text = "Bağlı değil",
            TextAlign = ContentAlignment.MiddleLeft
        };

        connectionPanel.Controls.Add(_connectButton);
        connectionPanel.Controls.Add(_disconnectButton);
        connectionPanel.Controls.Add(_statusLabel);

        var messageHost = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20, 0, 20, 0),
            BackColor = Color.FromArgb(244, 247, 250)
        };

        var messageGroup = new GroupBox
        {
            Dock = DockStyle.Fill,
            Text = "Mesajlar",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(45, 60, 75),
            Padding = new Padding(12, 10, 12, 12)
        };

        _messageList = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 9.5f, FontStyle.Regular),
            BackColor = Color.White,
            ForeColor = Color.FromArgb(35, 45, 55),
            BorderStyle = BorderStyle.FixedSingle,
            HorizontalScrollbar = true,
            IntegralHeight = false
        };

        messageGroup.Controls.Add(_messageList);
        messageHost.Controls.Add(messageGroup);

        var composePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 68,
            Padding = new Padding(20, 12, 20, 12),
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.FromArgb(244, 247, 250)
        };
        composePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        composePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100f));

        _messageBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10f, FontStyle.Regular),
            PlaceholderText = "Mesajınızı yazın...",
            Margin = new Padding(0, 0, 10, 0)
        };

        _sendButton = new Button
        {
            Dock = DockStyle.Fill,
            Text = "Gönder",
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(45, 108, 180),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Enabled = false,
            Cursor = Cursors.Hand,
            Margin = new Padding(0)
        };
        _sendButton.FlatAppearance.BorderSize = 0;

        composePanel.Controls.Add(_messageBox, 0, 0);
        composePanel.Controls.Add(_sendButton, 1, 0);

        Controls.Add(messageHost);
        Controls.Add(composePanel);
        Controls.Add(connectionPanel);
        Controls.Add(header);

        _connectButton.Click += ConnectButton_Click;
        _disconnectButton.Click += DisconnectButton_Click;
        _sendButton.Click += SendButton_Click;
        _messageBox.KeyDown += MessageBox_KeyDown;
        FormClosing += ClientForm_FormClosing;

        connectionPanel.Resize += (_, _) => _statusLabel.Width = Math.Max(300, connectionPanel.ClientSize.Width - 40);
        SetConnected(false);
    }

    private static void SetButtonEnabled(Button button, bool enabled, Color activeColor)
    {
        button.Enabled = enabled;
        button.BackColor = enabled ? activeColor : Color.FromArgb(190, 198, 205);
        button.ForeColor = enabled ? Color.White : Color.FromArgb(120, 130, 140);
    }

    private static Label CreateFieldLabel(string text, int x, int y)
    {
        return new Label
        {
            AutoSize = true,
            Text = text,
            Location = new Point(x, y),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(50, 65, 80)
        };
    }

    private static TextBox CreateTextBox(string text, int x, int y, int width)
    {
        return new TextBox
        {
            Location = new Point(x, y),
            Size = new Size(width, 26),
            Font = new Font("Segoe UI", 10f, FontStyle.Regular),
            Text = text
        };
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

    private async void ConnectButton_Click(object? sender, EventArgs e)
    {
        if (_session is not null)
        {
            return;
        }

        var host = _ipBox.Text.Trim();
        var userName = _userBox.Text.Trim();

        if (host.Length == 0)
        {
            SetStatus("Sunucu IP adresi boş olamaz.", Color.FromArgb(205, 76, 76));
            _ipBox.Focus();
            return;
        }

        if (!int.TryParse(_portBox.Text.Trim(), out var port) || port is < 1 or > 65535)
        {
            SetStatus("Geçerli bir port girin (1-65535).", Color.FromArgb(205, 76, 76));
            _portBox.Focus();
            return;
        }

        if (userName.Length == 0)
        {
            SetStatus("Kullanıcı adı boş olamaz.", Color.FromArgb(205, 76, 76));
            _userBox.Focus();
            return;
        }

        SetButtonEnabled(_connectButton, false, Color.FromArgb(46, 160, 92));
        SetButtonEnabled(_disconnectButton, false, Color.FromArgb(205, 76, 76));
        SetButtonEnabled(_sendButton, false, Color.FromArgb(45, 108, 180));
        SetFieldsEnabled(false);
        SetStatus("Bağlanıyor...", Color.FromArgb(190, 140, 40));

        var session = new ChatClientSession();
        session.MessageReceived += OnMessageReceived;
        session.Disconnected += OnDisconnected;

        try
        {
            await session.ConnectAsync(host, port, userName);
            _session = session;
            SetConnected(true);
            AppendSystem($"Bağlandı: {host}:{port}");
            SetStatus($"Bağlı - {host}:{port}", Color.FromArgb(36, 145, 80));
        }
        catch (SocketException ex)
        {
            await session.DisposeAsync();
            SetConnected(false);
            SetStatus("Sunucuya bağlanılamadı.", Color.FromArgb(205, 76, 76));
            AppendSystem("Bağlantı kurulamadı. Sunucunun çalıştığını ve adresi kontrol edin.");
            MessageBox.Show(
                this,
                "Sunucuya bağlanılamadı. Sunucu çalışıyor mu ve IP/port doğru mu?\n\n" + ex.Message,
                "Bağlantı hatası",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch (TimeoutException)
        {
            await session.DisposeAsync();
            SetConnected(false);
            SetStatus("Bağlantı zaman aşımına uğradı.", Color.FromArgb(205, 76, 76));
            AppendSystem("Bağlantı zaman aşımına uğradı.");
        }
        catch (ArgumentException ex)
        {
            await session.DisposeAsync();
            SetConnected(false);
            SetStatus(ex.Message, Color.FromArgb(205, 76, 76));
        }
        catch (IOException ex)
        {
            await session.DisposeAsync();
            SetConnected(false);
            SetStatus("Bağlantı hatası: " + ex.Message, Color.FromArgb(205, 76, 76));
        }
    }

    private async void DisconnectButton_Click(object? sender, EventArgs e)
    {
        var session = _session;
        if (session is null)
        {
            return;
        }

        SetButtonEnabled(_disconnectButton, false, Color.FromArgb(205, 76, 76));

        try
        {
            await session.DisconnectAsync();
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            SetStatus("Bağlantı kapatılırken hata: " + ex.Message, Color.FromArgb(205, 76, 76));
        }

        await session.DisposeAsync();
        _session = null;
        SetConnected(false);
        SetStatus("Bağlantı kesildi.", Color.FromArgb(190, 140, 40));
        AppendSystem("Bağlantı kesildi.");
    }

    private async void SendButton_Click(object? sender, EventArgs e)
    {
        await SendCurrentMessageAsync();
    }

    private void MessageBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter)
        {
            return;
        }

        e.SuppressKeyPress = true;
        e.Handled = true;
        _ = SendCurrentMessageAsync();
    }

    private async Task SendCurrentMessageAsync()
    {
        var session = _session;
        if (session is null || !session.IsConnected)
        {
            SetStatus("Bağlı değil.", Color.FromArgb(205, 76, 76));
            return;
        }

        var text = _messageBox.Text.Trim();
        if (text.Length == 0)
        {
            SetStatus("Boş mesaj gönderilmez.", Color.FromArgb(190, 140, 40));
            _messageBox.Focus();
            return;
        }

        SetButtonEnabled(_sendButton, false, Color.FromArgb(45, 108, 180));

        try
        {
            await session.SendMessageAsync(text);
            AppendLine($"[{DateTime.Now:HH:mm:ss}] ben: {text}");
            _messageBox.Clear();
            SetStatus("Bağlı", Color.FromArgb(36, 145, 80));
        }
        catch (Exception ex) when (ex is IOException or SocketException or InvalidOperationException or ObjectDisposedException)
        {
            SetStatus("Mesaj gönderilemedi: " + ex.Message, Color.FromArgb(205, 76, 76));
        }
        finally
        {
            SetButtonEnabled(_sendButton, session.IsConnected, Color.FromArgb(45, 108, 180));
            _messageBox.Focus();
        }
    }

    private void OnMessageReceived(ChatMessage message)
    {
        RunOnUi(() =>
        {
            switch (message.Kind)
            {
                case ChatMessageKind.System:
                    AppendSystem(message.Text);
                    if (message.Text.Contains("dolu", StringComparison.OrdinalIgnoreCase))
                    {
                        SetStatus("Sunucu dolu - bağlantı reddedildi.", Color.FromArgb(205, 76, 76));
                    }

                    break;
                case ChatMessageKind.Message:
                    AppendLine($"[{message.Timestamp.ToLocalTime():HH:mm:ss}] {message.User}: {message.Text}");
                    break;
                case ChatMessageKind.Leave:
                    AppendSystem($"{message.User} ayrıldı.");
                    break;
            }
        });
    }

    private void OnDisconnected(string reason)
    {
        var session = _session;
        _session = null;

        if (session is not null)
        {
            _ = session.DisposeAsync().AsTask();
        }

        RunOnUi(() =>
        {
            if (_closing)
            {
                return;
            }

            SetConnected(false);
            SetStatus("Bağlantı kesildi: " + reason, Color.FromArgb(205, 76, 76));
            AppendSystem(reason);
        });
    }

    private void SetConnected(bool connected)
    {
        SetButtonEnabled(_connectButton, !connected, Color.FromArgb(46, 160, 92));
        SetButtonEnabled(_disconnectButton, connected, Color.FromArgb(205, 76, 76));
        SetButtonEnabled(_sendButton, connected, Color.FromArgb(45, 108, 180));
        SetFieldsEnabled(!connected);
    }

    private void SetFieldsEnabled(bool enabled)
    {
        _ipBox.Enabled = enabled;
        _portBox.Enabled = enabled;
        _userBox.Enabled = enabled;
    }

    private void AppendLine(string text)
    {
        var oneLine = text.Replace("\r", " ").Replace("\n", " ");
        _messageList.Items.Add(oneLine);
        _messageList.TopIndex = Math.Max(0, _messageList.Items.Count - 1);
    }

    private void AppendSystem(string text)
    {
        AppendLine("[SİSTEM] " + text);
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

    private void ClientForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _closing = true;
        var session = _session;
        _session = null;

        if (session is null)
        {
            return;
        }

        try
        {
            session.DisconnectAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            Debug.WriteLine("Bağlantı kapatılırken hata: " + ex.Message);
        }

        session.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    internal void PrepareCapture()
    {
        _ipBox.Text = "127.0.0.1";
        _portBox.Text = "5050";
        _userBox.Text = "Ayşe";
        SetConnected(true);
        SetStatus("Bağlı - 127.0.0.1:5050", Color.FromArgb(36, 145, 80));
        _messageList.Items.Clear();
        AppendSystem("Bağlandı: 127.0.0.1:5050");
        AppendSystem("Hoş geldiniz Ayşe. Sunucuya bağlandınız.");
        AppendLine("[11:04:20] ben: Merhaba, iki yönlü mesaj testi yapıyorum.");
        AppendSystem("Sunucu: Mesajınız alındı, bağlantı açık.");
        _messageBox.Text = "Bir mesaj daha gönderelim.";
    }
}
