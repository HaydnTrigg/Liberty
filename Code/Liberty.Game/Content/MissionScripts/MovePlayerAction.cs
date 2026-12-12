namespace Liberty.Game.Content.MissionScripts;

public class MovePlayerAction : TriggerAction
{
    public Vector Position;

    public float RangeSquared;

    public MovePlayerAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        Position.X = ini.GetValueFloat(0);
        Position.Y = ini.GetValueFloat(1);
        Position.Z = ini.GetValueFloat(2);
        RangeSquared = ini.GetValueFloat(3) * ini.GetValueFloat(3);
    }

    public override void Execute()
    {
        Mission.MovePlayer(Position, RangeSquared);
    }
}
