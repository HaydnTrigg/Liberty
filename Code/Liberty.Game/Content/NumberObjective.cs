using System.IO;
using Liberty.Game.Content.Missions;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class NumberObjective : MissionObjective
{
    public NumberObjective(Mission? mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
    }

    public override void Write(TextWriter file)
    {
    }

    public override MissionObjectiveType GetObjectiveType()
    {
        return MissionObjectiveType.Number;
    }

    public override MissionObjective CloneObjective()
    {
        return Clone();
    }

    public uint Number;

    public NumberObjective Clone()
    {
        NumberObjective copy = new(Mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(NumberObjective other)
    {
        base.CopyFrom(other);
        Number = other.Number;
    }

    public override bool UpdateText()
    {
        Objective.Text.Clear();
        Objective.Text.BeginMadLib(TextId);
        Objective.Text.AppendInt(Number);
        return true;
    }
}
