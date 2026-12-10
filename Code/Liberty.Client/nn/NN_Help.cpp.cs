
namespace Liberty.Client;
using static Liberty.Client.NN_Help_cpp;

public partial class NN_Help
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        if (!hasTarget && !Player_InBase())
        {
            CShip? ship = CShip.cast(Space_GetPlayer());
            if (ship != null)
            {
                IObjRW? target = ship.get_target();
                if (target != null)
                {
                    targetID = target.get_id();
                    hasTarget = true;
                }
            }
        }

        set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        size.set(@object);
        closeButton = create_button_control("PlayerInfoCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(0.397f, 0.238f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false, false,
            false, false, (int)IDS_CLOSE, 0, 0);
        title = create_text("PlayerInfoTitle", "PageHeader", new Vector(-0.418f, 0.256f, 0.0f), null, 0.836f, 0.03f, 1.65f,
            0x389, 1, 0, true);
        text = create_rich_text("PlayerInfoText", 0.795f, 0.455f, new Vector(-0.409f, 0.208f, 0.0f), true);

        if (hasTarget)
        {
            GameObject? target = ObjDB_FindByID(targetID, (int)OBJDB_ANY);
            if (target != null)
            {
                show_object(target);
            }
            targetID = 0;
            hasTarget = false;
        }
        else
        {
            uint systemName = 0;
            Universe.ISystem? system = Universe.get_system(Player_GetSystem());
            if (system != null)
            {
                systemName = system.get_name();
            }

            RenderDisplayList list = new();
            list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
            if (Player_InBase())
            {
                uint name = locationController.get_base_name();
                if (name != 0 && systemName != 0)
                {
                    string format = "";
                    int second = neuroNetBufferSize / 2;
                    LoadResourceString(0x55C, ref format, 64);
                    string first = "";
                    LoadResourceString(name, ref first, neuroNetBufferSize / 2);
                    NeuroNet_Write(neuroNetBuffer, 0, neuroNetBufferSize / 2, first);
                    string secondText = "";
                    LoadResourceString(systemName, ref secondText, neuroNetBufferSize / 2);
                    NeuroNet_Write(neuroNetBuffer, second, neuroNetBufferSize / 2, secondText);
                    NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize,
                        CFormat.Swprintf(format, NeuroNet_Buffer(), NeuroNet_Read(neuroNetBuffer, second)));
                    AppendNeuroNetText(list);

                    byte visit = 0;
                    uint @base = Player_GetBase();
                    uint ids = FindBaseInfocard(system, @base, ref visit);
                    if (ids != 0)
                    {
                        AppendText(list, "\n\n");
                        RichText_ReadInfocard(ids, list);
                        InfocardMapEntry? entry = null;
                        if (InfocardMap_Find((int)ids, ref entry))
                        {
                            bool goods = (visit & VISITED_COMMODITIES) != 0 && entry!.flag2 != 0;
                            bool equipment = (visit & VISITED_EQUIPMENT) != 0 && entry!.flag1 != 0;
                            bool ships = (visit & VISITED_SHIPS) != 0 && entry!.flag3 != 0;
                            NN_Help_AppendBaseTrade(list, @base, goods, equipment, ships);
                            if ((visit & VISITED_INFO) != 0 && entry!.infocard != 0)
                            {
                                AppendText(list, RICHTEXT_PARAGRAPH);
                                RichText_ReadInfocard(entry.infocard, list);
                            }
                        }
                    }
                }
            }
            else
            {
                GameObject? player = Space_GetPlayer();
                if (player != null)
                {
                    string buffer = "";
                    LoadResourceString(systemName, ref buffer, neuroNetBufferSize);
                    NeuroNet_Write(neuroNetBuffer, 0, neuroNetBufferSize, buffer);
                    NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Buffer());
                    LoadResourceString(0x561, ref buffer, neuroNetBufferSize);
                    NeuroNet_Write(neuroNetBuffer, 0, neuroNetBufferSize, buffer);
                    NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + NeuroNet_Buffer());
                    NavMap_GetGridSquare(player.get_position(), ref buffer, neuroNetBufferSize);
                    NeuroNet_Write(neuroNetBuffer, 0, neuroNetBufferSize, buffer);
                    NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + NeuroNet_Buffer());
                    AppendNeuroNetText(list);
                    Universe.IZone? zone = NavMap_FindZone(system, player.get_position(), true, false, false);
                    if (zone != null)
                    {
                        AppendText(list, "\n\n");
                        RichText_ReadInfocard(zone.get_name(), list);
                        AppendText(list, RICHTEXT_PARAGRAPH);
                        RichText_ReadInfocard(zone.get_ids_info(), list);
                    }
                }
            }
            text!.clear();
            text.append(list);
            list.Delete();
        }

        set_offset(new Vector(0.0f, 0.0f, 0.0f));
        move_to(transform.Translation);
        return base.setup(parent, param);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message == WIN_CLICKED && arg1 == MsgArg.Of(closeButton))
        {
            NeuroNet_CloseWindow();
            return 1;
        }
        return 0;
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == WIN_COMMAND_HIDE)
        {
            Win3D_SetParent(this, null);
            Win3D_Destroy(this);
            return true;
        }
        return base.handle_command(command, arg1, arg2);
    }

    public void show_object(GameObject? @object)
    {
        if (@object == null)
        {
            return;
        }
        CSimple? simple = CSimple.cast(@object.CBase_state.cobj);
        if (simple == null)
        {
            return;
        }

        uint infocard = 0;
        uint type = simple.type;
        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        byte visit = HUD_GetVisitFlags(simple);
        string name = "";

        if ((visit & VISITED_SEEN) == 0)
        {
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, "");
            LoadName(HUD_GetTypeName(simple), ref name);
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + name);
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text()!.ToUpperInvariant());
            title!.handle_message(TEXT_SET_TEXT, NeuroNet_Text(), 0);
            string loaded = "";
            LoadResourceString(0xD6EF, ref loaded, neuroNetBufferSize);
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, loaded);
            AppendNeuroNetText(list);
        }
        else
        {
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, "");
            LoadName(Ship_GetObjectName(simple), ref name);
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + name);
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text()!.ToUpperInvariant());
            title!.handle_message(TEXT_SET_TEXT, NeuroNet_Text(), 0);

            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, "");
            GameObject? player = Space_GetPlayer();
            WString pilot = new();
            Ship_GetPilotName(simple, pilot);
            if (!pilot.empty())
            {
                AppendString(0x454);
                NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + pilot.str);
                NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + "\n");
            }

            if (player != null && (type & (OBJ_SHIPS | OBJ_STATION)) != 0)
            {
                int attitude = NeuroNet_GetAttitude(player, @object);
                AppendString(0x455);
                switch (attitude)
                {
                    case -1:
                        AppendString(0x466);
                        break;
                    case 0:
                        AppendString(0x467);
                        break;
                    case 1:
                        AppendString(0x468);
                        break;
                }
                NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + "\n");
            }

            if ((type & OBJ_SHIPS) != 0)
            {
                float max = simple.get_max_hit_pts();
                AppendString(0x457);
                AppendPercent(FloatToInt(simple.get_hit_pts() / max * 100.0f));
                if ((simple.objectClass & CObject.Class.CEQOBJ_MASK) == CObject.Class.CEQOBJ_MASK)
                {
                    float capacity = 0.0f;
                    float strength = 0.0f;
                    HUD_GetShieldPoints((CEqObj)simple, ref capacity, ref strength,
                        ref global::System.Runtime.CompilerServices.Unsafe.NullRef<bool>());
                    if (capacity > 0.0f)
                    {
                        AppendString(0x464);
                        AppendPercent(FloatToInt(strength / capacity * 100.0f));
                    }
                }
                if ((simple.objectClass & CObject.Class.CSHIP_OBJECT) == CObject.Class.CSHIP_OBJECT)
                {
                    CShip ship = (CShip)simple;
                    uint group = ship.get_group_name();
                    if (group != 0)
                    {
                        AppendString(0x456);
                        string groupName = "";
                        LoadName(group, ref groupName);
                        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + groupName);
                        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + "\n");
                        uint affiliation = 0;
                        Reputation.Vibe.GetAffiliation(ship.get_vibe(), ref affiliation, false);
                        uint ids = Reputation.get_info_card(affiliation);
                        if (ids > 0)
                        {
                            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + "\n");
                            infocard = ids;
                        }
                    }
                }
            }

            if ((type & OBJ_WAYPOINT) != 0)
            {
                bool isPlayer = false;
                int index = 0;
                if (hudWaypoint!.get_waypoint(ref isPlayer, ref index))
                {
                    if (isPlayer)
                    {
                        AppendString(0x465);
                        NeuroNet_Write(neuroNetBuffer, 0, neuroNetBufferSize, CFormat.Swprintf("%d\n", index + 1));
                        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + NeuroNet_Buffer());
                    }
                    else
                    {
                        MissionObjective? objective = Player_GetObjective(index);
                        if (objective != null)
                        {
                            string formatted = "";
                            objective.text.sprintf(ref formatted, neuroNetBufferSize);
                            NeuroNet_Write(neuroNetBuffer, 0, neuroNetBufferSize, formatted);
                            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + NeuroNet_Buffer());
                            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + "\n");
                        }
                    }
                }
            }

            if ((type & OBJ_LOOT) != 0)
            {
                title.handle_message(TEXT_SET_TEXT, NeuroNet_Text(), 0);
                CLoot? loot = CLoot.cast(@object.CBase_state.cobj);
                if (loot != null)
                {
                    Archetype.Equipment? contents = loot.contents_arch();
                    if (contents != null)
                    {
                        GoodInfo? info = GoodList.find_by_archetype(contents.get_id());
                        if (info != null)
                        {
                            infocard = (uint)info.idsInfo;
                        }
                        else
                        {
                            infocard = contents.idsInfo;
                        }
                    }
                }
            }

            if (neuroNetText[0] != 0)
            {
                AppendNeuroNetText(list);
            }
            if (infocard > 0)
            {
                RichText_ReadInfocard(infocard, list);
            }

            CEqObj? eqobj = CEqObj.cast(@object.CBase_state.cobj);
            if (eqobj != null)
            {
                uint ids = 0;
                Reputation.Vibe.GetInfocard(eqobj.get_vibe(), ref ids);
                if (ids != 0)
                {
                    RichText_ReadInfocard(ids, list);
                    AppendText(list, "\n");
                    uint @base = eqobj.@base;
                    InfocardMapEntry? entry = null;
                    if (InfocardMap_Find((int)ids, ref entry) && @base != 0)
                    {
                        bool goods = (visit & VISITED_COMMODITIES) != 0;
                        bool equipment = (visit & VISITED_EQUIPMENT) != 0;
                        bool ships = (visit & VISITED_SHIPS) != 0;
                        NN_Help_AppendBaseTrade(list, @base, goods, equipment, ships);
                        AppendText(list, "\n");
                        if ((visit & VISITED_INFO) != 0 && entry!.infocard != 0)
                        {
                            RichText_ReadInfocard(entry.infocard, list);
                            AppendText(list, "\n");
                        }
                    }
                }
            }
            pilot.Delete();
        }

        text!.clear();
        text.append(list);
        text.scroll_to_start();
        list.Delete();
    }
}

