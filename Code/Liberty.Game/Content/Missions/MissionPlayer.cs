using System;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.Missions;

public class MissionPlayer
{
    public MissionPlayer(ClientId id, Mission? mission)
    {
        this.Id = id;
        this.Mission = mission;
        Record = ContentPlayer.Find(id);
        InTradeLane = false;
        Resending = false;
    }

    public ClientId Id;

    public OwnedObjectiveList Objectives = new();

    public Mission? Mission;

    public ContentPlayer? Record;

    public ContentPlayer RequiredRecord =>
        Record ?? throw new InvalidOperationException("The mission's player has no record.");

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
        TextObjective text = new(Mission);
        temporary.Add(text);
        text.SetState(new() { Kind = ObjectiveKind.Hidden, QueueReset = true });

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
        if (RequiredRecord.GetMission() != Mission.Id && RequiredRecord.GetMission() != 0)
        {
            return;
        }

        Mission.ResendTimer = 0.0f;

        uint count = 0;
        foreach (MissionObjective objective in Objectives)
        {
            if (!objective.Hidden && objective.UpdateText())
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

        foreach (MissionObjective objective in Objectives)
        {
            if (objective.Hidden)
            {
                objective.Index = -1;
                continue;
            }

            Player.MissionObjective shown = objective.Objective;
            if (!Resending && shown.State.Queued)
            {
                bool known = false;
                foreach (MissionObjective sent in SentObjectives)
                {
                    if (sent.IsSameObjective(objective))
                    {
                        known = true;
                        break;
                    }
                }

                if (!known)
                {
                    shown.State = shown.State with { QueueAgain = false };
                    SentObjectives.Add(objective.CloneObjective());
                }
                else if (shown.State.RepeatChanges)
                {
                    shown.State = shown.State with { RepeatChanges = false };
                }
                else
                {
                    shown.State = shown.State with { Logged = false, Queued = shown.State.QueueAgain, QueueAgain = false };
                }
            }

            if (objective.TextId == FormattedStringIds.IdsSpace)
            {
                shown.State = new() { Kind = ObjectiveKind.Hidden, QueueReset = shown.State.QueueReset };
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
