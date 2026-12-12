using Liberty.Game.Content.Missions;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content.Encounters;

public class EncounterObjectiveBase : EncounterText
{
    public EncounterObjectiveBase()
    {
        ObjectiveState = 58;
        ObjectiveKind = 0;
    }

    public int GetObjectiveKind()
    {
        return ObjectiveKind;
    }

    public int ObjectiveState;
    public int ObjectiveKind;

    public virtual MissionObjective? Create(RandomMission? mission, EncounterGroup? group)
    {
        MissionObjective? objective = null;
        MissionObjective.Create(7, mission, ref objective);
        objective!.SetState(ObjectiveState);

        TextObjective text = (TextObjective)objective;
        text.Text.CopyFrom(GetText(group)!);
        text.Hidden = false;
        return text;
    }
}
