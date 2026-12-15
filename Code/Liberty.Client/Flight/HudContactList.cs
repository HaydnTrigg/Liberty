using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class HudContactList : WindowControl, IHudItem, Event.IHandler
{
    public ButtonIcon?[] Icons = new ButtonIcon?[ContactKindCount];

    public ButtonIcon? ChatIcon;

    public ButtonControl[] IconButtons = new ButtonControl[RowCount];

    public TextControl[] RangeTexts = new TextControl[RowCount];

    public TextControl[] NameTexts = new TextControl[RowCount];

    public UIScroll Scroll;

    public List<ContactEntry> Entries = [];

    public int FirstRow;

    public float SecondsSinceRefresh;

    public ButtonControl ImportantButton;

    public ButtonControl ShipsButton;
    public ButtonControl SolarButton;
    public ButtonControl LootButton;

    public ButtonControl AllButton;

    public ContactFilter Filter;

    public bool RebuildPending;

    public ScannerEquip? Scanner;

    public TargetWindowMode ShownTargetMode;

    public TextControl FormationTitle;

    public IFont? SmallFont;

    public IFont? PlayerNameFont;

    public TextBlock?[] ObjectNameBlocks = new TextBlock?[RowCount];

    public float SecondsSinceNameRefresh;

    public HudItemState ItemState { get; } = new();

    protected override void Destruct()
    {
        foreach (ContactEntry entry in Entries)
        {
            entry.Delete();
        }
        Event.IHandler.Destruct(this);
        base.Destruct();
        ItemState.Delete();
    }

    public static void ShowWaypoint(int index)
    {
        if (index < Player.GetWaypointCount())
        {
            PlayerWaypoint waypoint = Player.RequireWaypoint(index);
            if (waypoint.ObjectId != ObjectId.None)
            {
                Hud.TargetObject(waypoint.ObjectId, SubObjectIds.None);
                return;
            }
            HudWaypoint.Required.SetWaypoint(waypoint.Position, true, index, waypoint.Number);
        }
    }

    public static void ShowObjective(int index)
    {
        if (index < Player.GetObjectiveCount())
        {
            MissionObjective objective = Player.RequireObjective(index);
            ClientGameObject? @object = objective.GetObject();
            if (@object != null)
            {
                Hud.TargetObject(@object.GetId(), SubObjectIds.None);
                return;
            }
            Vector position = default;
            SystemId system = SystemId.None;
            if (objective.GetLocation(ref position, ref system))
                HudWaypoint.Required.SetWaypoint(position, false, index, index);
        }
    }

    public static bool IsWaypointOrObjective(ObjectId id)
    {
        if (Player.GetWaypointCount() > 0)
        {
            PlayerWaypoint waypoint = Player.RequireWaypoint(0);
            if (HudWaypoint.Required.IsAt(waypoint.Position))
                return true;
            if (waypoint.ObjectId != ObjectId.None && waypoint.ObjectId == id)
                return true;
        }
        if (Player.GetObjectiveCount() > 0)
        {
            MissionObjective objective = Player.RequireObjective(0);
            Vector position = default;
            SystemId system = SystemId.None;
            if (objective.GetLocation(ref position, ref system) && HudWaypoint.Required.IsAt(position))
                return true;
            ClientGameObject? @object = objective.GetObject();
            if (@object != null && @object.GetId() == id)
                return true;
        }
        return false;
    }

    public static bool ObjectivesChanged = false;

    public static float DefaultScannerRange = 2500.0f;

    internal const StringId IdsFormation = (StringId)1549;
    internal const StringId IdsImportant = (StringId)1571;
    internal const StringId IdsShips = (StringId)1276;
    internal const StringId IdsSolars = (StringId)1277;
    internal const StringId IdsLoot = (StringId)1312;
    internal const StringId IdsAll = (StringId)1572;
    internal const StringId IdsFar = (StringId)974;
    internal const StringId IdsPlayerWaypoint = (StringId)1092;
    internal const StringId IdsMissionWaypoint = (StringId)1091;
    internal const int ContactKindCount = 16;


    internal const float NearRange = 14000.0f;

    internal const float NearRangeSquared = 196000000.0f;

    internal const float RefreshInterval = 3.0f;

    internal const float NameRefreshInterval = 30.0f;

    internal const int RowCount = 8;
    internal const float RowHeight = 0.018f;

    internal const float NameSize = 0.16f;

    internal const float NameWidth = 125.0f;

    internal static readonly string s_chatModel = "interface\\HUD\\HUD_chat.3db";

    internal static readonly string[] s_contactModels = new string[] { "interface\\HUD\\HUD_contactship.3db", "interface\\HUD\\HUD_contactplanet.3db", "interface\\HUD\\HUD_contactstation.3db", "interface\\HUD\\HUD_contactwaypoint.3db", "interface\\HUD\\HUD_contactwaypoint.3db", "interface\\HUD\\HUD_contactbattleship.3db", "interface\\HUD\\HUD_contactjumpgate.3db", "interface\\HUD\\HUD_contacttradelane.3db", "interface\\HUD\\HUD_contactfrieghter.3db", "interface\\HUD\\HUD_contacttransport.3db", "interface\\HUD\\HUD_contactnomad.3db", "interface\\HUD\\HUD_contactloot.3db", "interface\\HUD\\HUD_contactweaponplat.3db", "interface\\HUD\\HUD_contactlootabledepot.3db", "interface\\HUD\\HUD_contactotherplayers.3db", "interface\\HUD\\HUD_contactgroup.3db" };

    internal static readonly StringId[] s_contactToolTips = [(StringId)1098, (StringId)1099, (StringId)1100, (StringId)1101, (StringId)1102, (StringId)1134, (StringId)1135, (StringId)1274, (StringId)1282, (StringId)1283, (StringId)1284, IdsLoot, (StringId)1388, (StringId)1389, (StringId)1550, (StringId)1551];

    internal static int s_lastFirstRow = -1;

    internal static bool IsNomad(SimpleObject? @object)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(@object);
        return equippedObject != null && equippedObject.archetype != null && equippedObject.EquippedArchetype().Nomad;
    }

    internal static void AppendResource(ref string name, StringId stringId)
    {
        string text = "";
        if (ResourceStrings.Load(stringId, ref text, 128) == 0)
            text = "";
        name += text;
    }

    internal static bool AppendFaction(ref string name, StringId shortName)
    {
        if (!HudObjectText.IsShownFaction(shortName))
            return false;
        AppendResource(ref name, shortName);
        if (name.Length == 1 && name[0] == ' ')
        {
            name = "";
            return false;
        }
        return true;
    }

    internal static StringId FactionShortName(int vibe)
    {
        ReputationGroupId affiliation = default;
        if (!Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false))
            return StringId.None;
        return Reputation.GetShortName(affiliation);
    }

    internal static void SetName(TextBlock block, ref string name)
    {
        block.SetSize(NameSize, -1.0f);
        IFont font = Require(block.Font);
        TextSize size = font.GetSize(name, -1);
        float limit = DisplayManager.ScreenWidth / 800.0f * NameWidth;
        while (size.Width > limit)
        {
            int length = name.Length - 1;
            if (length <= 0)
                break;
            name = name.Substring(0, length);
            size = font.GetSize(name, length);
        }
        block.SetText(name);
    }

    public HudContactList()
    {
        Setup(null, null);
        Name = "HUD_ContactList";
        Type = "HUD_ContactList";
        FirstRow = 0;
        SecondsSinceRefresh = RefreshInterval;
        Filter = ContactFilter.Important;
        RebuildPending = false;
        ShownTargetMode = TargetWindowMode.None;
        Scanner = null;
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
            Scanner = (ScannerEquip?)((Ship)player.RequiredCommonObject).EquipManager.FindFirst(EquipType.Scanner);
        SmallFont = Font.FindFont("HudSmall");
        PlayerNameFont = Font.FindFont("PlayerName");
        SecondsSinceNameRefresh = 0.0f;
        ObjectivesChanged = false;
    }

    [MemberNotNull(nameof(Scroll), nameof(ImportantButton), nameof(ShipsButton), nameof(SolarButton),
        nameof(LootButton), nameof(AllButton), nameof(FormationTitle))]
    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        foreach (string model in s_contactModels)
            ModelCache.Instance.Load(model);

        FormationTitle = CreateText("FormationTitle", "PageHeader", new Vector(-0.189f, 0.043f, 0.0f), null, 0.269f,
            0.015f, IdsFormation, TextAlignment.Center, StringId.None, true);
        FormationTitle.Hide();

        for (int row = 0; row < RowCount; row++)
        {
            float y = 0.016f - (row + 1) * RowHeight;
            string name = $"ContactListRangeText{row}";
            RangeTexts[row] = CreateText(name, "HudSmall", new Vector(-0.126f, 0.0075f + y, 0.0f), null, 0.043f, 0.015f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            RangeTexts[row].SetClickable(true);
            name = $"ContactListNameText{row}";
            Vector position = new Vector(-0.107f, 0.015f + y, 0.0f);
            NameTexts[row] = CreateText(name, "HudSmall", position, null, NameSize, RowHeight, StringId.None, TextAlignment.Near, StringId.None,
                true);
            NameTexts[row].HomePosition = position;
            NameTexts[row].SetClickable(true);
            NameTexts[row].SetMaxLines(1);
        }
        for (int row = 0; row < RowCount; row++)
        {
            string name = $"ContactListIcon{row}";
            IconButtons[row] = CreateButtonControl(name, "Interface\\hud\\HUD_contactwaypoint.3db", null,
                "ui_select_item", null, new Vector(-0.17f, 0.019f - (row + 1) * RowHeight, 0.0f), null,
                new Vector(0.006f, 0.006f, 0.0f), false, false, FormattedStringIds.IdsSpace, StringId.None, UserCommand.None);
        }

        Vector buttonSize = new Vector(0.014f, 0.014f, 0.0f);
        ImportantButton = CreateButtonControl("ImportantFilterButton", "interface\\HUD\\HUD_contactimportant.3db",
            null, "ui_filter_select", null, new Vector(-0.128f, 0.024f, 0.0f), null, buttonSize, false, false, IdsImportant, StringId.None, UserCommand.None);
        ShipsButton = CreateButtonControl("ShipsFilterButton", "interface\\HUD\\HUD_contactship.3db", null,
            "ui_filter_select", null, new Vector(-0.094f, 0.024f, 0.0f), null, buttonSize, false, false, IdsShips, StringId.None, UserCommand.None);
        SolarButton = CreateButtonControl("SolarFilterButton", "interface\\HUD\\HUD_contactstation.3db", null,
            "ui_filter_select", null, new Vector(-0.06f, 0.024f, 0.0f), null, buttonSize, false, false, IdsSolars, StringId.None, UserCommand.None);
        LootButton = CreateButtonControl("LootFilterButton", "interface\\HUD\\HUD_contactloot.3db", null,
            "ui_filter_select", null, new Vector(-0.026f, 0.024f, 0.0f), null, buttonSize, false, false, IdsLoot, StringId.None, UserCommand.None);
        AllButton = CreateButtonControl("AllFilterButton", "interface\\HUD\\HUD_contactall.3db", null,
            "ui_filter_select", null, new Vector(0.008f, 0.024f, 0.0f), null, buttonSize, false, false, IdsAll, StringId.None, UserCommand.None);
        AllButton.SetShown(!GameMode.IsSinglePlayer());

        Scroll = CreateScroll("ContactListScroll", new Vector(-0.267f, -0.234f, -1.0f), 0.016f, 0.118f, 0, 5, RowCount, false);

        SetOffset(new Vector(-0.323f, -0.241f, -1.0f));
        MoveTo(Transform.Translation);
        SetHidden(true);

        ((Event.IHandler)this).Add(UserCommand.NextTarget);
        ((Event.IHandler)this).Add(UserCommand.PreviousTarget);

        for (int kind = 0; kind < ContactKindCount; kind++)
            Icons[kind] = ButtonIcons.Find(s_contactModels[kind]);
        ChatIcon = ButtonIcons.Find(s_chatModel);

        return base.Setup(parent, setup);
    }

    public class FilterButton
    {
        public ButtonControl? Button;
        public ContactFilter Filter;
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
            {
                if (NeuroNet.IsUnavailable())
                    break;
                FilterButton[] filters = new FilterButton[]
                {
                    new() { Button = ImportantButton, Filter = ContactFilter.Important },
                    new() { Button = ShipsButton, Filter = ContactFilter.Ships },
                    new() { Button = SolarButton, Filter = ContactFilter.Solars },
                    new() { Button = AllButton, Filter = ContactFilter.All },
                    new() { Button = LootButton, Filter = ContactFilter.Loot }
                };
                foreach (FilterButton entry in filters)
                {
                    if (sender == entry.Button)
                    {
                        Filter = entry.Filter;
                        RebuildPending = true;
                        return true;
                    }
                }
                for (int row = 0; row < RowCount; row++)
                {
                    if (sender == IconButtons[row] ||
                        sender == RangeTexts[row] ||
                        sender == NameTexts[row])
                    {
                        ChooseEntry(FirstRow + row);
                        InterfaceSound.PlayOrRestart(InterfaceSoundId.SelectItem);
                        return true;
                    }
                }
                break;
            }

            case ControlNotification.DoubleClicked:
                for (int row = 0; row < RowCount; row++)
                {
                    if (sender == IconButtons[row] ||
                        sender == RangeTexts[row] ||
                        sender == NameTexts[row])
                    {
                        ChooseEntry(FirstRow + row);
                        HudTarget.Required.SetMode(TargetWindowMode.Target);
                        InterfaceSound.PlayOrRestart(InterfaceSoundId.SelectItem);
                        return true;
                    }
                }
                break;

            case ControlNotification.ScrollChanged:
                if (!NeuroNet.IsUnavailable() && sender == Scroll)
                    FirstRow = value;
                break;
        }
        return false;
    }

    public ContactEntry? GetEntry(int index)
    {
        foreach (ContactEntry entry in Entries)
        {
            if (index-- == 0)
                return entry;
        }
        return null;
    }

    public void ChooseEntry(int index)
    {
        int count = Entries.Count;
        if (count <= 0 || index >= count)
            return;
        ContactEntry? chosen = GetEntry(index);
        if (chosen == null)
            return;
        if (chosen.Kind == ContactKind.Waypoint)
            ShowWaypoint(chosen.WaypointOrObjectiveIndex);
        else if (chosen.Kind == ContactKind.Objective)
            ShowObjective(chosen.WaypointOrObjectiveIndex);
        else
        {
            ClientGameObject? player = Space.GetPlayer();
            if (player != null && chosen.ObjectId == player.GetId())
                return;
            Hud.TargetObject(chosen.ObjectId, SubObjectIds.None);
        }
    }

    public virtual void Render(float delta)
    {
        TargetWindowMode mode = HudTarget.Required.GetMode(false);
        if (mode != TargetWindowMode.ContactList && mode != TargetWindowMode.Formation)
        {
            ShownTargetMode = TargetWindowMode.None;
            Hide();
            return;
        }
        Show();
        if (mode == ShownTargetMode)
            return;

        ShownTargetMode = mode;
        RebuildPending = true;
        if (mode == TargetWindowMode.Formation)
        {
            ImportantButton.Hide();
            ShipsButton.Hide();
            SolarButton.Hide();
            AllButton.Hide();
            LootButton.Hide();
            FormationTitle.Show();
        }
        else
        {
            ImportantButton.Show();
            ShipsButton.Show();
            SolarButton.Show();
            LootButton.Show();
            AllButton.Show();
            FormationTitle.Hide();
        }
    }

    public void AddShip(SimpleObject simple, SpaceObject? @object)
    {
        ObjectType type = simple.Type;
        if (@object == null)
            return;
        Ship ship = (Ship)simple;
        if (ship.IsPlayer())
        {
            if (ship.PlayerGroupId != 0)
            {
                ClientGameObject? own = Space.GetPlayer();
                if (own != null && ((Ship)own.RequiredCommonObject).PlayerGroupId == ship.PlayerGroupId)
                {
                    Entries.Add(new ContactEntry(ContactKind.GroupPlayer, @object, 0.0f, ObjectId.None, 0));
                    return;
                }
            }
            Entries.Add(new ContactEntry(ContactKind.Player, @object, 0.0f, ObjectId.None, 0));
        }
        else if (type is ObjectType.Freighter or ObjectType.Mining)
            Entries.Add(new ContactEntry(ContactKind.Freighter, @object, 0.0f, ObjectId.None, 0));
        else if (IsNomad(simple))
            Entries.Add(new ContactEntry(ContactKind.Nomad, @object, 0.0f, ObjectId.None, 0));
        else if (type == ObjectType.Transport)
            Entries.Add(new ContactEntry(ContactKind.Transport, @object, 0.0f, ObjectId.None, 0));
        else if (type == ObjectType.Capital)
            Entries.Add(new ContactEntry(ContactKind.Battleship, @object, 0.0f, ObjectId.None, 0));
        else
            Entries.Add(new ContactEntry(ContactKind.Ship, @object, 0.0f, ObjectId.None, 0));
    }

    public void AddSolar(ClientGameObject @object, SimpleObject simple, bool shortScannerRange, float maxRange)
    {
        ref readonly Vector position = ref ContactEntry.s_listPosition;

        if (shortScannerRange)
        {
            Vector center = default;
            float radius = @object.RequiredCommonObject.GetPhysicalRadius(ref center);
            if (global::System.MathF.Abs((center - position).Magnitude() - radius) > maxRange)
                return;
        }

        bool hostile = @object.GetStanding() == Standing.Hostile;
        bool hostileNearby = hostile && Filter == ContactFilter.Important &&
            (simple.GetPosition() - position).MagnitudeSquared() < NearRangeSquared;

        bool listSolars = Filter == ContactFilter.Solars || Filter == ContactFilter.All || hostileNearby;
        ObjectType type = simple.GetObjectType();
        if (type is ObjectType.Moon or ObjectType.Planet || type.IsDockable)
        {
            if (HudObjectInfo.IsUnvisitedSolar(simple))
                return;
            if (type == ObjectType.TradelaneRing)
            {
                if (!((simple.GetPosition() - position).MagnitudeSquared() < NearRangeSquared))
                    return;
                if (listSolars)
                    Entries.Add(new ContactEntry(ContactKind.TradeLane, @object, 0.0f, ObjectId.None, 0));
            }
            else if (type is ObjectType.Moon or ObjectType.Planet)
            {
                if (listSolars)
                    Entries.Add(new ContactEntry(ContactKind.Planet, @object, 0.0f, ObjectId.None, 0));
            }
            else if (type != ObjectType.Capital)
            {
                if (type.IsGate)
                {
                    if (listSolars)
                        Entries.Add(new ContactEntry(ContactKind.JumpGate, @object, 0.0f, ObjectId.None, 0));
                }
                else if (listSolars)
                    Entries.Add(new ContactEntry(ContactKind.Station, @object, 0.0f, ObjectId.None, 0));
            }
        }
        else
        {
            if (!((simple.GetPosition() - position).MagnitudeSquared() < NearRangeSquared))
                return;
            if (IsNomad(simple) && Filter != ContactFilter.Loot)
            {
                if (hostile || Filter == ContactFilter.Solars || Filter == ContactFilter.All)
                    Entries.Add(new ContactEntry(ContactKind.Nomad, @object, 0.0f, ObjectId.None, 0));
            }
            else if (type is ObjectType.Satellite or ObjectType.WeaponsPlatform or ObjectType.MissionSatellite)
            {
                if (HudObjectInfo.IsUnvisitedSolar(simple))
                    return;
                if (listSolars)
                    Entries.Add(new ContactEntry(ContactKind.WeaponsPlatform, @object, 0.0f, ObjectId.None, 0));
            }
            else if (type == ObjectType.DestroyableDepot)
            {
                if (HudObjectInfo.IsUnvisitedSolar(simple))
                    return;
                if (Filter == ContactFilter.Loot || Filter == ContactFilter.All || hostileNearby)
                    Entries.Add(new ContactEntry(ContactKind.Depot, @object, 0.0f, ObjectId.None, 0));
            }
        }
    }

    public void Build()
    {
        if (FrameTiming.IsGameSuspended())
            return;
        foreach (ContactEntry old in Entries)
        {
            old.Delete();
        }
        Entries.Clear();
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
            return;
        Ship? ship = Ship.Cast(player);
        if (ship == null)
            return;
        Vector position = player.GetPosition();
        ContactEntry.s_listPosition = position;
        ContactEntry.s_listTargetId = ObjectId.None;
        ContactEntry.s_listTargetFound = false;

        ObjectId objectiveId = ObjectId.None;
        if (Filter == ContactFilter.Important || Filter == ContactFilter.All)
        {
            SpaceObject? target = ship.GetTarget();
            if (target != null)
                ContactEntry.s_listTargetId = ((SimpleObject)target.RequiredCommonObject).GetId();
            if (Player.GetObjectiveCount() > 0)
            {
                MissionObjective? objective = Player.GetObjective(0);
                if (objective != null)
                {
                    ClientGameObject? @object = objective.GetObject();
                    if (@object != null)
                        objectiveId = @object.GetId();
                }
            }
        }

        float range = DefaultScannerRange;
        if (Scanner != null)
            range = Scanner.GetRadarRange();
        bool shortScannerRange = false;
        float maxRange = 1e30f;
        if (range < DefaultScannerRange)
        {
            maxRange = range;
            shortScannerRange = true;
        }
        float rangeSquared = range * range;

        if (HudTarget.Required.GetMode(false) == TargetWindowMode.Formation)
        {
            if (GameMode.IsSinglePlayer())
            {
                SpaceObject? leader = ship.FormationLeader.Get();
                if (leader != null && Ship.Cast(leader.GetCommonObject()) is { } leaderShip)
                {
                    AddShip(leaderShip, ObjectDatabase.FindById(leader.GetId(), ObjectKind.Ship));
                    int count = leaderShip.FormationFollowers.Count;
                    for (int followerIndex = 0; followerIndex < count; followerIndex++)
                    {
                        SpaceObject? follower = leaderShip.FormationFollowers[followerIndex].Get();
                        if (follower == null)
                            continue;
                        ClientGameObject? @object = ObjectDatabase.FindById(follower.GetId(), ObjectKind.Ship);
                        if (@object == null)
                            continue;
                        Ship? followerShip = Ship.Cast(@object);
                        if (followerShip != null)
                            AddShip(followerShip, @object);
                    }
                }
            }
            else
            {
                int count = Player.GetFormationCount();
                if (ship.FormationLeader.Get() != null ||
                    (count != 0 && Player.GetFormationShip(0) == ship.GetId()))
                {
                    for (int formationIndex = 0; formationIndex < count; formationIndex++)
                    {
                        ObjectId id = Player.GetFormationShip(formationIndex);
                        if (id == ObjectId.None)
                            continue;
                        ClientGameObject? @object = ObjectDatabase.FindById(id, ObjectKind.Ship);
                        if (@object == null)
                            continue;
                        Ship? member = Ship.Cast(@object);
                        if (member != null)
                            AddShip(member, @object);
                    }
                }
            }
        }
        else
        {
            if (Filter == ContactFilter.Important || Filter == ContactFilter.Ships || Filter == ContactFilter.All)
            {
                for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Ship); @object != null; @object = @object.Next)
                {
                    Ship? other = Ship.Cast(@object);
                    if (other == null || other.IsCloaked() || other.GetId() == objectiveId)
                        continue;
                    Vector delta = other.GetPosition() - position;
                    if (@object == player || !(delta.MagnitudeSquared() < rangeSquared || other.IsPlayer()))
                        continue;
                    bool hostile = @object.GetStanding() == Standing.Hostile;
                    if (!other.IsPlayer())
                    {
                        ReputationGroupId affiliation = default;
                        if (!Reputation.Vibe.GetAffiliation(other.GetVibe(), ref affiliation, false) ||
                            affiliation == ReputationGroupId.None)
                            continue;
                    }
                    ObjectType type = other.GetObjectType();
                    if (other.IsPlayer())
                    {
                        if (Filter != ContactFilter.Important && Filter != ContactFilter.All)
                            continue;
                        if (other.PlayerGroupId != 0 && ship.PlayerGroupId == other.PlayerGroupId)
                            Entries.Add(new ContactEntry(ContactKind.GroupPlayer, @object, 0.0f, ObjectId.None, 0));
                        else
                            Entries.Add(new ContactEntry(ContactKind.Player, @object, 0.0f, ObjectId.None, 0));
                        continue;
                    }
                    ContactKind kind = ContactKind.Ship;
                    if (type is ObjectType.Freighter or ObjectType.Mining)
                        kind = ContactKind.Freighter;
                    else if (type == ObjectType.Transport)
                        kind = ContactKind.Transport;
                    else if (type == ObjectType.Capital)
                        kind = ContactKind.Battleship;
                    else if (IsNomad(other))
                        kind = ContactKind.Nomad;
                    if (hostile || Filter == ContactFilter.Ships || Filter == ContactFilter.All)
                        Entries.Add(new ContactEntry(kind, @object, 0.0f, ObjectId.None, 0));
                }
            }

            if (Filter == ContactFilter.Loot || Filter == ContactFilter.All)
            {
                for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Loot); @object != null; @object = @object.Next)
                {
                    if (@object.GetId() == objectiveId)
                        continue;
                    if (shortScannerRange)
                    {
                        Vector center = default;
                        float radius = @object.RequiredCommonObject.GetPhysicalRadius(ref center);
                        if (global::System.MathF.Abs((center - position).Magnitude() - radius) > maxRange)
                            continue;
                    }
                    else if ((@object.GetPosition() - position).MagnitudeSquared() > NearRangeSquared)
                        continue;
                    Entries.Add(new ContactEntry(ContactKind.Loot, @object, 0.0f, ObjectId.None, 0));
                }
            }

            if (Filter == ContactFilter.Important || Filter == ContactFilter.Solars || Filter == ContactFilter.All || Filter == ContactFilter.Loot)
            {
                LargeObjects large = new LargeObjects();
                for (ClientGameObject? @object = large.First(); @object != null; @object = large.Next())
                {
                    EquippedObject equippedObject = (EquippedObject)@object.RequiredCommonObject;
                    if (equippedObject.GetCloakPercentage() >= 1.0f)
                        continue;
                    Solar? solar = Solar.Cast(@object);
                    if (solar != null && !solar.GetParentNickname().IsEmpty())
                        continue;
                    if (@object.GetId() == objectiveId)
                        continue;
                    AddSolar(@object, equippedObject, shortScannerRange, maxRange);
                }

                SpatialPartition<SpaceObject> spatial = ObjectDatabase.Instance.RequireSpatial(ObjectTypeSet.Solars);
                SpatialPartition<SpaceObject>.QueryResult found = new SpatialPartition<SpaceObject>.QueryResult();
                if (spatial.Query(new Geometry.Sphere(position, NearRange), found) > 0)
                {
                    for (uint foundIndex = 0; foundIndex < found.Size(); foundIndex++)
                    {
                        ClientGameObject @object = (ClientGameObject)found.Require(foundIndex);
                        if (ObjectDatabase.IsLarge(@object) || @object.GetId() == objectiveId)
                            continue;
                        EquippedObject? equippedObject = EquippedObject.Cast(@object);
                        if (equippedObject != null && equippedObject.GetCloakPercentage() >= 1.0f)
                            continue;
                        SimpleObject? simple = SimpleObject.Cast(@object);
                        if (simple == null)
                            continue;
                        Solar? solar = Solar.Cast(@object);
                        if (solar != null && !solar.GetParentNickname().IsEmpty())
                            continue;
                        AddSolar(@object, simple, shortScannerRange, maxRange);
                    }
                }
            }

            if (Filter == ContactFilter.Important || Filter == ContactFilter.All)
            {
                int count = Player.GetWaypointCount();
                for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
                {
                    PlayerWaypoint? waypoint = Player.GetWaypoint(waypointIndex);
                    if (waypoint != null && waypoint.SystemId == Player.GetSystem())
                    {
                        Entries.Add(new ContactEntry(ContactKind.Waypoint, null, 0.0f, ObjectId.None, waypointIndex));
                        break;
                    }
                }
                int objectives = Player.GetObjectiveCount();
                if (objectives > 1)
                    objectives = 1;
                Universe.StarSystem system = Universe.RequireSystem(Player.GetSystem());
                for (int objectiveIndex = 0; objectiveIndex < objectives; objectiveIndex++)
                {
                    MissionObjective objective = Player.RequireObjective(objectiveIndex);
                    Vector location = default;
                    SystemId locationSystem = SystemId.None;
                    if (objective.GetObject() != null ||
                        (objective.GetLocation(ref location, ref locationSystem) && locationSystem == system.GetId()))
                        Entries.Add(new ContactEntry(ContactKind.Objective, null, 0.0f, ObjectId.None, objectiveIndex));
                }
            }
        }

        bool watchedObjectGone = false;
        foreach (WatchedObject watchedObject in NeuroNet.WatchedObjects)
        {
            ClientSimple? watched = watchedObject.Get();
            if (watched == null)
            {
                watchedObjectGone = true;
                continue;
            }
            SimpleObject? simple = SimpleObject.Cast(watched);
            if (simple == null || simple.GetId() == objectiveId)
                continue;
            ContactKind kind = GetKind(simple);
            if (kind == ContactKind.None)
                continue;
            if (Filter == ContactFilter.Loot)
            {
                if (kind != ContactKind.Loot)
                    continue;
            }
            else if (Filter == ContactFilter.Ships)
            {
                if (kind != ContactKind.Ship && kind != ContactKind.Battleship && kind != ContactKind.Freighter &&
                    kind != ContactKind.Transport && kind != ContactKind.Nomad)
                    continue;
            }
            else if (Filter == ContactFilter.Solars)
            {
                if (kind != ContactKind.Planet && kind != ContactKind.Station && kind != ContactKind.JumpGate &&
                    kind != ContactKind.TradeLane && kind != ContactKind.WeaponsPlatform && kind != ContactKind.Depot)
                    continue;
            }
            SpaceObject @object = watched;
            bool listed = false;
            foreach (ContactEntry entry in Entries)
            {
                if (entry.Object.Get() == @object)
                {
                    entry.Watched = true;
                    listed = true;
                    break;
                }
            }
            if (!listed)
            {
                Entries.Add(new ContactEntry(kind, @object, 0.0f, ObjectId.None, 0) { Watched = true });
            }
        }
        if (watchedObjectGone)
            NeuroNet.Unwatch(null);

        if (HudTarget.Required.GetMode(false) != TargetWindowMode.Formation && (Filter == ContactFilter.Important || Filter == ContactFilter.All))
        {
            SpaceObject? target = ship.GetTarget();
            if (target != null && !ContactEntry.s_listTargetFound)
            {
                SimpleObject? simple = SimpleObject.Cast(target.GetCommonObject());
                ContactKind kind = GetKind(simple);
                if (kind != ContactKind.None && simple != null)
                {
                    ClientGameObject? @object = ObjectDatabase.FindById(simple.GetId(), ObjectKind.Any);
                    if (@object != null)
                        Entries.Add(new ContactEntry(kind, @object, 0.0f, ObjectId.None, 0));
                }
            }
        }
        if (HudTarget.Required.GetMode(false) != TargetWindowMode.Formation)
            Entries = [.. Entries.OrderBy(entry => entry.Distance)];
    }

    public void SetRowIcon(int row, ContactEntry entry, ClientGameObject? @object)
    {
        string? model = s_contactModels[(int)entry.Kind];
        ButtonIcon? icon = Icons[(int)entry.Kind];
        if (@object != null && HudReceiver.IsSpeaker(@object.GetId()))
        {
            model = s_chatModel;
            icon = ChatIcon;
        }
        if (string.CompareOrdinal(IconButtons[row].ModelFile, model) != 0)
        {
            IconButtons[row].SetModel(model, null);
            IconButtons[row].Icon = icon;
        }
    }

    public void SetRowColor(int row, Rgba color, bool active)
    {
        if (active)
            color = InterfaceColors.Yellow;
        else
        {
            Vector direction = default;
            MouseRay.PixelDirection(ref direction);
            if ((IconButtons[row].HitTest(direction) || RangeTexts[row].HitTest(direction) ||
                NameTexts[row].HitTest(direction)) && !NeuroNet.IsUnavailable())
                color = InterfaceColors.Blink(color);
        }
        IconButtons[row].SetCustomColor(color, true);
        RangeTexts[row].SetCustomColor(color, true);
        NameTexts[row].SetCustomColor(color, true);
    }

    public void SwapBlocks()
    {
        for (int row = 0; row < RowCount; row++)
        {
            TextBlock? block = ObjectNameBlocks[row];
            if (block != null)
            {
                TextControl text = NameTexts[row];
                ObjectNameBlocks[row] = text.GetBlock();
                text.SetBlock(block);
            }
        }
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.Hud) || !Mouse.IsEnabled() ||
            Space.GetPlayer() == null || Letterbox.IsOn())
            return;
        if (ObjectivesChanged)
        {
            RebuildPending = true;
            ObjectivesChanged = false;
        }
        SecondsSinceNameRefresh += (float)FrameTiming.GetDelta();
        global::System.Array.Clear(ObjectNameBlocks);
        ImportantButton.SetSelected(Filter == ContactFilter.Important);
        ShipsButton.SetSelected(Filter == ContactFilter.Ships);
        SolarButton.SetSelected(Filter == ContactFilter.Solars);
        AllButton.SetSelected(Filter == ContactFilter.All);
        LootButton.SetSelected(Filter == ContactFilter.Loot);

        bool rebuilt = false;
        SecondsSinceRefresh += (float)FrameTiming.GetDelta();
        if (SecondsSinceRefresh >= RefreshInterval || RebuildPending)
        {
            SecondsSinceRefresh -= RefreshInterval;
            if (SecondsSinceRefresh < 0.0f)
                SecondsSinceRefresh = 0.0f;
            Build();
            RebuildPending = false;
            rebuilt = true;
        }

        ObjectId targetId = ObjectId.None;
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
        {
            Ship? ship = Ship.Cast(player);
            if (ship != null)
            {
                SpaceObject? @object = ship.GetTarget();
                if (@object != null)
                    targetId = @object.GetId();
            }
        }

        uint maxFirstRow = 0;
        if (Entries.Count > RowCount)
            maxFirstRow = (uint)Entries.Count - RowCount;
        if ((uint)FirstRow > maxFirstRow)
            FirstRow = (int)maxFirstRow;
        int entryIndex = 0;
        for (int skipped = 0; skipped != FirstRow && entryIndex < Entries.Count; skipped++)
            ++entryIndex;
        int row = 0;

        if (s_lastFirstRow == FirstRow && !rebuilt)
        {
            while (entryIndex < Entries.Count)
            {
                ContactEntry entry = Entries[entryIndex];
                ClientGameObject? @object = (ClientGameObject?)entry.Object.Get();
                if (@object == null && entry.Kind != ContactKind.Waypoint && entry.Kind != ContactKind.Objective)
                {
                    RebuildPending = true;
                    ++entryIndex;
                    continue;
                }
                if (@object != null && @object.TextValid())
                    ObjectNameBlocks[row] = @object.GetText();
                bool active = ContactEntry.Matches(entry, targetId, Filter != ContactFilter.All);
                SetRowIcon(row, entry, @object);
                Rgba color = InterfaceColors.LightBlue;
                if (entry.Kind == ContactKind.Waypoint || entry.Kind == ContactKind.Objective)
                    color = InterfaceColors.Waypoint;
                else
                {
                    color = NeuroNet.GetObjectColor(player, @object);
                    if (color.R == InterfaceColors.White.R && color.G == InterfaceColors.White.G && color.B == InterfaceColors.White.B)
                    {
                        Ship? ship = Ship.Cast(@object);
                        if (ship != null && !ship.Player)
                        {
                            ReputationGroupId affiliation = default;
                            if (!Reputation.Vibe.GetAffiliation(ship.Vibe, ref affiliation, false) ||
                                affiliation == ReputationGroupId.None)
                            {
                                RebuildPending = true;
                                ++entryIndex;
                                continue;
                            }
                        }
                    }
                }
                SetRowColor(row, color, active);
                if (++row >= RowCount)
                    break;
                ++entryIndex;
            }
            SwapBlocks();
            base.Draw();
            SwapBlocks();
            return;
        }

        s_lastFirstRow = FirstRow;
        bool refreshTradeLaneNames = false;
        if (SecondsSinceNameRefresh > NameRefreshInterval)
        {
            SecondsSinceNameRefresh = 0.0f;
            refreshTradeLaneNames = true;
        }
        while (entryIndex < Entries.Count)
        {
            IconButtons[row].Show();
            RangeTexts[row].Show();
            NameTexts[row].Show();
            ContactEntry entry = Entries[entryIndex];
            ClientGameObject? @object = (ClientGameObject?)entry.Object.Get();
            if (@object == null && entry.Kind != ContactKind.Waypoint && entry.Kind != ContactKind.Objective)
            {
                RebuildPending = true;
                ++entryIndex;
                continue;
            }

            int range = FloatToInt(entry.Distance);
            if (range < 2000)
                RangeTexts[row].SetTextAscii($"{range}");
            else if (range < 10000)
                RangeTexts[row].SetTextAscii($"{range / 1000}.{range % 1000 / 100}K");
            else if (range < 99999)
                RangeTexts[row].SetTextAscii($"{range / 1000}K");
            else
                RangeTexts[row].ReplaceTextIds(IdsFar);

            string name = "";
            bool nameFound = false;
            if (@object == null)
            {
                if (entry.Kind == ContactKind.Waypoint)
                {
                    if (entry.WaypointOrObjectiveIndex < Player.GetWaypointCount())
                    {
                        PlayerWaypoint waypoint = Player.RequireWaypoint(entry.WaypointOrObjectiveIndex);
                        string format = "";
                        ResourceStrings.Load(IdsPlayerWaypoint, ref format, 64);
                        name = Liberty.Game.ResourceFormat.FormatWide(format, waypoint.Number);
                    }
                    else
                        ResourceStrings.Load(ResourceStrings.IdsWaypoint, ref name, 255);
                }
                else
                    ResourceStrings.Load(IdsMissionWaypoint, ref name, 255);
                nameFound = true;
            }
            else if (@object.TextValid() && !(refreshTradeLaneNames && entry.Kind == ContactKind.TradeLane))
                ObjectNameBlocks[row] = @object.GetText();
            else
            {
                Ship? ship = Ship.Cast(@object);
                if (ship != null)
                {
                    SimpleObject? simple = SimpleObject.Cast(@object);
                    if (ship.Player || entry.Watched)
                    {
                        if (entry.Watched && AppendFaction(ref name, FactionShortName(ship.Vibe)))
                        {
                            nameFound = true;
                            name += " - ";
                        }
                        if (player == null || entry.ObjectId != player.GetId())
                        {
                            FormattedText first = new FormattedText();
                            FormattedText second = new FormattedText();
                            string? vibeName = null;
                            if (Reputation.Vibe.GetName(ship.Vibe, first, second, ref vibeName))
                            {
                                name += vibeName;
                                nameFound = true;
                            }
                        }
                        else
                        {
                            name += Player.Name;
                            nameFound = true;
                        }
                    }
                    else
                    {
                        StringId shortName = FactionShortName(ship.Vibe);
                        FormattedText first = new FormattedText();
                        FormattedText second = new FormattedText();
                        string? vibeName = null;
                        if (Reputation.Vibe.GetName(ship.Vibe, first, second, ref vibeName) && first.StringId == StringId.None &&
                            second.StringId != StringId.None)
                        {
                            if (HudObjectText.IsShownFaction(shortName))
                            {
                                AppendResource(ref name, shortName);
                                name += " - ";
                            }
                            string pilot = "";
                            second.Format(ref pilot, 255);
                            name += pilot;
                            nameFound = true;
                        }
                        else
                        {
                            nameFound = AppendFaction(ref name, shortName);
                            if (simple != null)
                            {
                                if (nameFound)
                                    name += " - ";
                                AppendResource(ref name, ObjectNames.GetNameResourceId(simple));
                                nameFound = true;
                            }
                        }
                    }
                    if (nameFound)
                    {
                        @object.SetTextValid(true);
                        TextBlock block = @object.GetText();
                        block.SetFont(ship.Player ? PlayerNameFont : SmallFont);
                        SetName(block, ref name);
                        ObjectNameBlocks[row] = block;
                    }
                }
                if (!nameFound)
                {
                    if (entry.Kind == ContactKind.Ship || entry.Kind == ContactKind.Freighter || entry.Kind == ContactKind.Transport)
                    {
                        ++entryIndex;
                        continue;
                    }
                    SimpleObject? simple = SimpleObject.Cast(@object);
                    if (simple != null)
                    {
                        if (entry.Kind == ContactKind.Nomad && simple.Type.IsShip)
                        {
                            ++entryIndex;
                            continue;
                        }
                        if (HudObjectInfo.IsUnvisitedSolar(simple))
                            AppendResource(ref name, HudObjectInfo.GetTypeName(simple));
                        else
                        {
                            WString laneName = new WString();
                            if (simple.Type == ObjectType.TradelaneRing &&
                                HudObjectText.Get(simple, laneName, ObjectTextLines.Details, false))
                                name = laneName.RequiredText;
                            else
                                AppendResource(ref name, ObjectNames.GetNameResourceId(simple));
                            @object.SetTextValid(true);
                            TextBlock block = @object.GetText();
                            block.SetFont(SmallFont);
                            SetName(block, ref name);
                            ObjectNameBlocks[row] = block;
                        }
                        nameFound = true;
                    }
                }
            }
            if (!nameFound)
                name += "???";

            TextControl text = NameTexts[row];
            bool playerRow = entry.Kind == ContactKind.Player || entry.Kind == ContactKind.GroupPlayer;
            if (ObjectNameBlocks[row] == null)
                text.SetFont(playerRow ? PlayerNameFont : SmallFont);
            text.Offset = text.HomePosition;
            if (playerRow)
                text.Offset.Y = (float)(text.Offset.Y - 0.004);
            text.SetModelOffset(text.Offset);
            if (ObjectNameBlocks[row] == null)
                text.ReplaceText(name);

            bool active = ContactEntry.Matches(entry, targetId, Filter != ContactFilter.All);
            SetRowIcon(row, entry, @object);
            Rgba color = InterfaceColors.LightBlue;
            if (entry.Kind == ContactKind.Waypoint || entry.Kind == ContactKind.Objective)
                color = InterfaceColors.Waypoint;
            else
                color = NeuroNet.GetObjectColor(player, @object);
            SetRowColor(row, color, active);
            IconButtons[row].SetToolTip(s_contactToolTips[(int)entry.Kind]);
            if (++row >= RowCount)
                break;
            ++entryIndex;
        }
        for (; row < RowCount; row++)
        {
            RangeTexts[row].Hide();
            NameTexts[row].Hide();
            IconButtons[row].Hide();
        }
        Scroll.SetScrollRange(0, Entries.Count - 1);
        SwapBlocks();
        base.Draw();
        SwapBlocks();
    }

    public override void Update()
    {
        if (!NeuroNet.IsUnavailable())
            base.Update();
    }

    public override void UpdateDisabled()
    {
        TargetWindowMode mode = HudTarget.Required.GetMode(false);
        if ((mode == TargetWindowMode.ContactList || mode == TargetWindowMode.Formation) && Mouse.IsEnabled() &&
            Space.GetPlayer() != null && !Letterbox.IsOn())
            SetHidden(false);
        base.UpdateDisabled();
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (NeuroNet.IsUnavailable())
            return false;
        ClientGameObject? player = Space.GetPlayer();
        Ship? ship = null;
        if (player != null && player.Kind == ObjectKind.Ship)
            ship = Ship.Cast(player);
        if (player == null || ship == null)
            return false;
        int count = Entries.Count;
        if (count == 0)
            return false;

        SpaceObject? target = ship.GetTarget();
        if (target != null)
        {
            ObjectId id = target.GetId();
            int index = 0;
            for (int entryIndex = 0; entryIndex < Entries.Count; ++entryIndex, index++)
            {
                if (!ContactEntry.Matches(Entries[entryIndex], id, true))
                    continue;
                if (@event == UserCommand.NextTarget)
                {
                    if (++index >= count)
                        index = 0;
                    if (Entries[index].ObjectId == player.GetId() && ++index >= count)
                        index = 0;
                }
                else if (@event == UserCommand.PreviousTarget)
                {
                    if (--index < 0)
                        index = count - 1;
                    if (Entries[index].ObjectId == player.GetId() && --index < 0)
                        index = count - 1;
                }
                else
                    return false;
                ChooseEntry(index);
                return true;
            }
        }
        ChooseEntry(0);
        return true;
    }

    public ContactKind GetKind(SimpleObject? @object)
    {
        if (@object == null)
            return ContactKind.None;
        ObjectType type = @object.Type;
        Ship? ship = Ship.Cast(@object);
        if (ship != null)
        {
            if (ship.Player)
            {
                if (ship.PlayerGroupId != 0)
                {
                    ClientGameObject? player = Space.GetPlayer();
                    if (player != null && ((Ship)player.RequiredCommonObject).PlayerGroupId == ship.PlayerGroupId)
                        return ContactKind.GroupPlayer;
                }
                return ContactKind.Player;
            }
            if (type is ObjectType.Freighter or ObjectType.Mining)
                return ContactKind.Freighter;
            if (IsNomad(@object))
                return ContactKind.Nomad;
            if (type == ObjectType.Transport)
                return ContactKind.Transport;
            return type == ObjectType.Capital ? ContactKind.Battleship : ContactKind.Ship;
        }
        if (type == ObjectType.TradelaneRing)
            return ContactKind.TradeLane;
        if (type is ObjectType.Moon or ObjectType.Planet)
            return ContactKind.Planet;
        if (type.IsGate)
            return ContactKind.JumpGate;
        if (type.IsDockable)
            return ContactKind.Station;
        if (type is ObjectType.Satellite or ObjectType.WeaponsPlatform or ObjectType.MissionSatellite)
            return ContactKind.WeaponsPlatform;
        if (type == ObjectType.DestroyableDepot)
            return ContactKind.Depot;
        return type == ObjectType.Loot ? ContactKind.Loot : ContactKind.None;
    }
}
