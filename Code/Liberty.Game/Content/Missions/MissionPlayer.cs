using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.Missions;

public class MissionPlayer
{
    public MissionPlayer(uint id, Mission? mission)
    {
        this.Id = id;
        this.Mission = mission;
        Record = ContentPlayer.Find(id);
        InTradeLane = false;
        Resending = false;
    }

    public uint Id;

    public OwnedObjectiveList Objectives = new();

    public Mission? Mission;

    public ContentPlayer? Record;

    public bool InTradeLane;

    public bool Resending;

    public OwnedObjectiveList SentObjectives = new();

    protected virtual void Destruct()
    {
        SentObjectives.DeleteAll();
        SentObjectives.Delete();
        Objectives.Delete();
    }

    public void Delete() => Destruct();

    public void ClearObjectives()
    {
        Objectives.DeleteAll();
    }

    public void SendTemporaryObjective()
    {
        OwnedObjectiveList saved = Objectives.Clone();
        OwnedObjectiveList temporary = new();
        temporary.Create(7, Mission)!.SetState(137);

        Objectives.CopyFrom(temporary);
        SendObjectives();
        Objectives.CopyFrom(saved);

        temporary.Delete();
        saved.Delete();
    }

    public void SendObjectives()
    {
        if (Mission == null || ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return;
        }
        if (Record!.GetMission() != Mission.Id && Record.GetMission() != 0)
        {
            return;
        }

        Mission.ResendTimer = 0.0f;

        uint count = 0;
        foreach (MissionObjective? objective in Objectives)
        {
            if (!objective!.Hidden && objective.UpdateText())
            {
                count++;
            }
        }

        if (count == 0)
        {
            Player.SetMissionObjectives(Id, Mission.Id, default, 0, Mission.MissionTitle, Mission.MissionType,
                Mission.MissionOffer);
            return;
        }

        Player.MissionObjective[] objectives = MissionObjective.NewMissionObjectives((int)count);
        int index = 0;

        foreach (MissionObjective? objective in Objectives)
        {
            if (objective!.Hidden)
            {
                objective.Index = -1;
                continue;
            }

            Player.MissionObjective state = objective.Objective;
            if (!Resending && (state.Changes & Player.ObjectiveChanges.Queued) != 0)
            {
                bool known = false;
                foreach (MissionObjective? sent in SentObjectives)
                {
                    if (sent!.IsSameObjective(objective))
                    {
                        known = true;
                        break;
                    }
                }

                if (known)
                {
                    if ((state.Changes & Player.ObjectiveChanges.RepeatChanges) != 0)
                    {
                        state.Changes &= ~Player.ObjectiveChanges.RepeatChanges;
                    }
                    else
                    {
                        state.Changes &= ~Player.ObjectiveChanges.Logged;
                        if ((state.Changes & Player.ObjectiveChanges.QueueAgain) != 0)
                        {
                            state.Changes &= ~Player.ObjectiveChanges.QueueAgain;
                        }
                        else
                        {
                            state.Changes &= ~Player.ObjectiveChanges.Queued;
                        }
                    }
                }
                else
                {
                    state.Changes &= ~Player.ObjectiveChanges.QueueAgain;
                    SentObjectives.Add(objective.CloneObjective());
                }
            }

            if (objective.TextId == 1)
            {
                state.Kind = Player.ObjectiveKind.Hidden;
                state.Changes &= Player.ObjectiveChanges.Reset;
            }
            objective.Index = index;
            objectives[index].CopyFrom(objective.Objective);
            index++;
        }

        Player.SetMissionObjectives(Id, Mission.Id, objectives, count, Mission.MissionTitle, Mission.MissionType,
            Mission.MissionOffer);
    }

    public virtual void SetResending(bool resending)
    {
        this.Resending = resending;
        if (!resending)
        {
            SentObjectives.DeleteAll();
        }
    }

    public virtual bool IsResending()
    {
        return Resending;
    }
}
