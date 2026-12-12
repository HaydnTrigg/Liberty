namespace Liberty.Game.Server;

public class ChatMessage
{
    public ChatId Sender = new();
    public ChatId Recipient = new();
    public byte[]? Rdl;
    public uint Size;
    public bool Changed;
}
