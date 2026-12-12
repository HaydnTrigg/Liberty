using System.IO;
using Liberty.Game.Content.Missions;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content;

public class ReputationInstanceObjective : MissionObjective
{
    public ReputationInstanceObjective(Mission? mission) : base(mission)
    {
    }

    public override int GetObjectiveType()
    {
        return 4;
    }

    public override MissionObjective? CloneObjective()
    {
        return Clone();
    }

    public string Object { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";
    public FormattedText.NavigationMarker Marker = new();

    public ReputationInstanceObjective Clone()
    {
        ReputationInstanceObjective copy = new(Mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ReputationInstanceObjective other)
    {
        base.CopyFrom(other);
        Object = other.Object;
        Marker.CopyFrom(other.Marker);
    }

    public override void Read(IniFileReader ini)
    {
        MissionObjective.ReadNavMarker(ini, Marker, ref TextId);
        Object = ini.GetValueString(7);
    }

    public override void Write(TextWriter? file)
    {
        MissionObjective.WriteNavMarker(file, Marker, TextId);
        file!.Write(", ");
        file!.Write(Invariant($"{Object}"));
    }

    public override bool UpdateText()
    {
        uint id = Mission!.FindObjectId(Object);

        int reputation = -1;
        if (!NicknameId.IsNull(id) && !SpaceObjects.GetReputation(id, ref reputation))
        {
            reputation = -1;
        }

        Objective.Text.Clear();
        Objective.Text.BeginMadLib(TextId);
        Objective.Text.AppendReputationInstance(reputation);
        Objective.Text.AppendNavigationMarker(Marker);
        return true;
    }
}
