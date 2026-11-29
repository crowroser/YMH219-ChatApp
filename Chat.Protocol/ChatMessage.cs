namespace Chat.Protocol;

/// <summary>
/// Protokolde taşınan tek bir ileti. <see cref="User"/> sistem iletilerinde boştur.
/// Zaman her zaman UTC olarak saklanır; arayüz yerel saate çevirir.
/// </summary>
public sealed record ChatMessage(
    ChatMessageKind Kind,
    string User,
    DateTimeOffset Timestamp,
    string Text)
{
    public static ChatMessage Join(string user) =>
        new(ChatMessageKind.Join, user, DateTimeOffset.UtcNow, string.Empty);

    public static ChatMessage Leave(string user) =>
        new(ChatMessageKind.Leave, user, DateTimeOffset.UtcNow, string.Empty);

    public static ChatMessage System(string text) =>
        new(ChatMessageKind.System, string.Empty, DateTimeOffset.UtcNow, text);

    public static ChatMessage Chat(string user, string text) =>
        new(ChatMessageKind.Message, user, DateTimeOffset.UtcNow, text);
}
