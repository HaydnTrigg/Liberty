using Liberty.Client.Screens;

namespace Liberty.Client.Bases;

public class RoomShip
{
    public void Init(RoomObject? owner, ShipPlacementInfo? placement)
    {
        Room = owner;
        Place = placement;
    }

    public RoomObject? Room;

    public ShipPlacementInfo? Place;

    public ShipObject? Ship;

    public DealerShipObject? DealerShip;

    protected virtual void Destruct()
    {
        Ship?.Delete();
        Ship = null;
        DealerShip?.Delete();
        DealerShip = null;
    }

    public void Delete() => Destruct();

    public void CreateDealerShip(uint good)
    {
        DealerShipDescription description = new();
        description.Position = Place!.Csys.Position;
        description.Orientation = Place.Csys.Orientation;
        description.CastsShadow = true;
        description.FloorHeight = Place.Csys.Position.Y;
        GoodInfo? package = GoodList.FindById(good);
        description.Ship = Archetype.GetShip(GoodList.FindById(package!.HullGoodId)!.ShipArchetypeId);
        description.Equipment = package.Loadout;
        DealerShip = new DealerShipObject(Room, description);
    }

    public void CreatePlayerShip()
    {
        ShipDescription description = new();
        description.Position = Place!.Csys.Position;
        description.Orientation = Place.Csys.Orientation;
        description.CastsShadow = true;
        description.FloorHeight = Place.Csys.Position.Y;
        HeapStrings.Copy(ref description.LaunchScript, Place.LaunchingScript);
        description.Ship = Archetype.GetShip(Player.GetShipArchetype());
        description.Equipment = Player.GetEquipment();
        Ship = new ShipObject(Room, description);
    }

    public bool PlayScript()
    {
        string? script = Place!.LandingScript;
        if (script == null || Ship == null)
        {
            return false;
        }
        Ship.PlayLandingScript(script);
        return true;
    }
}
