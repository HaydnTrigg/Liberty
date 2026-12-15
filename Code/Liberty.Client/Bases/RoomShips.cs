using System.Collections.Generic;

namespace Liberty.Client.Bases;

public class RoomShips
{
    public int FindPlayerSlot()
    {
        for (int slot = 0; slot < Count; slot++)
        {
            if (Ships[slot].Ship == null && Ships[slot].DealerShip == null && Ships[slot].Place.Player)
            {
                return slot;
            }
        }
        return -1;
    }

    public int FindSaleSlot()
    {
        for (int slot = 0; slot < Count; slot++)
        {
            if (Ships[slot].Ship == null && Ships[slot].DealerShip == null && Ships[slot].Place.ForSale)
            {
                return slot;
            }
        }
        return -1;
    }

    public List<RoomShip> Ships = [];

    public int Count = 0;

    public int Player = -1;

    public static void MountInstance(int instance, Csys csys)
    {
        int engineArchetype = EngineHost.Engine.GetInstanceArchetype(instance);
        global::Liberty.Engine.Scene.HardpointInfo hardpoint;
        if (!EngineHost.Hardpoint.RetrieveHardpointInfo(engineArchetype, global::Liberty.Engine.Scene.PartName.FromName("HpMount"), out hardpoint))
        {
            hardpoint.Point = new Vector(0.0f, 0.0f, 0.0f);
            hardpoint.Orientation = Matrix3.Identity;
        }
        EngineHost.Engine.ReleaseArchetype(engineArchetype);

        Transform mount = new(hardpoint.Orientation, hardpoint.Point);
        EngineHost.Engine.SetTransform(instance, csys.GetTransform() * mount.Inverse());
        EngineHost.Engine.UpdateInstance(instance, 0.0f);
    }

    internal static bool s_landing = false;

    public void CreateSlots(RoomObject room)
    {
        OwnerVector<ShipPlacementInfo> placements = room.RoomData.ShipPlacements;
        Count = placements.Count();
        if (Ships.Count > Count)
        {
            Ships.RemoveRange(Count, Ships.Count - Count);
        }
        while (Ships.Count < Count)
        {
            Ships.Add(new RoomShip { Room = room, Place = placements[Ships.Count] });
        }
        for (int slot = 0; slot < Count; slot++)
        {
            Ships[slot].Init(room, placements[slot]);
        }
    }

    public static void SetLanding(bool landing)
    {
        RoomShips.s_landing = landing;
    }

    public bool HasLandingScript()
    {
        return Player != -1 && Ships[Player].Place.LandingScript != null;
    }

    public bool PlayLandingScript()
    {
        if (!s_landing || Player == -1)
        {
            return false;
        }
        return Ships[Player].PlayScript();
    }

    public void Init(RoomObject room, LocationMarket market)
    {
        CreateSlots(room);

        Player = FindPlayerSlot();
        if (Player != -1 && Liberty.Client.Screens.Player.GetShipArchetype() != ArchetypeId.None && RtcSlider.IsEnabled("player_ship"))
        {
            Ships[Player].CreatePlayerShip();
        }

        List<LocationMarketGood> goods = [];
        market.FindGoods(goods, GoodType.Ship);
        foreach (LocationMarketGood good in goods)
        {
            int slot = FindSaleSlot();
            if (slot != -1)
            {
                Ships[slot].CreateDealerShip(good.Entry.GoodId);
            }
        }
    }
}