public static partial class Globals
{
    public static void NN_Help_AppendBaseTrade(RenderDisplayList list, uint @base, bool goods, bool equipment, bool ships)
    {
        BaseData? data = BaseDataList_get()!.get_base_data(@base);
        if (data == null || (!goods && !equipment && !ships))
        {
            return;
        }
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        LocationMarket market = new();
        market.init(data.get_price_variance(), data);

        if (ships)
        {
            AppendHeading(list, IDS_TRADE_SHIPS);
            StdList<LocationMarketGood?> packages = new();
            market.find_goods(packages, GoodInfo.SHIP);
            int count = 0;
            foreach (LocationMarketGood? package in packages)
            {
                GoodInfo? packageInfo = GoodList.find_by_id(package!.info.goodID);
                GoodInfo? hull = packageInfo != null ? GoodList.find_by_id(packageInfo.hullGoodID) : null;
                Archetype.Ship? ship = hull != null ? Archetype.GetShip(hull.shipGoodID) : null;
                if (ship == null)
                {
                    continue;
                }
                RichText_ReadInfocard(ship.idsName, list);
                AppendText(list, "\n     ");
                count++;
            }
            if (count == 0)
            {
                RichText_ReadInfocard(IDS_TRADE_NONE, list);
            }
        }

        if (goods)
        {
            AppendHeading(list, IDS_TRADE_CHEAP);
            StdList<LocationMarketGood?> sold = new();
            market.find_goods(sold, GoodInfo.COMMODITY);
            SortGoods(sold);
            int count = 0;
            foreach (LocationMarketGood? good in sold)
            {
                if (good!.count <= 0)
                {
                    continue;
                }
                uint arch = Good2Arch(good.info.goodID);
                Archetype.Equipment? item = Archetype.GetEquipment(arch);
                GoodInfo? info = GoodList.find_by_archetype(arch);
                if (item == null || info == null)
                {
                    continue;
                }
                float price = market.get_price(info.goodID);
                if (price <= info.goodBuyPrice)
                {
                    AppendPricedItem(list, item.idsName, price);
                    count++;
                }
            }
            if (count == 0)
            {
                RichText_ReadInfocard(IDS_TRADE_NONE, list);
            }

            AppendHeading(list, IDS_TRADE_DEAR);
            count = 0;
            foreach (GoodInfo? good in GoodList_get()!.goods)
            {
                if (good!.archID == 0)
                {
                    continue;
                }
                Archetype.Equipment? item = Archetype.GetEquipment(good.archID);
                GoodInfo? info = GoodList.find_by_archetype(good.archID);
                if (item == null || info == null)
                {
                    continue;
                }
                float price = market.get_price(info.goodID);
                if (price >= info.goodSellPrice)
                {
                    AppendPricedItem(list, item.idsName, price);
                    count++;
                }
            }
            if (count == 0)
            {
                RichText_ReadInfocard(IDS_TRADE_NONE, list);
            }
        }

        if (equipment)
        {
            AppendHeading(list, IDS_TRADE_EQUIPMENT);
            int count = 0;
            StdList<LocationMarketGood?> items = new();
            market.find_goods(items, GoodInfo.EQUIPMENT);
            SortGoods(items);
            foreach (LocationMarketGood? good in items)
            {
                if (good!.count <= 0)
                {
                    continue;
                }
                Archetype.Equipment? item = Archetype.GetEquipment(Good2Arch(good.info.goodID));
                if (item != null && item.get_hp_type() != HP_AMMO)
                {
                    RichText_ReadInfocard(item.idsName, list);
                    AppendText(list, "\n     ");
                    count++;
                }
            }
            if (count == 0)
            {
                RichText_ReadInfocard(IDS_TRADE_NONE, list);
            }
        }
    }

