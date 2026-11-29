using System.Net.Sockets;

namespace Chat.Protocol;

/// <summary>
/// Beklenen bağlantı hatalarını kullanıcıya gösterilecek Türkçe metinlere çevirir.
/// Ayrıntılı teknik mesaj çağıran tarafta eklenebilir.
/// </summary>
public static class ChatErrorText
{
    public static string ForConnection(Exception exception)
    {
        return exception switch
        {
            SocketException => "Sunucuya bağlanılamadı. Sunucunun çalıştığını ve IP/port bilgisini kontrol edin.",
            TimeoutException => "Bağlantı zaman aşımına uğradı. Sunucu yanıt vermiyor.",
            IOException => "Bağlantı sırasında giriş/çıkış hatası oluştu.",
            ArgumentException argument => argument.Message,
            _ => "Bağlantı kurulamadı."
        };
    }

    public static string ForServerStart(Exception exception)
    {
        return exception switch
        {
            SocketException => "Sunucu başlatılamadı. Port başka bir uygulama tarafından kullanılıyor olabilir.",
            ArgumentOutOfRangeException => "Port 1 ile 65535 arasında olmalıdır.",
            InvalidOperationException => exception.Message,
            _ => "Sunucu başlatılamadı."
        };
    }
}
