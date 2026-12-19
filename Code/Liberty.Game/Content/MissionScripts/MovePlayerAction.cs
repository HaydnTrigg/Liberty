using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class MovePlayerAction : TriggerAction
{
    public Vector Position;

    public float RangeSquared;

    public MovePlayerAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Position.X = ini.GetFloat(0);
        Position.Y = ini.GetFloat(1);
        Position.Z = ini.GetFloat(2);
        RangeSquared = ini.GetFloat(3) * ini.GetFloat(3);
    }

    public override void Execute()
    {
        Mission.MovePlayer(Position, RangeSquared);
    }
}
