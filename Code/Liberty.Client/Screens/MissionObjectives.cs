using System.Collections.Generic;
using Liberty.Game.Content;

namespace Liberty.Client.Screens;

public class MissionObjectives
{
    public List<MissionObjective> Objectives = [];
    public FormattedText Title = new();
    public FormattedText Text = new();
    public MissionKind MissionType;

    protected virtual void Destruct()
    {
        Text.Delete();
        Title.Delete();
        for (int objectiveIndex = 0; objectiveIndex < Objectives.Count; objectiveIndex++)
        {
            Objectives[objectiveIndex].Delete();
        }
    }

    public void Delete() => Destruct();
}
