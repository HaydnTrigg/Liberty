namespace Liberty.Game.Content;

public class MissionOwnedObject
{
    public MissionOwnedObject()
    {
        Object = null;
        FollowStage = 0;
    }

    public MissionOwnedObject(ControlledObject? @object)
    {
        this.Object = @object;
        FollowStage = 0;
    }

    public ControlledObject? Object;

    public uint FollowStage;
}
