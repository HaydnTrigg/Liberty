using Liberty.Game.Content.Missions;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content.Encounters;

public class EncounterObjectiveBase : EncounterText
{
    public EncounterObjectiveBase()
    {
        ObjectiveState = new() { Kind = Server.ObjectiveKind.Step, Queued = true, Logged = true };
        ObjectiveKind = EncounterObjectiveKind.None;
    }

    public EncounterObjectiveKind GetObjectiveKind()
    {
        return ObjectiveKind;
    }

    public ObjectiveState ObjectiveState;
    public EncounterObjectiveKind ObjectiveKind;

    public virtual MissionObjective Create(RandomMission mission, EncounterGroup group)
    {
        TextObjective text = new(mission);
        text.SetState(ObjectiveState);

        text.Text.CopyFrom(GetText(group));
        text.Hidden = false;
        return text;
    }
}