    public static bool NN_Help_FindMissionSolar(uint @base, ref Vector position, ref int infocard)
    {
        ReadMissionCreatedSolars();
        foreach (MissionCreatedSolar solar in missionCreatedSolars)
        {
            if (solar.@base == @base)
            {
                position = solar.position;
                infocard = solar.infocard;
                return true;
            }
        }
        return false;
    }

    public static void CensusMissionSolars(CensusWriter census)
    {
        ReadMissionCreatedSolars();
        census.section("client.mission_solar");
        for (int i = 0; i < missionCreatedSolars.size(); i++)
        {
            MissionCreatedSolar solar = missionCreatedSolars[i];
            using CensusScope scope = new(census, "mission_solar[%u]", (uint)i);
            census.hex("base", solar.@base);
            census.vector("pos", solar.position);
            census.integer("ids_info", solar.infocard);
        }
        using CensusScope scope2 = new(census, "mission_solar");
        census.integer("count", (long)missionCreatedSolars.size());
    }
}

internal static partial class NN_Help_cpp
{
    internal static WINFACTORY<NN_Help> factory;
    internal const uint IDS_TRADE_DEAR = 0x667;
    internal const uint IDS_TRADE_CHEAP = 0x668;
    internal const uint IDS_TRADE_SHIPS = 0x669;
    internal const uint IDS_TRADE_EQUIPMENT = 0x66A;
    internal const uint IDS_TRADE_NONE = 0x67B;
    internal static uint targetID = 0;
    internal static bool hasTarget = false;

