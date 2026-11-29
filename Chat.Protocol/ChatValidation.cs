namespace Chat.Protocol;

/// <summary>
/// İstemci ve sunucunun ortak kullandığı giriş doğrulamaları.
/// Arayüzdeki hata metinleriyle protokol kurallarının aynı yerde kalmasını sağlar.
/// </summary>
public static class ChatValidation
{
    public const int MaxUserNameLength = 32;
    public const int MaxMessageLength = 2000;

    public static bool TryParsePort(string? text, out int port)
    {
        return int.TryParse(text?.Trim(), out port) && port is >= 1 and <= 65535;
    }

    public static bool IsValidHost(string? host)
    {
        return !string.IsNullOrWhiteSpace(host) && host.Trim().Length <= 255;
    }

    public static bool IsValidUserName(string? userName)
    {
        var trimmed = userName?.Trim();
        return !string.IsNullOrEmpty(trimmed) && trimmed.Length <= MaxUserNameLength;
    }

    public static bool IsValidMessage(string? text)
    {
        var trimmed = text?.Trim();
        return !string.IsNullOrEmpty(trimmed) && trimmed.Length <= MaxMessageLength;
    }
}
