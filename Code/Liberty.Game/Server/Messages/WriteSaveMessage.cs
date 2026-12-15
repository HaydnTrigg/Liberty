using System.IO;

namespace Liberty.Game.Server.Messages;

public sealed class WriteSaveMessage : ControllerMessage
{
    public required ClientId Client;
    public required TextWriter File;
}