    public partial class MissionCreatedSolar
    {
        public uint @base;
        public Vector position;
        public int infocard;
    }

    internal static StdVector<MissionCreatedSolar> missionCreatedSolars = new(() => new MissionCreatedSolar());
    internal static bool missionCreatedSolarsRead = false;

    internal static void ReadMissionCreatedSolars()
    {
        if (missionCreatedSolarsRead)
        {
            return;
        }
        missionCreatedSolarsRead = true;

        string path = "";
        GetFileSysPath(ref path, "Universe\\MissionCreatedSolars.ini", null);
        using INI_Reader ini = new();
        if (!ini.open(path, false))
        {
            return;
        }
        while (ini.read_header())
        {
            if (!ini.is_header("MissionCreatedSolar"))
            {
                continue;
            }
            bool hasBase = false;
            bool hasPos = false;
            bool hasInfo = false;
            MissionCreatedSolar solar = new();
            while (ini.read_value())
            {
                if (ini.is_value("base"))
                {
                    solar.@base = CreateID(ini.get_value_string());
                    hasBase = true;
                }
                else if (ini.is_value("ids_info"))
                {
                    solar.infocard = FloatToInt(ini.get_value_float(0));
                    hasInfo = true;
                }
                else if (ini.is_value("pos"))
                {
                    solar.position = ini.get_vector();
                    hasPos = true;
                }
                if (hasBase && hasInfo && hasPos)
                {
                    missionCreatedSolars.push_back(new MissionCreatedSolar
                    {
                        @base = solar.@base,
                        position = solar.position,
                        infocard = solar.infocard,
                    });
                    hasBase = false;
                    hasPos = false;
                    hasInfo = false;
                }
            }
        }
    }

