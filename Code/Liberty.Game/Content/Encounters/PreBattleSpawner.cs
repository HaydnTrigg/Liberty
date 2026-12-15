namespace Liberty.Game.Content.Encounters;

public class PreBattleSpawner : BattleShipSpawner
{
    public PreBattleSpawner()
    {
        EndKind = PreBattleEnd.None;
        EndValue = -1;
    }

    public PreBattleEnd EndKind;
    public int EndValue;
}
