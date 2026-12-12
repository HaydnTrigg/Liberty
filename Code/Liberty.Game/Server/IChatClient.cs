namespace Liberty.Game.Server;

public interface IChatClient
{
    void DispatchChat(ChatId recipient, ChatId from, uint size, byte[]? rdl);
}
