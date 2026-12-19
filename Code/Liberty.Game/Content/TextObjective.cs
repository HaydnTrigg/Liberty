using System.IO;
using Liberty.Game.Content.Missions;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class TextObjective : MissionObjective
{
    public TextObjective(Mission? mission) : base(mission)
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
        return MissionObjectiveType.Text;
    }

    public override MissionObjective CloneObjective()
    {
        return Clone();
    }

    public FormattedText Text = new();

    protected override void Destruct()
    {
        Text.Delete();
        base.Destruct();
    }

    public TextObjective Clone()
    {
        TextObjective copy = new(Mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(TextObjective other)
    {
        base.CopyFrom(other);
        Text.CopyFrom(other.Text);
    }

    public override bool UpdateText()
    {
        Objective.Text.Clear();
        Objective.Text.CopyFrom(Text);
        return true;
    }
}
