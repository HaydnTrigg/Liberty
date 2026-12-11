
using System.Collections.Generic;
namespace Liberty.Client;
using static Liberty.Client.RoomShips_cpp;

public partial class RoomShip
{
    protected virtual void Destruct()
    {
        ship?.Delete();
        ship = null;
        dealer_ship?.Delete();
        dealer_ship = null;
    }

    public void Delete() => Destruct();

    public void create_dealer_ship(uint good)
    {
        DealerShipDesc desc = new();
        desc.position = place!.csys.pos;
        desc.orientation = place.csys.orient;
        desc.casts_shadow = true;
        desc.floor_height = place.csys.pos.Y;
        GoodInfo? package = GoodList.find_by_id(good);
        desc.ship = Archetype.GetShip(GoodList.find_by_id(package!.hullGoodID)!.shipGoodID);
        desc.equipment = package.loadout;
        dealer_ship = new DealerShipObject(room, desc);
    }

    public void create_player_ship()
    {
        ShipDesc desc = new();
        desc.position = place!.csys.pos;
        desc.orientation = place.csys.orient;
        desc.casts_shadow = true;
        desc.floor_height = place.csys.pos.Y;
        malloc_strcpy(ref desc.launch_script, place.launchingScript);
        desc.ship = Archetype.GetShip(Player_GetShipArch());
        desc.equipment = Player_GetEquipment();
        ship = new ShipObject(room, desc);
    }

    public bool play_script()
    {
        string? script = place!.landingScript;
        if (script == null || ship == null)
        {
            return false;
        }
        ship.play_landing_script(script);
        return true;
    }
}

public partial class RoomShips
{
    public static void set_landing(bool landing)
    {
        RoomShips_cpp.landing = landing;
    }

    public bool has_landing_script()
    {
        return player != -1 && ships[player].place!.landingScript != null;
    }

    public bool play_landing_script()
    {
        if (!landing || player == -1)
        {
            return false;
        }
        return ships[player].play_script();
    }

    public void init(RoomObject? room, LocationMarket? market)
    {
        create_slots(room);

        player = find_player_slot();
        if (player != -1 && Player_GetShipArch() != 0 && RtcSlider.is_enabled("player_ship"))
        {
            ships[player].create_player_ship();
        }

        List<LocationMarketGood> goods = [];
        market!.find_goods(goods, GoodInfo.SHIP);
        foreach (LocationMarketGood good in goods)
        {
            int slot = find_sale_slot();
            if (slot != -1)
            {
                ships[slot].create_dealer_ship(good.info.goodID);
            }
        }
    }
}

public static partial class Globals
{
    public static void MountInstance(int instance, Csys csys)
    {
        int arch = EngineHost.Engine.GetInstanceArchetype(instance);
        global::Liberty.Engine.Scene.HardpointInfo info;
        if (!EngineHost.Hardpoint.RetrieveHardpointInfo(arch, global::Liberty.Engine.Scene.PartName.Of("HpMount"), out info))
        {
            info.Point = new Vector(0.0f, 0.0f, 0.0f);
            info.Orientation = Matrix3.Identity;
        }
        EngineHost.Engine.ReleaseArchetype(arch);

        Transform mount = new(info.Orientation, info.Point);
        EngineHost.Engine.SetTransform(instance, csys!.get_transform() * mount.Inverse());
        EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
    }
}

internal static partial class RoomShips_cpp
{
    internal static bool landing = false;
}
