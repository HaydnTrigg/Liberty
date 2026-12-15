using Liberty.Game.Content.Missions;

namespace Liberty.Game.Content;

public class ObjectObjective6 : ObjectObjective
{
    public ObjectObjective6(Mission? mission) : base(mission)
    {
    }

    public override MissionObjectiveType GetObjectiveType()
    {
        return MissionObjectiveType.Object6;
    }

    public override MissionObjective CloneObjective()
    {
        return Clone();
    }

    public new ObjectObjective6 Clone()
    {
        ObjectObjective6 copy = new(Mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ObjectObjective6 other)
    {
        base.CopyFrom(other);
    }
}
