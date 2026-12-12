namespace Liberty.Game.Content.Encounters;

public class PreBattleSpawner : BattleShipSpawner
{
    public PreBattleSpawner()
    {
        EndKind = 0;
        EndValue = -1;
    }

    public int EndKind;
    public int EndValue;
}