    internal static void AppendText(RenderDisplayList list, string? text)
    {
        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, text);
        string buffer = NeuroNet_Text()!;
        RichText_Read(buffer, (uint)buffer.Length, list, false);
    }

    internal static void AppendNeuroNetText(RenderDisplayList list)
    {
        string text = NeuroNet_Text()!;
        RichText_Read(text, (uint)text.Length, list, false);
    }

    internal static void AppendString(uint ids)
    {
        string buffer = "";
        LoadResourceString(ids, ref buffer, neuroNetBufferSize);
        NeuroNet_Write(neuroNetBuffer, 0, neuroNetBufferSize, buffer);
        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + NeuroNet_Buffer());
    }

    internal static void AppendPercent(int value)
    {
        NeuroNet_Write(neuroNetBuffer, 0, neuroNetBufferSize, CFormat.Swprintf("%d\n", value));
        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text() + NeuroNet_Buffer());
    }

    internal static void LoadName(uint ids, ref string text)
    {
        if (LoadResourceString(ids, ref text, 128) == 0)
        {
            text = "";
        }
    }

    internal static void AppendHeading(RenderDisplayList list, uint ids)
    {
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_HEADING_STYLE)));
        AppendText(list, "\n");
        RichText_ReadInfocard(ids, list);
        AppendText(list, "\n    ");
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
    }

    internal static void AppendPricedItem(RenderDisplayList list, uint name, float price)
    {
        RichText_ReadInfocard(name, list);
        string buffer = "";
        FormatNumber(ref buffer, FloatToInt(price), -1);
        NeuroNet_Write(neuroNetBuffer, 0, neuroNetBufferSize, buffer);
        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, " " + NeuroNet_Buffer() + "\n     ");
        AppendNeuroNetText(list);
    }

    internal static void SortGoods(StdList<LocationMarketGood?> goods)
    {
        StdVector<SortedGood> sorted = new(() => new SortedGood());
        StdVector<GoodName> names = new(() => new GoodName());
        names.resize(goods.size());
        int i = 0;
        foreach (LocationMarketGood? good in goods)
        {
            sorted.push_back(new SortedGood { good = good, index = i });
            Archetype.Equipment? equipment = Archetype.GetEquipment(Good2Arch(good!.info.goodID));
            if (equipment == null)
            {
                names[i].text = "";
            }
            else
            {
                string name = "";
                LoadResourceString(equipment.idsName, ref name, 64);
                names[i].text = name;
            }
            i++;
        }
        Std.stable_sort(sorted.begin(), sorted.end(), (SortedGood a, SortedGood b) =>
        {
            return CRuntime.StrICmp(names[a.index].text, names[b.index].text) < 0;
        });
        goods.clear();
        foreach (SortedGood good in sorted)
        {
            goods.push_back(good.good);
        }
    }

    internal static uint FindBaseInfocard(Universe.ISystem? system, uint @base, ref byte visit)
    {
        Universe.ISystem.Object @object = new();
        uint count = system!.get_object_count();
        for (int pass = 0; pass < 2; pass++)
        {
            for (uint i = 0; i < count; i++)
            {
                if (!system.get_object((int)i, @object))
                {
                    continue;
                }
                if ((pass == 0 ? @object.baseID : @object.dockWith) != @base)
                {
                    continue;
                }
                visit = @object.visit;
                uint ids = @object.idsInfo;
                byte state = 0;
                Player_GetVisitedState(CreateID(@object.nickname), ref state);
                visit |= state;
                if (ids != 0)
                {
                    return ids;
                }
                break;
            }
        }

        ReadMissionCreatedSolars();
        foreach (MissionCreatedSolar solar in missionCreatedSolars)
        {
            if (solar.@base == @base)
            {
                return (uint)solar.infocard;
            }
        }
        return 0;
    }
}
