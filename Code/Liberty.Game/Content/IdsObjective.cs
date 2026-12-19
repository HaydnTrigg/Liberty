using System.IO;
using Liberty.Game.Content.Missions;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class IdsObjective : MissionObjective
{
    public IdsObjective(Mission? mission) : base(mission)
    {
    }

    public override MissionObjectiveType GetObjectiveType()
    {
        return MissionObjectiveType.Ids;
    }

    public override MissionObjective CloneObjective()
    {
        return Clone();
    }

    public IdsObjective Clone()
    {
        IdsObjective copy = new(Mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(IdsObjective other)
    {
        base.CopyFrom(other);
    }

    public override void Read(IniReader ini)
    {
        TextId = (StringId)ini.GetInt(1);
    }

    public override void Write(TextWriter file)
    {
        file.Write(Invariant($"{(int)TextId}"));
    }

    public override bool UpdateText()
    {
        Objective.Text.Clear();
        Objective.Text.BeginMadLib(TextId);
        Objective.Text.AppendString(TextId);
        return true;
    }
}
