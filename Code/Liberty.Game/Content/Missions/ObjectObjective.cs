using System.IO;
using Liberty.Game.Content.Players;
using static System.FormattableString;

namespace Liberty.Game.Content.Missions;

public class ObjectObjective : MissionObjective
{
    public ObjectObjective(Mission? mission) : base(mission)
    {
        Reputation = -1;
        System = 0;
    }

    public override int GetObjectiveType()
    {
        return 5;
    }

    public override MissionObjective? CloneObjective()
    {
        return Clone();
    }

    public int Reputation;

    public uint System;

    public FormattedText.NavigationMarker Marker = new();

    public ObjectObjective Clone()
    {
        ObjectObjective copy = new(Mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ObjectObjective other)
    {
        base.CopyFrom(other);
        Reputation = other.Reputation;
        System = other.System;
        Marker.CopyFrom(other.Marker);
    }

    public override void Read(IniFileReader ini)
    {
        TextId = (uint)ini.GetValueInt(1);
        System = (uint)ini.GetValueInt(2);
        Reputation = ini.GetValueInt(3);
        Marker.IdsName = (uint)ini.GetValueInt(4);
        Marker.System = (uint)ini.GetValueInt(5);
        float z = (float)ini.GetValueNumber(8);
        float y = (float)ini.GetValueNumber(7);
        float x = (float)ini.GetValueNumber(6);
        Marker.Position = new Vector(x, y, z);
    }

    public override void Write(TextWriter? file)
    {
        file!.Write(Invariant($"{(int)TextId}, "));
        file!.Write(Invariant($"{System}, "));
        file!.Write(Invariant($"{(uint)Reputation}, "));
        file!.Write(Invariant($"{(int)Marker.IdsName}, "));
        file!.Write(Invariant($"{Marker.System}, "));
        file!.Write(Invariant($"{Marker.Position.X:F6}, {Marker.Position.Y:F6}, {Marker.Position.Z:F6} "));
        file!.Write("END");
    }

    public override bool UpdateText()
    {
        Objective.Text.Clear();
        Objective.Text.BeginMadLib(TextId);
        Objective.Text.AppendSystem(System);
        if (ContentPlayer.Find(Mission!.OwnerClient) != null && Player!.Ship != null && Reputation != -1)
        {
            Objective.Text.AppendReputationInstance(Reputation);
        }
        Objective.Text.AppendNavigationMarker(Marker);
        return true;
    }
}
