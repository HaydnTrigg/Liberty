namespace Liberty.Game.Server.Messages;

public sealed class CharacterLoadedMessage : ControllerMessage
{
    public ClientId Client;
    public required IniFileReader Ini;
}
