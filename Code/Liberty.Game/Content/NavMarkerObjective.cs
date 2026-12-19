using System.IO;
using Liberty.Game.Content.Missions;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class NavMarkerObjective : MissionObjective
{
    public NavMarkerObjective(Mission? mission) : base(mission)
    {
    }

    public override MissionObjectiveType GetObjectiveType()
    {
        return MissionObjectiveType.NavMarker;
    }

    public override MissionObjective CloneObjective()
    {
        return Clone();
    }

    public FormattedText.NavigationMarker Marker = new();

    public NavMarkerObjective Clone()
    {
        NavMarkerObjective copy = new(Mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(NavMarkerObjective other)
    {
        base.CopyFrom(other);
        Marker.CopyFrom(other.Marker);
    }

    public override void Read(IniReader ini)
    {
        MissionObjective.ReadNavMarker(ini, Marker, ref TextId);
    }

    public override void Write(TextWriter file)
    {
        MissionObjective.WriteNavMarker(file, Marker, TextId);
    }

    public override bool UpdateText()
    {
        Objective.Text.Clear();
        Objective.Text.BeginMadLib(TextId);
        Objective.Text.AppendNavigationMarker(Marker);
        return true;
    }
}
