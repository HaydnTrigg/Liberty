using Liberty.Game.Common;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Content.Messages;

public sealed class FleeMessage : ControllerMessage
{
    public ObjectId Ship;
    public ShipAi.IContentCallback.FleeReason Reason;
    public SystemId System;
}
