namespace Liberty.Game.Server.Messages;

public sealed class LoadGameMessage : ControllerMessage
{
    public required IniFileReader Ini;
}
