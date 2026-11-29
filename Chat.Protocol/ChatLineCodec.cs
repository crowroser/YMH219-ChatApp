using System.Globalization;
using System.Text;

namespace Chat.Protocol;

/// <summary>
/// Satır tabanlı sohbet protokolünü kodlar ve çözer.
/// Alan ayırıcı '|' karakteridir; metin içindeki '|', '\' ve satır sonları kaçırılır.
/// </summary>
public static class ChatLineCodec
{
    public const char Separator = '|';

    public static string Encode(ChatMessage message)
    {
        return message.Kind switch
        {
            ChatMessageKind.Join => $"JOIN{Separator}{Escape(message.User)}",
            ChatMessageKind.Leave => $"LEAVE{Separator}{Escape(message.User)}",
            ChatMessageKind.System => $"SYS{Separator}{Escape(message.Text)}",
            ChatMessageKind.Message =>
                $"MSG{Separator}{Escape(message.User)}{Separator}" +
                $"{message.Timestamp.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)}{Separator}" +
                $"{Escape(message.Text)}",
            _ => throw new ArgumentOutOfRangeException(nameof(message), message.Kind, "Bilinmeyen ileti türü.")
        };
    }

    public static bool TryDecode(string? line, out ChatMessage? message, out string? error)
    {
        message = null;
        error = null;

        if (string.IsNullOrWhiteSpace(line))
        {
            error = "Boş ileti satırı.";
            return false;
        }

        var fields = SplitFields(line.TrimEnd('\r', '\n'));
        var kind = fields[0];

        switch (kind)
        {
            case "JOIN":
                if (fields.Count != 2 || string.IsNullOrWhiteSpace(fields[1]))
                {
                    error = "JOIN iletisi kullanıcı adı içermiyor.";
                    return false;
                }

                message = new ChatMessage(ChatMessageKind.Join, Unescape(fields[1]), DateTimeOffset.UtcNow, string.Empty);
                return true;

            case "LEAVE":
                if (fields.Count != 2 || string.IsNullOrWhiteSpace(fields[1]))
                {
                    error = "LEAVE iletisi kullanıcı adı içermiyor.";
                    return false;
                }

                message = new ChatMessage(ChatMessageKind.Leave, Unescape(fields[1]), DateTimeOffset.UtcNow, string.Empty);
                return true;

            case "SYS":
                if (fields.Count != 2)
                {
                    error = "SYS iletisinin alan sayısı geçersiz.";
                    return false;
                }

                message = new ChatMessage(ChatMessageKind.System, string.Empty, DateTimeOffset.UtcNow, Unescape(fields[1]));
                return true;

            case "MSG":
                if (fields.Count != 4 || string.IsNullOrWhiteSpace(fields[1]))
                {
                    error = "MSG iletisinin alanları geçersiz.";
                    return false;
                }

                if (!DateTimeOffset.TryParseExact(
                        fields[2],
                        "O",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var timestamp))
                {
                    error = "MSG iletisinin zaman damgası geçersiz.";
                    return false;
                }

                message = new ChatMessage(ChatMessageKind.Message, Unescape(fields[1]), timestamp, Unescape(fields[3]));
                return true;

            default:
                error = $"Bilinmeyen ileti türü: {kind}";
                return false;
        }
    }

    public static string Escape(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("|", "\\|")
            .Replace("\r", "\\r")
            .Replace("\n", "\\n");
    }

    public static string Unescape(string value)
    {
        var builder = new StringBuilder(value.Length);

        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\' || i + 1 >= value.Length)
            {
                builder.Append(value[i]);
                continue;
            }

            var next = value[++i];
            switch (next)
            {
                case '\\':
                    builder.Append('\\');
                    break;
                case '|':
                    builder.Append('|');
                    break;
                case 'n':
                    builder.Append('\n');
                    break;
                case 'r':
                    builder.Append('\r');
                    break;
                default:
                    builder.Append('\\').Append(next);
                    break;
            }
        }

        return builder.ToString();
    }

    public static IReadOnlyList<string> SplitFields(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();

        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];

            if (character == '\\' && i + 1 < line.Length)
            {
                current.Append(character);
                current.Append(line[++i]);
            }
            else if (character == Separator)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(character);
            }
        }

        fields.Add(current.ToString());
        return fields;
    }
}
