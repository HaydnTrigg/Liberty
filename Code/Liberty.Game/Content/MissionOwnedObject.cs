using System;
using Liberty.Game.Content.Missions;

namespace Liberty.Game.Content;

public class MissionOwnedObject
{
    public MissionOwnedObject()
    {
        Object = null;
        FollowStage = MissionFollowStage.NotJumping;
    }

    public MissionOwnedObject(ControlledObject @object)
    {
        this.Object = @object;
        FollowStage = MissionFollowStage.NotJumping;
    }

    public ControlledObject? Object;

    public ControlledObject RequiredObject => Object ?? throw new InvalidOperationException("The record has no object.");

    public MissionFollowStage FollowStage;
}
