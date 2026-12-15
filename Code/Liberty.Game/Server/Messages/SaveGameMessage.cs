using System.IO;

namespace Liberty.Game.Server.Messages;

public sealed class SaveGameMessage : ControllerMessage
{
    public required TextWriter File;
}
