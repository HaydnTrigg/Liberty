using Liberty.Client.Screens;

namespace Liberty.Client.Bases;

public class RoomShip
{
    public void Init(RoomObject owner, ShipPlacementInfo placement)
    {
        Room = owner;
        Place = placement;
    }

    public required RoomObject Room;

    public required ShipPlacementInfo Place;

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

    public void CreateDealerShip(GoodId good)
    {
        GoodInfo package = GoodList.Require(good);
        DealerShipDescription description = new()
        {
            Ship = Archetype.RequireShip(GoodList.Require(package.HullGoodId).ShipArchetypeId),
            Equipment = package.Loadout,
            Position = Place.Csys.Position,
            Orientation = Place.Csys.Orientation,
            CastsShadow = true,
            FloorHeight = Place.Csys.Position.Y,
        };
        DealerShip = new DealerShipObject(Room, description);
    }

    public void CreatePlayerShip()
    {
        ShipDescription description = new()
        {
            Ship = Archetype.RequireShip(Player.GetShipArchetype()),
            Equipment = Player.GetEquipment(),
            Position = Place.Csys.Position,
            Orientation = Place.Csys.Orientation,
            CastsShadow = true,
            FloorHeight = Place.Csys.Position.Y,
        };
        HeapStrings.Copy(ref description.LaunchScript, Place.LaunchingScript);
        Ship = new ShipObject(Room, description);
    }

    public bool PlayScript()
    {
        string? script = Place.LandingScript;
        if (script == null || Ship == null)
        {
            return false;
        }
        Ship.PlayLandingScript(script);
        return true;
    }
}
