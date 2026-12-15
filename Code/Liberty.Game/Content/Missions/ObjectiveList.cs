using System.Collections.Generic;

namespace Liberty.Game.Content.Missions;

public class ObjectiveList : List<MissionObjective>
{
    protected virtual void Destruct()
    {
        DeleteAll();
    }

    public void Delete() => Destruct();

    public void CopyFrom(ObjectiveList other)
    {
        DeleteAll();
        foreach (MissionObjective objective in other)
        {
            Add(objective.CloneObjective());
        }
    }

    public void DeleteAll()
    {
        foreach (MissionObjective objective in this)
        {
            objective?.Delete();
        }
        Clear();
    }

    public void DeleteRange(int first, int last)
    {
        for (int index = first; index < last; index++)
        {
            this[index]?.Delete();
        }
        RemoveRange(first, last - first);
    }

    public void InsertClones(int where, ObjectiveList other, Mission? mission)
    {
        foreach (MissionObjective objective in other)
        {
            MissionObjective clone = objective.CloneObjective();
            clone.Mission = mission;
            Insert(where++, clone);
        }
    }

    public MissionObjective? Create(MissionObjectiveType type, Mission? mission)
    {
        MissionObjective? objective = null;
        MissionObjective.Create(type, mission, ref objective);
        if (objective != null)
        {
            Add(objective);
        }
        return objective;
    }

    public void DeleteFront()
    {
        if (Count > 0)
        {
            this[0]?.Delete();
            RemoveAt(0);
        }
    }

    public MissionObjectiveType FrontType()
    {
        return Count > 0 ? this[0].GetObjectiveType() : MissionObjectiveType.None;
    }

    public MissionObjective? Front()
    {
        return Count > 0 ? this[0] : null;
    }
}
