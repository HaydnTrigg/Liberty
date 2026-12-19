using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerEnemyClampAction : TriggerAction
{
    public int MinEnemies;

    public int MaxEnemies;

    public PlayerEnemyClampAction(MissionBase mission) : base(mission)
    {
        MinEnemies = 2;
        MaxEnemies = 2;
    }

    public override void Read(IniReader ini)
    {
        MinEnemies = ini.GetInt(0);
        MaxEnemies = ini.GetInt(1);
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null && Mission.RequiredOwnerPlayer.GetShipId().IsValid)
        {
            ShipAi.SetPlayerEnemyClamp(Mission.OwnerShip.GetId(), MinEnemies, MaxEnemies);
        }
    }
}
