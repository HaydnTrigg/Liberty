using Liberty.Files.Ini;

namespace Liberty.Game.Server.Messages;

public sealed class CharacterLoadedMessage : ControllerMessage
{
    public ClientId Client;
    public required IniReader Ini;
}
