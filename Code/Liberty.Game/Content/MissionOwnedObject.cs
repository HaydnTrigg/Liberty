using System;
using Liberty.Game.Content.Missions;

namespace Liberty.Game.Content;

public class MissionOwnedObject
{
    public MissionOwnedObject()
    {
    }

    public MissionOwnedObject(ControlledObject @object)
    {
        this.Object = @object;
    }

    public ControlledObject? Object;

    public ControlledObject RequiredObject => Object ?? throw new InvalidOperationException("The record has no object.");

    public MissionFollowStage FollowStage;
}
