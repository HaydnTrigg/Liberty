using System.IO;
using Liberty.Game.Content.Missions;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class BaseObjective : MissionObjective
{
    public BaseObjective(Mission? mission) : base(mission)
    {
    }

    public override MissionObjectiveType GetObjectiveType()
    {
        return MissionObjectiveType.Base;
    }

    public override MissionObjective CloneObjective()
    {
        return Clone();
    }

    public BaseId Base;

    public BaseObjective Clone()
    {
        BaseObjective copy = new(Mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BaseObjective other)
    {
        base.CopyFrom(other);
        Base = other.Base;
    }

    public override void Read(IniReader ini)
    {
        string value = NameLimits.Cut(ini.GetString(1), NameLimits.LongName);
        if (MissionObjective.StartsLikeNumber(value))
        {
            Base = new BaseId((uint)ini.GetInt(1));
        }
        else
        {
            GameApi.GetBaseId(ref Base, value);
        }
        TextId = (StringId)ini.GetInt(2);
    }

    public override void Write(TextWriter file)
    {
        file.Write(Invariant($"{Base}, "));
        file.Write(Invariant($"{(int)TextId}"));
    }

    public override bool UpdateText()
    {
        Objective.Text.Clear();
        Objective.Text.BeginMadLib(TextId);
        Objective.Text.AppendBase(Base);
        return true;
    }
}
