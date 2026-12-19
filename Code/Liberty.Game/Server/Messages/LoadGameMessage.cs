using Liberty.Files.Ini;

namespace Liberty.Game.Server.Messages;

public sealed class LoadGameMessage : ControllerMessage
{
    public required IniReader Ini;
}
