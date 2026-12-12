namespace Liberty.Game.Content.MissionScripts;

public class CargoItemFinder : GameApi.CargoEnumerator
{
    public CargoItemFinder(uint good)
    {
        this.Good = good;
        Found = false;
        Id = SubObjectIds.None;
    }

    public override void Cargo(uint itemGood, ushort itemId)
    {
        if (itemGood == Good && !Found)
        {
            Id = itemId;
            Found = true;
        }
    }

    public uint Good;

    public bool Found;

    public ushort Id;
}
