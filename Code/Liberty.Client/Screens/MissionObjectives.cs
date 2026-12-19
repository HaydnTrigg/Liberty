using System.Collections.Generic;
using Liberty.Game.Content;

namespace Liberty.Client.Screens;

public class MissionObjectives
{
    public readonly List<MissionObjective> Objectives = [];
    public readonly FormattedText Title = new();
    public readonly FormattedText Text = new();
    public MissionKind MissionType;

    public virtual void Delete()
    {
        Text.Delete();
        Title.Delete();
        for (int objectiveIndex = 0; objectiveIndex < Objectives.Count; objectiveIndex++)
        {
            Objectives[objectiveIndex].Delete();
        }
    }
}
