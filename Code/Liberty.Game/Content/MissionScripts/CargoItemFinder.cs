namespace Liberty.Game.Content.MissionScripts;

public class CargoItemFinder : GameApi.CargoEnumerator
{
    public CargoItemFinder(GoodId good)
    {
        this.Good = good;
        Found = false;
        Id = SubObjectIds.None;
    }

    public override void Cargo(GoodId itemGood, ushort itemId)
    {
        if (itemGood == Good && !Found)
        {
            Id = itemId;
            Found = true;
        }
    }

    public GoodId Good;

    public bool Found;

    public ushort Id;
}
