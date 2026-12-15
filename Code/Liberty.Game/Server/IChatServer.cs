namespace Liberty.Game.Server;

public interface IChatServer
{
    void SubmitChat(ChatId from, uint size, byte[]? rdl, ChatId recipient, SystemId? system);
}
