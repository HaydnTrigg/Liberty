using Liberty.Game.Content.Missions;

namespace Liberty.Game.Content;

public class OwnedObjectiveList : ObjectiveList
{
    public new OwnedObjectiveList Clone()
    {
        OwnedObjectiveList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(OwnedObjectiveList other)
    {
        base.CopyFrom(other);
    }
}
