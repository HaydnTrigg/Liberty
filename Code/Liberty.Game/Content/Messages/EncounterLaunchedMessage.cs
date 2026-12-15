using System.Collections.Generic;

namespace Liberty.Game.Content.Messages;

public sealed class EncounterLaunchedMessage : ControllerMessage
{
    public List<uint> Wings = [];
}
