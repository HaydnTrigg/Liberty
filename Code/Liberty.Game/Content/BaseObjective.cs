using System.IO;
using Liberty.Game.Content.Missions;
using static System.FormattableString;

namespace Liberty.Game.Content;

public class BaseObjective : MissionObjective
{
    public BaseObjective(Mission? mission) : base(mission)
    {
    }

    public override int GetObjectiveType()
    {
        return 1;
    }

    public override MissionObjective? CloneObjective()
    {
        return Clone();
    }

    public uint Base;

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

    public override void Read(IniFileReader ini)
    {
        string value = NameLimits.Cut(ini.GetValueString(1), NameLimits.LongName);
        if (MissionObjective.StartsLikeNumber(value))
        {
            Base = (uint)ini.GetValueInt(1);
        }
        else
        {
            GameApi.GetBaseId(ref Base, value);
        }
        TextId = (uint)ini.GetValueInt(2);
    }

    public override void Write(TextWriter? file)
    {
        file!.Write(Invariant($"{Base}, "));
        file!.Write(Invariant($"{(int)TextId}"));
    }

    public override bool UpdateText()
    {
        Objective.Text.Clear();
        Objective.Text.BeginMadLib(TextId);
        Objective.Text.AppendBase(Base);
        return true;
    }
}
