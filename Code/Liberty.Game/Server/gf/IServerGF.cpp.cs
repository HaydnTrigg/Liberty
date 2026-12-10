
namespace Liberty.Game.Server;
using static Liberty.Game.Server.IServerGF_cpp;

public partial class IServerImpl
{
    public override void ReqShipArch(uint arch_id, uint client)
    {
        if (MayOutfit(client))
        {
            Players[client].set_ship_archetype(arch_id);
        }
    }

    public override void ReqHullStatus(float status, uint client)
    {
        if (!Players.is_valid(client) || !MayOutfit(client))
        {
            return;
        }

        PlayerData player = Players[client];
        if ((player.@base & 0x3FFFFFFF) != 0)
        {
            player.set_hull_status(status < 0.0f ? 0.0f : status, true);
        }
    }

    public override void ReqCollisionGroups(StdList<CollisionGroupDesc> groups, uint client)
    {
        if (MayOutfit(client))
        {
            Players[client].set_collision_groups(groups);
        }
    }

    public override void ReqEquipment(EquipDescList equipment, uint client)
    {
        if (MayOutfit(client))
        {
            Players[client].set_equipment(equipment);
        }
    }

    public override void ReqCargo(EquipDescList arg0, uint arg1)
    {
    }

    public override void ReqAddItem(uint good_id, string? hardpoint, int count, float status, bool mounted, uint client)
    {
        if (MayOutfit(client))
        {
            Players[client].add_item(good_id, new CacheString(hardpoint), count, status, mounted, false, true);
        }
    }

    public override void ReqRemoveItem(ushort slot_id, int count, uint client)
    {
        if (MayOutfit(client))
        {
            Players[client].remove_item(slot_id, count, false);
        }
    }

    public override void ReqModifyItem(ushort slot_id, string? hardpoint, int count, float status, bool mounted, uint client)
    {
        if (MayOutfit(client))
        {
            Players[client].modify_item(slot_id, new CacheString(hardpoint), count, status, mounted, false);
        }
    }

    public override void ReqSetCash(int cash, uint client)
    {
        if (MayOutfit(client))
        {
            Players[client].set_money(cash);
        }
    }

    public override void ReqChangeCash(int delta, uint client)
    {
        if (MayOutfit(client))
        {
            Players[client].adjust_cash(delta, false);
        }
    }

    public override void BaseEnter(uint base_id, uint client)
    {
        if (!Players.is_valid(client))
        {
            return;
        }

        PlayerData player = Players[client];
        if ((player.enteredBase & 0x3FFFFFFF) != 0)
        {
            return;
        }

        Universe.IBase? @base = Universe.get_base(base_id);
        if (@base == null)
        {
            return;
        }

        uint lastBase = player.unknown410;
        if (lastBase != 0 && base_id != 0 && lastBase != base_id)
        {
            uint lastSystem = player.system;
            uint system = @base.get_system();

            SystemExitMessage exit = new() { system = lastSystem, toSystem = system, client = client };
            SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_EXIT, exit);

            player.system = system;

            SystemEnterMessage enter = new();
            enter.system = system;
            enter.fromSystem = lastSystem;
            enter.client = client;
            SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_ENTER, enter);
        }

        player.@base = base_id;
        player.unknown3F0 = base_id;
        player.enteredBase = base_id;
        BaseDB.get().enter_base(client, base_id);
        SendPlaceMessage(CONTROLLER_MSG_BASE_ENTER, base_id, client);

        if (!SinglePlayer())
        {
            player.update_worth();
            player.store_landing_equipment();
        }
    }

    public override void BaseExit(uint base_id, uint client)
    {
        if (!Players.is_valid(client))
        {
            return;
        }

        PlayerData player = Players[client];
        uint @base = player.enteredBase;
        if ((@base & 0x3FFFFFFF) == 0 || base_id != @base)
        {
            player.send_null_packet();
            return;
        }

        if ((player.location & 0x3FFFFFFF) != 0)
        {
            Globals.Server.LocationInfoRequest(player.location, client, false);
            Globals.Server.LocationExit(player.location, client);
        }

        SendPlaceMessage(CONTROLLER_MSG_BASE_EXIT, base_id, client);
        BaseDB.get().exit_base(client, base_id);
        player.save();
        player.unknown410 = player.@base;
        player.@base = 0;
        player.enteredBase = 0;
    }

    public override void LocationEnter(uint location_id, uint client)
    {
        if (!Players.is_valid(client))
        {
            return;
        }

        PlayerData player = Players[client];
        if ((player.location & 0x3FFFFFFF) != 0 || (player.@base & 0x3FFFFFFF) == 0)
        {
            return;
        }

        if (BaseDB.get().get_room(location_id) != null)
        {
            player.location = location_id;
            BaseDB.get().enter_location(client, location_id);
            SendPlaceMessage(CONTROLLER_MSG_LOCATION_ENTER, location_id, client);
        }
    }

    public override void LocationExit(uint location_id, uint client)
    {
        if (!Players.is_valid(client))
        {
            return;
        }

        PlayerData player = Players[client];
        if ((player.@base & 0x3FFFFFFF) == 0 || (player.location & 0x3FFFFFFF) == 0 || player.location != location_id)
        {
            player.send_null_packet();
            return;
        }

        SendPlaceMessage(CONTROLLER_MSG_LOCATION_EXIT, location_id, client);
        BaseDB.get().exit_location(client, location_id);
        player.location = 0;
    }

    public override void BaseInfoRequest(uint base_id, uint client, bool enter)
    {
        if (Players.is_valid(client) && (!enter || base_id == Players[client].@base))
        {
            BaseDB.get().base_info_request(client, base_id, enter);
        }
    }

    public override void LocationInfoRequest(uint location_id, uint client, bool enter)
    {
        if (Players.is_valid(client) && (!enter || location_id == Players[client].location))
        {
            BaseDB.get().location_info_request(client, location_id, enter);
        }
    }

    public override void GFGoodBuy(in SGFGoodBuyInfo info, uint client)
    {
        SendGoodMessage(CONTROLLER_MSG_GF_GOOD_BUY, info, client);
    }

    public override void GFGoodSell(in SGFGoodSellInfo info, uint client)
    {
        SendGoodMessage(CONTROLLER_MSG_GF_GOOD_SELL, info, client);
    }

    public override void GFGoodVaporized(in SGFGoodVaporizedInfo info, uint client)
    {
        SendGoodMessage(CONTROLLER_MSG_GF_GOOD_VAPORIZED, info, client);
    }
}

internal static partial class IServerGF_cpp
{
    public partial class GoodMessage<Info>
    {
        public Info info;
        public uint client;
    }

    internal static void SendPlaceMessage(ControllerMessage message, uint place, uint client)
    {
        ControllerArgs data = new() { id = place, client = client };
        SendControllerMessage((int)message, data);
    }

    internal static void SendGoodMessage<Info>(ControllerMessage message, Info info, uint client)
    {
        GoodMessage<Info> data = new() { info = info, client = client };
        SendControllerMessage((int)message, data);
    }

    internal static bool MayOutfit(uint client)
    {
        return SinglePlayer() || Players[client].enteredBase != 0;
    }
}
