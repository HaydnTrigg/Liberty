using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Files;
using Liberty.Files.Text;
using Liberty.Game.Common;
using Liberty.Files.Ini;

namespace Liberty.Client.Screens;

public class NeuroNetHelp : WindowControl
{
    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The information window has no controls."); set; }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        ObjectId targetId = ObjectId.None;
        bool hasTarget = false;
        if (!Player.IsDocked())
        {
            if (Ship.Cast(Space.GetPlayer()) is { } ship)
            {
                if (ship.GetTarget() is { } target)
                {
                    targetId = target.GetId();
                    hasTarget = true;
                }
            }
        }

        SetModel("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        Size.Set(Object);
        Controls = new ControlSet(this);
        if (hasTarget)
        {
            if (ObjectDatabase.FindById(targetId, ObjectKind.Any) is { } target)
            {
                ShowObject(target);
            }
        }
        else
        {
            StringId systemName = StringId.None;
            Universe.StarSystem? system = Universe.GetSystem(Player.System);
            if (system != null)
            {
                systemName = system.GetName();
            }

            RenderDisplayList list = new();
            list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
            if (Player.IsDocked())
            {
                StringId baseName = LocationController.Instance.GetBaseName();
                if (baseName != StringId.None && system != null && systemName != StringId.None)
                {
                    string format = "";
                    int systemNameOffset = NeuroNet.BufferSize / 2;
                    format = ResourceStrings.Load(NeuroNetArrivalText.IdsArrivalPlace, 64);
                    string baseNameText = ResourceStrings.Load(baseName, NeuroNet.BufferSize / 2);
                    NeuroNet.Write(NeuroNet.BufferCharacters, 0, NeuroNet.BufferSize / 2, baseNameText);
                    string systemNameText = ResourceStrings.Load(systemName, NeuroNet.BufferSize / 2);
                    NeuroNet.Write(NeuroNet.BufferCharacters, systemNameOffset, NeuroNet.BufferSize / 2, systemNameText);
                    NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize,
                        ResourceFormat.FormatWide(format, NeuroNet.Buffer(), NeuroNet.Read(NeuroNet.BufferCharacters, systemNameOffset)));
                    AppendNeuroNetText(list);

                    VisitState visit = default;
                    BaseId @base = Player.GetBase();
                    StringId baseInfocard = FindBaseInfocard(system, @base, ref visit);
                    if (baseInfocard != StringId.None)
                    {
                        AppendText(list, "\n\n");
                        RichText.ReadInfocard(baseInfocard, list);
                        InfocardMapEntry? entry = null;
                        if (InfocardMap.Find(baseInfocard, ref entry))
                        {
                            bool includeGoods = visit.HasFlag(VisitState.Commodities) && entry.TradesGoods != 0;
                            bool includeEquipment = visit.HasFlag(VisitState.Equipment) && entry.TradesEquipment != 0;
                            bool includeShips = visit.HasFlag(VisitState.Ships) && entry.TradesShips != 0;
                            AppendBaseTrade(list, @base, includeGoods, includeEquipment, includeShips);
                            if (visit.HasFlag(VisitState.Infocard) && entry.Infocard != StringId.None)
                            {
                                AppendText(list, RichText.Paragraph);
                                RichText.ReadInfocard(entry.Infocard, list);
                            }
                        }
                    }
                }
            }
            else
            {
                if (Space.GetPlayer() is { } player)
                {
                    string buffer = ResourceStrings.Load(systemName, NeuroNet.BufferSize);
                    NeuroNet.Write(NeuroNet.BufferCharacters, 0, NeuroNet.BufferSize, buffer);
                    NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Buffer());
                    buffer = ResourceStrings.Load(HudObjectText.IdsSystemSeparator, NeuroNet.BufferSize);
                    NeuroNet.Write(NeuroNet.BufferCharacters, 0, NeuroNet.BufferSize, buffer);
                    NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + NeuroNet.Buffer());
                    NeuroNetNavMap.GetGridSquare(player.GetPosition(), ref buffer);
                    NeuroNet.Write(NeuroNet.BufferCharacters, 0, NeuroNet.BufferSize, buffer);
                    NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + NeuroNet.Buffer());
                    AppendNeuroNetText(list);
                    if (NeuroNetNavMap.FindZone(Universe.RequireSystem(Player.System), player.GetPosition(), true, false) is { } zone)
                    {
                        AppendText(list, "\n\n");
                        RichText.ReadInfocard(zone.GetName(), list);
                        AppendText(list, RichText.Paragraph);
                        RichText.ReadInfocard(zone.GetIdsInfo(), list);
                    }
                }
            }
            Controls.InformationText.Clear();
            Controls.InformationText.Append(list);
            list.Delete();
        }

        SetOffset(new Vector(0.0f, 0.0f, 0.0f));
        MoveTo(Transform.Translation);
        return base.Setup(parent, setup);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked && sender == Controls.CloseButton)
        {
            NeuroNet.CloseWindow();
            return true;
        }
        return false;
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.Hide)
        {
            WindowManager.SetParent(this, null);
            WindowManager.Destroy(this);
            return true;
        }
        return base.HandleCommand(command, sender, value);
    }

    public void ShowObject(ClientGameObject? @object)
    {
        if (@object == null)
        {
            return;
        }
        if (SimpleObject.Cast(@object.Link.CommonObject) is not { } simple)
        {
            return;
        }

        StringId infocard = StringId.None;
        ObjectType type = simple.Type;
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        VisitState visit = HudObjectInfo.GetVisitState(simple);
        string name = "";

        if (!visit.HasFlag(VisitState.Seen))
        {
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, "");
            LoadName(HudObjectInfo.GetTypeName(simple), ref name);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + name);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text().ToUpperInvariant());
            Controls.Title.ReplaceText(NeuroNet.Text());
            string loaded = ResourceStrings.Load(IdsNoInformation, NeuroNet.BufferSize);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, loaded);
            AppendNeuroNetText(list);
        }
        else
        {
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, "");
            LoadName(ObjectNames.GetNameResourceId(simple), ref name);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + name);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text().ToUpperInvariant());
            Controls.Title.ReplaceText(NeuroNet.Text());

            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, "");
            ClientGameObject? player = Space.GetPlayer();
            WString pilot = new();
            ObjectNames.GetPilotName(simple, pilot);
            if (!pilot.Empty())
            {
                AppendString(IdsPilot);
                NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + pilot.Value);
                NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + "\n");
            }

            if (player != null && (type.IsShip || type == ObjectType.Station))
            {
                Standing standing = NeuroNet.GetStanding(player, @object);
                AppendString(IdsAttitude);
                switch (standing)
                {
                    case Standing.Hostile:
                        AppendString(IdsHostile);
                        break;
                    case Standing.Neutral:
                        AppendString(IdsNeutral);
                        break;
                    case Standing.Friendly:
                        AppendString(IdsFriendly);
                        break;
                }
                NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + "\n");
            }

            if (type.IsShip)
            {
                float maxHitPoints = simple.GetMaxHitPoints();
                AppendString(IdsHealth);
                AppendPercent(FloatToInt(simple.GetHitPoints() / maxHitPoints * 100.0f));
                if (simple is EquippedObject)
                {
                    HudObjectInfo.GetShieldPoints((EquippedObject)simple, out float capacity, out float strength, out _);
                    if (capacity > 0.0f)
                    {
                        AppendString(IdsShield);
                        AppendPercent(FloatToInt(strength / capacity * 100.0f));
                    }
                }
                if (simple is Ship)
                {
                    Ship ship = (Ship)simple;
                    StringId group = ship.GetGroupName();
                    if (group != StringId.None)
                    {
                        AppendString(IdsFaction);
                        string groupName = "";
                        LoadName(group, ref groupName);
                        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + groupName);
                        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + "\n");
                        ReputationGroupId affiliation = default;
                        Reputation.Vibe.GetAffiliation(ship.GetVibe(), ref affiliation, false);
                        StringId factionInfocard = Reputation.GetInfoCard(affiliation);
                        if (factionInfocard != StringId.None)
                        {
                            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + "\n");
                            infocard = factionInfocard;
                        }
                    }
                }
            }

            if (type == ObjectType.Waypoint)
            {
                bool isPlayer = false;
                int index = 0;
                if (HudWaypoint.Required.GetWaypoint(ref isPlayer, ref index))
                {
                    if (isPlayer)
                    {
                        AppendString(IdsPlayerWaypoint);
                        NeuroNet.Write(NeuroNet.BufferCharacters, 0, NeuroNet.BufferSize, $"{(index + 1)}\n");
                        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + NeuroNet.Buffer());
                    }
                    else
                    {
                        if (Player.GetObjective(index) is { } objective)
                        {
                            string formatted = "";
                            objective.Text.Format(ref formatted, NeuroNet.BufferSize);
                            NeuroNet.Write(NeuroNet.BufferCharacters, 0, NeuroNet.BufferSize, formatted);
                            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + NeuroNet.Buffer());
                            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + "\n");
                        }
                    }
                }
            }

            if (type == ObjectType.Loot)
            {
                Controls.Title.ReplaceText(NeuroNet.Text());
                if (Loot.Cast(@object.Link.CommonObject) is { } loot)
                {
                    if (loot.ContentsArchetype() is { } contents)
                    {
                        if (GoodList.FindByArchetype(contents.GetId()) is { } good)
                        {
                            infocard = good.IdsInfo;
                        }
                        else
                        {
                            infocard = contents.IdsInfo;
                        }
                    }
                }
            }

            if (NeuroNet.TextCharacters[0] != 0)
            {
                AppendNeuroNetText(list);
            }
            if (infocard != StringId.None)
            {
                RichText.ReadInfocard(infocard, list);
            }

            if (EquippedObject.Cast(@object.Link.CommonObject) is { } equippedObject)
            {
                StringId factionInfocard = StringId.None;
                Reputation.Vibe.GetInfocard(equippedObject.GetVibe(), ref factionInfocard);
                if (factionInfocard != StringId.None)
                {
                    RichText.ReadInfocard(factionInfocard, list);
                    AppendText(list, "\n");
                    BaseId @base = equippedObject.Base;
                    InfocardMapEntry? entry = null;
                    if (InfocardMap.Find(factionInfocard, ref entry) && @base != BaseId.None)
                    {
                        bool includeGoods = visit.HasFlag(VisitState.Commodities);
                        bool includeEquipment = visit.HasFlag(VisitState.Equipment);
                        bool includeShips = visit.HasFlag(VisitState.Ships);
                        AppendBaseTrade(list, @base, includeGoods, includeEquipment, includeShips);
                        AppendText(list, "\n");
                        if (visit.HasFlag(VisitState.Infocard) && entry.Infocard != StringId.None)
                        {
                            RichText.ReadInfocard(entry.Infocard, list);
                            AppendText(list, "\n");
                        }
                    }
                }
            }
            pilot.Delete();
        }

        Controls.InformationText.Clear();
        Controls.InformationText.Append(list);
        Controls.InformationText.ScrollToStart();
        list.Delete();
    }

    public static void AppendBaseTrade(RenderDisplayList list, BaseId @base, bool includeGoods, bool includeEquipment, bool includeShips)
    {
        BaseData? baseData = BaseDataList.Required.GetBaseData(@base);
        if (baseData == null || (!includeGoods && !includeEquipment && !includeShips))
        {
            return;
        }
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        LocationMarket market = new();
        market.Init(baseData.PriceVariance, baseData);

        if (includeShips)
        {
            AppendHeading(list, IdsTradeShips);
            List<LocationMarketGood> packages = [];
            market.FindGoods(packages, GoodType.Ship);
            int count = 0;
            foreach (LocationMarketGood package in packages)
            {
                GoodInfo? packageInfo = GoodList.FindById(package.Entry.GoodId);
                GoodInfo? hull = packageInfo != null ? GoodList.FindById(packageInfo.HullGoodId) : null;
                if ((hull != null ? Archetype.GetShip(hull.ShipArchetypeId) : null) is not { } ship)
                {
                    continue;
                }
                RichText.ReadInfocard(ship.IdsName, list);
                AppendText(list, "\n     ");
                count++;
            }
            if (count == 0)
            {
                RichText.ReadInfocard(IdsTradeNone, list);
            }
        }

        if (includeGoods)
        {
            AppendHeading(list, IdsTradeCheap);
            List<LocationMarketGood> sold = [];
            market.FindGoods(sold, GoodType.Commodity);
            SortGoods(sold);
            int count = 0;
            foreach (LocationMarketGood good in sold)
            {
                if (good.Count <= 0)
                {
                    continue;
                }
                ArchetypeId archetypeId = GoodList.GetArchetypeId(good.Entry.GoodId);
                Archetype.Equipment? item = Archetype.GetEquipment(archetypeId);
                GoodInfo? goodInfo = GoodList.FindByArchetype(archetypeId);
                if (item == null || goodInfo == null)
                {
                    continue;
                }
                float price = market.GetPrice(goodInfo.GoodId);
                if (price <= goodInfo.GoodBuyPrice)
                {
                    AppendPricedItem(list, item.IdsName, price);
                    count++;
                }
            }
            if (count == 0)
            {
                RichText.ReadInfocard(IdsTradeNone, list);
            }

            AppendHeading(list, IdsTradeDear);
            count = 0;
            foreach (GoodInfo? good in GoodList.Get().Goods)
            {
                if (good.ArchetypeId == ArchetypeId.None)
                {
                    continue;
                }
                Archetype.Equipment? item = Archetype.GetEquipment(good.ArchetypeId);
                GoodInfo? archetypeGood = GoodList.FindByArchetype(good.ArchetypeId);
                if (item == null || archetypeGood == null)
                {
                    continue;
                }
                float price = market.GetPrice(archetypeGood.GoodId);
                if (price >= archetypeGood.GoodSellPrice)
                {
                    AppendPricedItem(list, item.IdsName, price);
                    count++;
                }
            }
            if (count == 0)
            {
                RichText.ReadInfocard(IdsTradeNone, list);
            }
        }

        if (includeEquipment)
        {
            AppendHeading(list, IdsTradeEquipment);
            int count = 0;
            List<LocationMarketGood> items = [];
            market.FindGoods(items, GoodType.Equipment);
            SortGoods(items);
            foreach (LocationMarketGood good in items)
            {
                if (good.Count <= 0)
                {
                    continue;
                }
                Archetype.Equipment? item = Archetype.GetEquipment(GoodList.GetArchetypeId(good.Entry.GoodId));
                if (item != null && item.GetHardpointType() != HardpointType.Ammo)
                {
                    RichText.ReadInfocard(item.IdsName, list);
                    AppendText(list, "\n     ");
                    count++;
                }
            }
            if (count == 0)
            {
                RichText.ReadInfocard(IdsTradeNone, list);
            }
        }
    }

    public static bool FindMissionSolar(BaseId @base, ref Vector position, ref StringId infocard)
    {
        ReadMissionCreatedSolars();
        foreach (MissionCreatedSolar solar in s_missionCreatedSolars)
        {
            if (solar.Base == @base)
            {
                position = solar.Position;
                infocard = solar.Infocard;
                return true;
            }
        }
        return false;
    }

    public static void WriteCensus(CensusWriter census)
    {
        ReadMissionCreatedSolars();
        census.Section("client.mission_solar");
        for (int solarIndex = 0; solarIndex < s_missionCreatedSolars.Count; solarIndex++)
        {
            MissionCreatedSolar solar = s_missionCreatedSolars[solarIndex];
            using CensusScope scope = new(census, $"mission_solar[{(uint)solarIndex}]");
            census.Hex("base", solar.Base.Value);
            census.Vector("pos", solar.Position);
            census.Integer("ids_info", solar.Infocard);
        }
        using CensusScope countScope = new(census, "mission_solar");
        census.Integer("count", s_missionCreatedSolars.Count);
    }

    internal const StringId IdsTradeDear = (StringId)0x667;
    internal const StringId IdsTradeCheap = (StringId)0x668;
    internal const StringId IdsTradeShips = (StringId)0x669;
    internal const StringId IdsTradeEquipment = (StringId)0x66A;
    internal const StringId IdsTradeNone = (StringId)0x67B;

    public class MissionCreatedSolar
    {
        public BaseId Base;
        public Vector Position;
        public StringId Infocard;
    }

    internal static readonly List<MissionCreatedSolar> s_missionCreatedSolars = [];
    internal static bool s_missionCreatedSolarsRead;

    internal static void ReadMissionCreatedSolars()
    {
        if (s_missionCreatedSolarsRead)
        {
            return;
        }
        s_missionCreatedSolarsRead = true;

        string path = DataFolder.Path("Universe\\MissionCreatedSolars.ini");
        IniReader ini = new();
        if (!ini.Open(path))
        {
            return;
        }
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("MissionCreatedSolar"))
            {
                continue;
            }
            bool hasBase = false;
            bool hasPosition = false;
            bool hasInfocard = false;
            MissionCreatedSolar solar = new();
            while (ini.ReadValue())
            {
                if (ini.IsValue("base"))
                {
                    solar.Base = BaseId.FromNickname(ini.Value);
                    hasBase = true;
                }
                else if (ini.IsValue("ids_info"))
                {
                    solar.Infocard = (StringId)FloatToInt(ini.GetFloat(0));
                    hasInfocard = true;
                }
                else if (ini.IsValue("pos"))
                {
                    solar.Position = ini.GetVector();
                    hasPosition = true;
                }
                if (hasBase && hasInfocard && hasPosition)
                {
                    s_missionCreatedSolars.Add(new MissionCreatedSolar
                    {
                        Base = solar.Base,
                        Position = solar.Position,
                        Infocard = solar.Infocard,
                    });
                    hasBase = false;
                    hasPosition = false;
                    hasInfocard = false;
                }
            }
        }
    }

    internal static void AppendText(RenderDisplayList list, string? text)
    {
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, text);
        string buffer = NeuroNet.Text();
        RichText.Read(buffer, (uint)buffer.Length, list, false);
    }

    internal static void AppendNeuroNetText(RenderDisplayList list)
    {
        string text = NeuroNet.Text();
        RichText.Read(text, (uint)text.Length, list, false);
    }

    internal static void AppendString(StringId stringId)
    {
        string buffer = ResourceStrings.Load(stringId, NeuroNet.BufferSize);
        NeuroNet.Write(NeuroNet.BufferCharacters, 0, NeuroNet.BufferSize, buffer);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + NeuroNet.Buffer());
    }

    internal static void AppendPercent(int value)
    {
        NeuroNet.Write(NeuroNet.BufferCharacters, 0, NeuroNet.BufferSize, value.ToString(CultureInfo.InvariantCulture) + "\n");
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text() + NeuroNet.Buffer());
    }

    internal static void LoadName(StringId stringId, ref string text)
    {
        text = ResourceStrings.Load(stringId, 128);
        if (text.Length == 0)
        {
            text = "";
        }
    }

    internal static void AppendHeading(RenderDisplayList list, StringId headingId)
    {
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Heading)));
        AppendText(list, "\n");
        RichText.ReadInfocard(headingId, list);
        AppendText(list, "\n    ");
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
    }

    internal static void AppendPricedItem(RenderDisplayList list, StringId nameId, float price)
    {
        RichText.ReadInfocard(nameId, list);
        string buffer = "";
        NeuroNetInventory.FormatNumber(ref buffer, FloatToInt(price), NeuroNetInventory.IdsCurrencySymbol);
        NeuroNet.Write(NeuroNet.BufferCharacters, 0, NeuroNet.BufferSize, buffer);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, " " + NeuroNet.Buffer() + "\n     ");
        AppendNeuroNetText(list);
    }

    internal static void SortGoods(List<LocationMarketGood> goods)
    {
        List<(LocationMarketGood Good, string Name)> named = [];
        foreach (LocationMarketGood good in goods)
        {
            string name = "";
            if (Archetype.GetEquipment(GoodList.GetArchetypeId(good.Entry.GoodId)) is { } equipment)
            {
                name = ResourceStrings.Load(equipment.IdsName, 64);
            }
            named.Add((good, name));
        }
        goods.Clear();
        foreach ((LocationMarketGood good, string _) in named.OrderBy(entry => entry.Name, AsciiLowerCaseComparer.Instance))
        {
            goods.Add(good);
        }
    }

    internal static StringId FindBaseInfocard(Universe.StarSystem system, BaseId @base, ref VisitState visit)
    {
        Universe.StarSystem.SystemObject systemObject = new();
        uint count = system.GetObjectCount();
        for (int pass = 0; pass < 2; pass++)
        {
            for (uint objectIndex = 0; objectIndex < count; objectIndex++)
            {
                if (!system.GetObject((int)objectIndex, systemObject))
                {
                    continue;
                }
                if ((pass == 0 ? systemObject.BaseId : systemObject.DockWith) != @base)
                {
                    continue;
                }
                visit = systemObject.Visit;
                StringId infocard = systemObject.IdsInfo;
                VisitState state = default;
                Player.GetVisitedState(NicknameId.Create(systemObject.Nickname), ref state);
                visit |= state;
                if (infocard != StringId.None)
                {
                    return infocard;
                }
                break;
            }
        }

        ReadMissionCreatedSolars();
        foreach (MissionCreatedSolar solar in s_missionCreatedSolars)
        {
            if (solar.Base == @base)
            {
                return solar.Infocard;
            }
        }
        return StringId.None;
    }

    internal const StringId IdsCurrentInformation = (StringId)0x389;
    internal const StringId IdsNoInformation = (StringId)0xD6EF;
    internal const StringId IdsPilot = (StringId)0x454;
    internal const StringId IdsAttitude = (StringId)0x455;
    internal const StringId IdsFaction = (StringId)0x456;
    internal const StringId IdsHealth = (StringId)0x457;
    internal const StringId IdsShield = (StringId)0x464;
    internal const StringId IdsPlayerWaypoint = (StringId)0x465;
    internal const StringId IdsHostile = (StringId)0x466;
    internal const StringId IdsNeutral = (StringId)0x467;
    internal const StringId IdsFriendly = (StringId)0x468;

    private sealed class ControlSet
    {
        public readonly ButtonControl CloseButton;
        public readonly RichTextWindow InformationText;
        public readonly TextControl Title;

        public ControlSet(NeuroNetHelp window)
        {
            CloseButton = window.CreateButtonControl("PlayerInfoCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(0.397f, 0.238f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
            Title = window.CreateText("PlayerInfoTitle", "PageHeader", new Vector(-0.418f, 0.256f, 0.0f), null, 0.836f, 0.03f, IdsCurrentInformation, TextAlignment.Center, StringId.None, true);
            InformationText = window.CreateRichText("PlayerInfoText", 0.795f, 0.455f, new Vector(-0.409f, 0.208f, 0.0f), true);
        }
    }
}
