using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerEnemyClampAction : TriggerAction
{
    public int MinEnemies;

    public int MaxEnemies;

    public PlayerEnemyClampAction(MissionBase? mission) : base(mission)
    {
        MinEnemies = 2;
        MaxEnemies = 2;
    }

    public override void Read(IniFileReader ini)
    {
        MinEnemies = ini.GetValueInt(0);
        MaxEnemies = ini.GetValueInt(1);
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null && !NicknameId.IsNull(Mission.OwnerPlayer.GetShipId()))
        {
            ShipAi.SetPlayerEnemyClamp(Mission.OwnerPlayer.Ship.GetId(), MinEnemies, MaxEnemies);
        }
    }
}
