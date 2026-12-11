
using System.Collections.Generic;
namespace Liberty.Client;

public partial class RoomShip
{
    public void init(RoomObject? owner, ShipPlaceInfo? placement)
    {
        room = owner;
        place = placement;
    }

    public RoomObject? room;
    public ShipPlaceInfo? place;
    public ShipObject? ship;
    public DealerShipObject? dealer_ship;
}

public partial class RoomShips
{
    public int find_player_slot()
    {
        for (int i = 0; i < count; i++)
        {
            if (ships[i].ship == null && ships[i].dealer_ship == null && ships[i].place!.player)
            {
                return i;
            }
        }
        return -1;
    }

    public int find_sale_slot()
    {
        for (int i = 0; i < count; i++)
        {
            if (ships[i].ship == null && ships[i].dealer_ship == null && ships[i].place!.forSale)
            {
                return i;
            }
        }
        return -1;
    }

    public List<RoomShip> ships = [];
    public int count = 0;
    public int player = -1;
}
