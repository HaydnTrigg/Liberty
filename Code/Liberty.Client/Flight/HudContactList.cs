using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class HudContactList : WindowControl, IHudItem, Event.IHandler
{
    public ButtonIcon?[] Icons = new ButtonIcon?[16];

    public ButtonIcon? ChatIcon;

    public ButtonControl?[] IconButtons = new ButtonControl?[8];

    public TextControl?[] RangeTexts = new TextControl?[8];

    public TextControl?[] NameTexts = new TextControl?[8];

    public UIScroll? Scroll;

    public List<ContactEntry> Entries = [];

    public int FirstRow;

    public float SecondsSinceRefresh;

    public ButtonControl? ImportantButton;

    public ButtonControl? ShipsButton;
    public ButtonControl? SolarButton;
    public ButtonControl? LootButton;

    public ButtonControl? AllButton;

    public int Filter;

    public bool RebuildPending;

    public ScannerEquip? Scanner;

    public int ShownTargetMode;

    public TextControl? FormationTitle;

    public IFont? SmallFont;

    public IFont? PlayerNameFont;

    public TextBlock?[] ObjectNameBlocks = new TextBlock?[8];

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
            PlayerWaypoint waypoint = Player.GetWaypoint(index)!;
            if (waypoint.ObjectId != 0)
            {
                Hud.TargetObject(waypoint.ObjectId, SubObjectIds.None);
                return;
            }
            HudWaypoint.Current!.SetWaypoint(waypoint.Position, true, index, waypoint.Number);
        }
    }

    public static void ShowObjective(int index)
    {
        if (index < Player.GetObjectiveCount())
        {
            MissionObjective objective = Player.GetObjective(index)!;
            ClientGameObject? @object = objective.GetObject();
            if (@object != null)
            {
                Hud.TargetObject(@object.GetId(), SubObjectIds.None);
                return;
            }
            Vector position = default;
            uint system = 0;
            if (objective.GetLocation(ref position, ref system))
                HudWaypoint.Current!.SetWaypoint(position, false, index, index);
        }
    }

    public static bool IsWaypointOrObjective(uint id)
    {
        if (Player.GetWaypointCount() > 0)
        {
            PlayerWaypoint waypoint = Player.GetWaypoint(0)!;
            if (HudWaypoint.Current!.IsAt(waypoint.Position))
                return true;
            if (waypoint.ObjectId != 0 && waypoint.ObjectId == id)
                return true;
        }
        if (Player.GetObjectiveCount() > 0)
        {
            MissionObjective objective = Player.GetObjective(0)!;
            Vector position = default;
            uint system = 0;
            if (objective.GetLocation(ref position, ref system) && HudWaypoint.Current!.IsAt(position))
                return true;
            ClientGameObject? @object = objective.GetObject();
            if (@object != null && @object.GetId() == id)
                return true;
        }
        return false;
    }

    public static bool ObjectivesChanged = false;

    public static float DefaultScannerRange = 2500.0f;

    internal const int ContactNone = -1;

    internal const int ContactShip = 0;
    internal const int ContactPlanet = 1;
    internal const int ContactStation = 2;
    internal const int ContactObjective = 3;
    internal const int ContactWaypoint = 4;
    internal const int ContactBattleship = 5;
    internal const int ContactJumpGate = 6;
    internal const int ContactTradeLane = 7;
    internal const int ContactFreighter = 8;
    internal const int ContactTransport = 9;
    internal const int ContactNomad = 10;
    internal const int ContactLoot = 11;
    internal const int ContactWeaponsPlatform = 12;
    internal const int ContactDepot = 13;
    internal const int ContactPlayer = 14;
    internal const int ContactGroupPlayer = 15;

    internal const int ContactKindCount = 16;

    internal const int FilterImportant = 0;
    internal const int FilterShips = 1;
    internal const int FilterSolars = 2;
    internal const int FilterLoot = 3;
    internal const int FilterAll = 4;

    internal const int AttitudeHostile = -1;

    internal const ObjectType ListedSolars = ObjectType.Moon | ObjectType.Planet | ObjectType.DockingRing | ObjectType.JumpGate | ObjectType.TradelaneRing | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole | ObjectType.Capital | ObjectType.Mining;

    internal const ObjectType StationTypes = ObjectType.DockingRing | ObjectType.JumpGate | ObjectType.TradelaneRing | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole | ObjectType.Capital | ObjectType.Mining;

    internal const ObjectType PlatformTypes = ObjectType.Satellite | ObjectType.WeaponsPlatform | ObjectType.MissionSatellite;

    internal const float NearRange = 14000.0f;

    internal const float NearRangeSquared = 196000000.0f;

    internal const float RefreshInterval = 3.0f;

    internal const float NameRefreshInterval = 30.0f;

    internal const int RowCount = 8;
    internal const float RowHeight = 0.018f;

    internal const float NameSize = 0.16f;

    internal const float NameWidth = 125.0f;

    internal static readonly string? s_chatModel = "interface\\HUD\\HUD_chat.3db";

    internal static readonly string?[] s_contactModels = new string?[] { "interface\\HUD\\HUD_contactship.3db", "interface\\HUD\\HUD_contactplanet.3db", "interface\\HUD\\HUD_contactstation.3db", "interface\\HUD\\HUD_contactwaypoint.3db", "interface\\HUD\\HUD_contactwaypoint.3db", "interface\\HUD\\HUD_contactbattleship.3db", "interface\\HUD\\HUD_contactjumpgate.3db", "interface\\HUD\\HUD_contacttradelane.3db", "interface\\HUD\\HUD_contactfrieghter.3db", "interface\\HUD\\HUD_contacttransport.3db", "interface\\HUD\\HUD_contactnomad.3db", "interface\\HUD\\HUD_contactloot.3db", "interface\\HUD\\HUD_contactweaponplat.3db", "interface\\HUD\\HUD_contactlootabledepot.3db", "interface\\HUD\\HUD_contactotherplayers.3db", "interface\\HUD\\HUD_contactgroup.3db" };

    internal static readonly int[] s_contactToolTips = new int[] { 1098, 1099, 1100, 1101, 1102, 1134, 1135, 1274, 1282, 1283, 1284, 1312, 1388, 1389, 1550, 1551 };

    internal static int s_lastFirstRow = -1;

    internal static bool IsNomad(SimpleObject? @object)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(@object);
        return equippedObject != null && equippedObject.EquippedArchetype() != null && equippedObject.EquippedArchetype()!.Nomad;
    }

    internal static void AppendResource(ref string name, uint stringId)
    {
        string text = "";
        if (ResourceStrings.Load(stringId, ref text, 128) == 0)
            text = "";
        name += text;
    }

    internal static bool AppendFaction(ref string name, uint shortName)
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

    internal static uint FactionShortName(int vibe)
    {
        uint affiliation = 0;
        if (Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false) != 0)
            return 0;
        return Reputation.GetShortName(affiliation);
    }

    internal static void SetName(TextBlock? block, ref string name)
    {
        block!.SetSize(NameSize, -1.0f);
        IFont? font = block.Font;
        TextSize size = font!.GetSize(name, -1);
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
        Setup(null, 0);
        Name = "HUD_ContactList";
        Type = "HUD_ContactList";
        FirstRow = 0;
        SecondsSinceRefresh = RefreshInterval;
        Filter = FilterImportant;
        RebuildPending = false;
        ShownTargetMode = -1;
        Scanner = null;
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
            Scanner = (ScannerEquip?)Ship.Cast(player)!.EquipManager.FindFirst(EquipType.Scanner);
        SmallFont = Font.FindFont("HudSmall");
        PlayerNameFont = Font.FindFont("PlayerName");
        SecondsSinceNameRefresh = 0.0f;
        ObjectivesChanged = false;
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        foreach (string? model in s_contactModels)
            ModelCache.Instance.Load(model);

        FormationTitle = CreateText("FormationTitle", "PageHeader", new Vector(-0.189f, 0.043f, 0.0f), null, 0.269f,
            0.015f, 1549, 1, 0, true);
        FormationTitle!.Hide();

        for (int row = 0; row < RowCount; row++)
        {
            float y = 0.016f - (row + 1) * RowHeight;
            string name = $"ContactListRangeText{row}";
            RangeTexts[row] = CreateText(name, "HudSmall", new Vector(-0.126f, 0.0075f + y, 0.0f), null, 0.043f, 0.015f,
                0, 1, 0, false);
            RangeTexts[row]!.SetClickable(true);
            name = $"ContactListNameText{row}";
            Vector position = new Vector(-0.107f, 0.015f + y, 0.0f);
            NameTexts[row] = CreateText(name, "HudSmall", position, null, NameSize, RowHeight, 0, 0, 0,
                true);
            NameTexts[row]!.HomePosition = position;
            NameTexts[row]!.SetClickable(true);
            NameTexts[row]!.SetMaxLines(1);
        }
        for (int row = 0; row < RowCount; row++)
        {
            string name = $"ContactListIcon{row}";
            IconButtons[row] = CreateButtonControl(name, "Interface\\hud\\HUD_contactwaypoint.3db", null,
                "ui_select_item", null, new Vector(-0.17f, 0.019f - (row + 1) * RowHeight, 0.0f), null,
                new Vector(0.006f, 0.006f, 0.0f), false, false, 1, 0, 0);
        }

        Vector buttonSize = new Vector(0.014f, 0.014f, 0.0f);
        ImportantButton = CreateButtonControl("ImportantFilterButton", "interface\\HUD\\HUD_contactimportant.3db",
            null, "ui_filter_select", null, new Vector(-0.128f, 0.024f, 0.0f), null, buttonSize, false, false, 1571, 0, 0);
        ShipsButton = CreateButtonControl("ShipsFilterButton", "interface\\HUD\\HUD_contactship.3db", null,
            "ui_filter_select", null, new Vector(-0.094f, 0.024f, 0.0f), null, buttonSize, false, false, 1276, 0, 0);
        SolarButton = CreateButtonControl("SolarFilterButton", "interface\\HUD\\HUD_contactstation.3db", null,
            "ui_filter_select", null, new Vector(-0.06f, 0.024f, 0.0f), null, buttonSize, false, false, 1277, 0, 0);
        LootButton = CreateButtonControl("LootFilterButton", "interface\\HUD\\HUD_contactloot.3db", null,
            "ui_filter_select", null, new Vector(-0.026f, 0.024f, 0.0f), null, buttonSize, false, false, 1312, 0, 0);
        AllButton = CreateButtonControl("AllFilterButton", "interface\\HUD\\HUD_contactall.3db", null,
            "ui_filter_select", null, new Vector(0.008f, 0.024f, 0.0f), null, buttonSize, false, false, 1572, 0, 0);
        AllButton!.SetShown(!GameMode.IsSinglePlayer());

        Scroll = CreateScroll("ContactListScroll", new Vector(-0.267f, -0.234f, -1.0f), 0.016f, 0.118f, 0, 5, 8, false);

        SetOffset(new Vector(-0.323f, -0.241f, -1.0f));
        MoveTo(Transform.Translation);
        SetHidden(true);

        ((Event.IHandler)this).Add(UserCommand.NextTarget);
        ((Event.IHandler)this).Add(UserCommand.PreviousTarget);

        for (int kind = 0; kind < ContactKindCount; kind++)
            Icons[kind] = ButtonIcons.Find(s_contactModels[kind]!);
        ChatIcon = ButtonIcons.Find(s_chatModel!);

        return base.Setup(parent, argument);
    }

    public class FilterButton
    {
        public ButtonControl? Button;
        public int Filter;
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
            {
                if (NeuroNet.IsUnavailable())
                    break;
                FilterButton[] filters = new FilterButton[]
                {
                    new() { Button = ImportantButton, Filter = FilterImportant },
                    new() { Button = ShipsButton, Filter = FilterShips },
                    new() { Button = SolarButton, Filter = FilterSolars },
                    new() { Button = AllButton, Filter = FilterAll },
                    new() { Button = LootButton, Filter = FilterLoot }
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
                        InterfaceSound.PlayOrRestart(InterfaceSound.SelectItem);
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
                        HudTarget.Current!.SetMode(HudTarget.ModeTarget);
                        InterfaceSound.PlayOrRestart(InterfaceSound.SelectItem);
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
        if (chosen.Kind == ContactWaypoint)
            ShowWaypoint(chosen.WaypointOrObjectiveIndex);
        else if (chosen.Kind == ContactObjective)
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
        int mode = HudTarget.Current!.GetMode(false);
        if (mode != HudTarget.ModeContactList && mode != HudTarget.ModeFormation)
        {
            ShownTargetMode = -1;
            Hide();
            return;
        }
        Show();
        if (mode == ShownTargetMode)
            return;

        ShownTargetMode = mode;
        RebuildPending = true;
        if (mode == HudTarget.ModeFormation)
        {
            ImportantButton!.Hide();
            ShipsButton!.Hide();
            SolarButton!.Hide();
            AllButton!.Hide();
            LootButton!.Hide();
            FormationTitle!.Show();
        }
        else
        {
            ImportantButton!.Show();
            ShipsButton!.Show();
            SolarButton!.Show();
            LootButton!.Show();
            AllButton!.Show();
            FormationTitle!.Hide();
        }
    }

    public void AddShip(SimpleObject? simple, SpaceObject? @object)
    {
        ObjectType type = simple!.Type;
        if (@object == null)
            return;
        Ship ship = (Ship)simple;
        if (ship.IsPlayer())
        {
            if (ship.PlayerGroupId != 0)
            {
                ClientGameObject? own = Space.GetPlayer();
                if (own != null && Ship.Cast(own)!.PlayerGroupId == ship.PlayerGroupId)
                {
                    Entries.Add(new ContactEntry(ContactGroupPlayer, @object, 0.0f, 0, 0));
                    return;
                }
            }
            Entries.Add(new ContactEntry(ContactPlayer, @object, 0.0f, 0, 0));
        }
        else if ((type & (ObjectType.Freighter | ObjectType.Mining)) != 0)
            Entries.Add(new ContactEntry(ContactFreighter, @object, 0.0f, 0, 0));
        else if (IsNomad(simple))
            Entries.Add(new ContactEntry(ContactNomad, @object, 0.0f, 0, 0));
        else if ((type & ObjectType.Transport) != 0)
            Entries.Add(new ContactEntry(ContactTransport, @object, 0.0f, 0, 0));
        else if ((type & ObjectType.Capital) != 0)
            Entries.Add(new ContactEntry(ContactBattleship, @object, 0.0f, 0, 0));
        else
            Entries.Add(new ContactEntry(ContactShip, @object, 0.0f, 0, 0));
    }

    public void AddSolar(ClientGameObject? @object, SimpleObject? simple, bool shortScannerRange, float maxRange)
    {
        ref readonly Vector position = ref ContactEntry.s_listPosition;

        if (shortScannerRange)
        {
            Vector center = default;
            float radius = @object!.Link.CommonObject!.GetPhysicalRadius(ref center);
            if (global::System.MathF.Abs((center - position).Magnitude() - radius) > maxRange)
                return;
        }

        bool hostile = (int)@object!.GetAttitude() == AttitudeHostile;
        bool hostileNearby = hostile && Filter == FilterImportant &&
            (simple!.GetPosition() - position).MagnitudeSquared() < NearRangeSquared;

        bool listSolars = Filter == FilterSolars || Filter == FilterAll || hostileNearby;
        ObjectType type = simple!.GetObjectType();
        if ((type & ListedSolars) != 0)
        {
            if (HudObjectInfo.IsUnvisitedSolar(simple))
                return;
            if ((type & ObjectType.TradelaneRing) != 0)
            {
                if (!((simple.GetPosition() - position).MagnitudeSquared() < NearRangeSquared))
                    return;
                if (listSolars)
                    Entries.Add(new ContactEntry(ContactTradeLane, @object, 0.0f, 0, 0));
            }
            else if ((type & (ObjectType.Moon | ObjectType.Planet)) != 0)
            {
                if (listSolars)
                    Entries.Add(new ContactEntry(ContactPlanet, @object, 0.0f, 0, 0));
            }
            else if ((type & ObjectType.Capital) == 0)
            {
                if ((type & ObjectType.Gates) != 0)
                {
                    if (listSolars)
                        Entries.Add(new ContactEntry(ContactJumpGate, @object, 0.0f, 0, 0));
                }
                else if (listSolars)
                    Entries.Add(new ContactEntry(ContactStation, @object, 0.0f, 0, 0));
            }
        }
        else
        {
            if (!((simple.GetPosition() - position).MagnitudeSquared() < NearRangeSquared))
                return;
            if (IsNomad(simple) && Filter != FilterLoot)
            {
                if (hostile || Filter == FilterSolars || Filter == FilterAll)
                    Entries.Add(new ContactEntry(ContactNomad, @object, 0.0f, 0, 0));
            }
            else if ((type & PlatformTypes) != 0)
            {
                if (HudObjectInfo.IsUnvisitedSolar(simple))
                    return;
                if (listSolars)
                    Entries.Add(new ContactEntry(ContactWeaponsPlatform, @object, 0.0f, 0, 0));
            }
            else if ((type & ObjectType.DestroyableDepot) != 0)
            {
                if (HudObjectInfo.IsUnvisitedSolar(simple))
                    return;
                if (Filter == FilterLoot || Filter == FilterAll || hostileNearby)
                    Entries.Add(new ContactEntry(ContactDepot, @object, 0.0f, 0, 0));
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
        ContactEntry.s_listTargetId = 0;
        ContactEntry.s_listTargetFound = false;

        uint objectiveId = 0;
        if (Filter == FilterImportant || Filter == FilterAll)
        {
            SpaceObject? target = ship.GetTarget();
            if (target != null)
                ContactEntry.s_listTargetId = SimpleObject.Cast(target.GetCommonObject())!.GetId();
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

        if (HudTarget.Current!.GetMode(false) == HudTarget.ModeFormation)
        {
            if (GameMode.IsSinglePlayer())
            {
                SpaceObject? leader = ship.FormationLeader.Get();
                Ship? leaderShip = leader != null ? Ship.Cast(leader.GetCommonObject()) : null;
                if (leaderShip != null)
                {
                    AddShip(leaderShip, ObjectDatabase.FindById(leader!.GetId(), (int)ObjectKind.Ship));
                    int count = leaderShip.FormationFollowers.Count;
                    for (int followerIndex = 0; followerIndex < count; followerIndex++)
                    {
                        SpaceObject? follower = leaderShip.FormationFollowers[followerIndex].Get();
                        if (follower == null)
                            continue;
                        ClientGameObject? @object = ObjectDatabase.FindById(follower.GetId(), (int)ObjectKind.Ship);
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
                        uint id = Player.GetFormationShip(formationIndex);
                        if (id == 0)
                            continue;
                        ClientGameObject? @object = ObjectDatabase.FindById(id, (int)ObjectKind.Ship);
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
            if (Filter == FilterImportant || Filter == FilterShips || Filter == FilterAll)
            {
                for (ClientGameObject? @object = ObjectDatabase.First((int)ObjectKind.Ship); @object != null; @object = @object.Next)
                {
                    Ship? other = Ship.Cast(@object);
                    if (other == null || other.IsCloaked() || other.GetId() == objectiveId)
                        continue;
                    Vector delta = other.GetPosition() - position;
                    if (@object == player || !(delta.MagnitudeSquared() < rangeSquared || other.IsPlayer()))
                        continue;
                    bool hostile = (int)@object.GetAttitude() == AttitudeHostile;
                    if (!other.IsPlayer())
                    {
                        uint affiliation = 0;
                        if (Reputation.Vibe.GetAffiliation(other.GetVibe(), ref affiliation, false) != 0 ||
                            affiliation == unchecked((uint)-1))
                            continue;
                    }
                    ObjectType type = other.GetObjectType();
                    if (other.IsPlayer())
                    {
                        if (Filter != FilterImportant && Filter != FilterAll)
                            continue;
                        if (other.PlayerGroupId != 0 && ship.PlayerGroupId == other.PlayerGroupId)
                            Entries.Add(new ContactEntry(ContactGroupPlayer, @object, 0.0f, 0, 0));
                        else
                            Entries.Add(new ContactEntry(ContactPlayer, @object, 0.0f, 0, 0));
                        continue;
                    }
                    int kind = ContactShip;
                    if ((type & (ObjectType.Freighter | ObjectType.Mining)) != 0)
                        kind = ContactFreighter;
                    else if ((type & ObjectType.Transport) != 0)
                        kind = ContactTransport;
                    else if ((type & ObjectType.Capital) != 0)
                        kind = ContactBattleship;
                    else if (IsNomad(other))
                        kind = ContactNomad;
                    if (hostile || Filter == FilterShips || Filter == FilterAll)
                        Entries.Add(new ContactEntry(kind, @object, 0.0f, 0, 0));
                }
            }

            if (Filter == FilterLoot || Filter == FilterAll)
            {
                for (ClientGameObject? @object = ObjectDatabase.First((int)ObjectKind.Loot); @object != null; @object = @object.Next)
                {
                    if (@object.GetId() == objectiveId)
                        continue;
                    if (shortScannerRange)
                    {
                        Vector center = default;
                        float radius = @object.Link.CommonObject!.GetPhysicalRadius(ref center);
                        if (global::System.MathF.Abs((center - position).Magnitude() - radius) > maxRange)
                            continue;
                    }
                    else if ((@object.GetPosition() - position).MagnitudeSquared() > NearRangeSquared)
                        continue;
                    Entries.Add(new ContactEntry(ContactLoot, @object, 0.0f, 0, 0));
                }
            }

            if (Filter == FilterImportant || Filter == FilterSolars || Filter == FilterAll || Filter == FilterLoot)
            {
                LargeObjects large = new LargeObjects();
                for (ClientGameObject? @object = large.First(); @object != null; @object = large.Next())
                {
                    EquippedObject? equippedObject = EquippedObject.Cast(@object);
                    if (equippedObject != null && equippedObject.GetCloakPercentage() >= 1.0f)
                        continue;
                    Solar? solar = Solar.Cast(@object);
                    if (solar != null && !solar.GetParentNickname().IsEmpty())
                        continue;
                    if (@object.GetId() == objectiveId)
                        continue;
                    AddSolar(@object, equippedObject, shortScannerRange, maxRange);
                }

                SpatialPartition? spatial = ObjectDatabase.Instance!.GetSpatial(ObjectType.Solars);
                SpatialPartition.QueryResult found = new SpatialPartition.QueryResult();
                if (spatial!.Query(new Geometry.Sphere(position, NearRange), found) > 0)
                {
                    for (uint foundIndex = 0; foundIndex < found.Size(); foundIndex++)
                    {
                        ClientGameObject @object = (ClientGameObject)found[foundIndex]!;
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

            if (Filter == FilterImportant || Filter == FilterAll)
            {
                int count = Player.GetWaypointCount();
                for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
                {
                    PlayerWaypoint? waypoint = Player.GetWaypoint(waypointIndex);
                    if (waypoint != null && waypoint.SystemId == Player.GetSystem())
                    {
                        Entries.Add(new ContactEntry(ContactWaypoint, null, 0.0f, 0, waypointIndex));
                        break;
                    }
                }
                int objectives = Player.GetObjectiveCount();
                if (objectives > 1)
                    objectives = 1;
                Universe.StarSystem? system = Universe.GetSystem(Player.GetSystem());
                for (int objectiveIndex = 0; objectiveIndex < objectives; objectiveIndex++)
                {
                    MissionObjective? objective = Player.GetObjective(objectiveIndex);
                    Vector location = default;
                    uint locationSystem = 0;
                    if (objective!.GetObject() != null ||
                        (objective.GetLocation(ref location, ref locationSystem) && locationSystem == system!.GetId()))
                        Entries.Add(new ContactEntry(ContactObjective, null, 0.0f, 0, objectiveIndex));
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
            int kind = GetKind(simple);
            if (kind == ContactNone)
                continue;
            if (Filter == FilterLoot)
            {
                if (kind != ContactLoot)
                    continue;
            }
            else if (Filter == FilterShips)
            {
                if (kind != ContactShip && kind != ContactBattleship && kind != ContactFreighter &&
                    kind != ContactTransport && kind != ContactNomad)
                    continue;
            }
            else if (Filter == FilterSolars)
            {
                if (kind != ContactPlanet && kind != ContactStation && kind != ContactJumpGate &&
                    kind != ContactTradeLane && kind != ContactWeaponsPlatform && kind != ContactDepot)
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
                Entries.Add(new ContactEntry(kind, @object, 0.0f, 0, 0) { Watched = true });
            }
        }
        if (watchedObjectGone)
            NeuroNet.Unwatch(null);

        if (HudTarget.Current.GetMode(false) != HudTarget.ModeFormation && (Filter == FilterImportant || Filter == FilterAll))
        {
            SpaceObject? target = ship.GetTarget();
            if (target != null && !ContactEntry.s_listTargetFound)
            {
                SimpleObject? simple = SimpleObject.Cast(target.GetCommonObject());
                int kind = GetKind(simple);
                if (kind != ContactNone)
                {
                    ClientGameObject? @object = ObjectDatabase.FindById(simple!.GetId(), (int)ObjectKind.Any);
                    if (@object != null)
                        Entries.Add(new ContactEntry(kind, @object, 0.0f, 0, 0));
                }
            }
        }
        if (HudTarget.Current.GetMode(false) != HudTarget.ModeFormation)
            Entries = [.. Entries.OrderBy(entry => entry.Distance)];
    }

    public void SetRowIcon(int row, ContactEntry entry, ClientGameObject? @object)
    {
        string? model = s_contactModels[entry.Kind];
        ButtonIcon? icon = Icons[entry.Kind];
        if (@object != null && HudReceiver.IsSpeaker(@object.GetId()))
        {
            model = s_chatModel;
            icon = ChatIcon;
        }
        if (string.CompareOrdinal(IconButtons[row]!.ModelFile, model) != 0)
        {
            IconButtons[row]!.SetModel(model, null);
            IconButtons[row]!.Icon = icon;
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
            if ((IconButtons[row]!.HitTest(direction) || RangeTexts[row]!.HitTest(direction) ||
                NameTexts[row]!.HitTest(direction)) && !NeuroNet.IsUnavailable())
                color = InterfaceColors.Blink(color);
        }
        IconButtons[row]!.SetCustomColor(color, true);
        RangeTexts[row]!.SetCustomColor(color, true);
        NameTexts[row]!.SetCustomColor(color, true);
    }

    public void SwapBlocks()
    {
        for (int row = 0; row < RowCount; row++)
        {
            TextBlock? block = ObjectNameBlocks[row];
            if (block != null)
            {
                TextControl text = NameTexts[row]!;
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
        ImportantButton!.SetSelected(Filter == FilterImportant);
        ShipsButton!.SetSelected(Filter == FilterShips);
        SolarButton!.SetSelected(Filter == FilterSolars);
        AllButton!.SetSelected(Filter == FilterAll);
        LootButton!.SetSelected(Filter == FilterLoot);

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

        uint targetId = 0;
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
                if (@object == null && entry.Kind != ContactWaypoint && entry.Kind != ContactObjective)
                {
                    RebuildPending = true;
                    ++entryIndex;
                    continue;
                }
                if (@object != null && @object.TextValid())
                    ObjectNameBlocks[row] = @object.GetText();
                bool active = ContactEntry.Matches(entry, targetId, Filter != FilterAll);
                SetRowIcon(row, entry, @object);
                Rgba color = InterfaceColors.LightBlue;
                if (entry.Kind == ContactWaypoint || entry.Kind == ContactObjective)
                    color = InterfaceColors.Waypoint;
                else
                {
                    color = NeuroNet.GetObjectColor(player, @object);
                    if (color.R == InterfaceColors.White.R && color.G == InterfaceColors.White.G && color.B == InterfaceColors.White.B)
                    {
                        Ship? ship = Ship.Cast(@object);
                        if (ship != null && !ship.Player)
                        {
                            uint affiliation = 0;
                            if (Reputation.Vibe.GetAffiliation(ship.Vibe, ref affiliation, false) != 0 ||
                                affiliation == unchecked((uint)-1))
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
            IconButtons[row]!.Show();
            RangeTexts[row]!.Show();
            NameTexts[row]!.Show();
            ContactEntry entry = Entries[entryIndex];
            ClientGameObject? @object = (ClientGameObject?)entry.Object.Get();
            if (@object == null && entry.Kind != ContactWaypoint && entry.Kind != ContactObjective)
            {
                RebuildPending = true;
                ++entryIndex;
                continue;
            }

            int range = FloatToInt(entry.Distance);
            if (range < 2000)
                RangeTexts[row]!.SetTextAscii($"{range}");
            else if (range < 10000)
                RangeTexts[row]!.SetTextAscii($"{range / 1000}.{range % 1000 / 100}K");
            else if (range < 99999)
                RangeTexts[row]!.SetTextAscii($"{range / 1000}K");
            else
                RangeTexts[row]!.ReplaceTextIds(974);

            string name = "";
            bool nameFound = false;
            if (@object == null)
            {
                if (entry.Kind == ContactWaypoint)
                {
                    if (entry.WaypointOrObjectiveIndex < Player.GetWaypointCount())
                    {
                        PlayerWaypoint waypoint = Player.GetWaypoint(entry.WaypointOrObjectiveIndex)!;
                        string format = "";
                        ResourceStrings.Load(1092, ref format, 64);
                        name = Liberty.Game.ResourceFormat.FormatWide(format, waypoint.Number);
                    }
                    else
                        ResourceStrings.Load(ResourceStrings.IdsWaypoint, ref name, 255);
                }
                else
                    ResourceStrings.Load(1091, ref name, 255);
                nameFound = true;
            }
            else if (@object.TextValid() && !(refreshTradeLaneNames && entry.Kind == ContactTradeLane))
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
                            if (Reputation.Vibe.GetName(ship.Vibe, first, second, ref vibeName) == 0)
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
                        uint shortName = FactionShortName(ship.Vibe);
                        FormattedText first = new FormattedText();
                        FormattedText second = new FormattedText();
                        string? vibeName = null;
                        if (Reputation.Vibe.GetName(ship.Vibe, first, second, ref vibeName) == 0 && first.StringId == 0 &&
                            second.StringId != 0)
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
                        TextBlock block = @object.GetText()!;
                        block.SetFont(ship.Player ? PlayerNameFont : SmallFont);
                        SetName(block, ref name);
                        ObjectNameBlocks[row] = block;
                    }
                }
                if (!nameFound)
                {
                    if (entry.Kind == ContactShip || entry.Kind == ContactFreighter || entry.Kind == ContactTransport)
                    {
                        ++entryIndex;
                        continue;
                    }
                    SimpleObject? simple = SimpleObject.Cast(@object);
                    if (simple != null)
                    {
                        if (entry.Kind == ContactNomad && (simple.Type & ObjectType.Ships) != 0)
                        {
                            ++entryIndex;
                            continue;
                        }
                        if (HudObjectInfo.IsUnvisitedSolar(simple))
                            AppendResource(ref name, HudObjectInfo.GetTypeName(simple));
                        else
                        {
                            WString laneName = new WString();
                            if ((simple.Type & ObjectType.TradelaneRing) != 0 &&
                                HudObjectText.Get(simple, laneName, 1, false))
                                name = laneName.Value!;
                            else
                                AppendResource(ref name, ObjectNames.GetNameResourceId(simple));
                            @object.SetTextValid(true);
                            TextBlock block = @object.GetText()!;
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

            TextControl text = NameTexts[row]!;
            bool playerRow = entry.Kind == ContactPlayer || entry.Kind == ContactGroupPlayer;
            if (ObjectNameBlocks[row] == null)
                text.SetFont(playerRow ? PlayerNameFont : SmallFont);
            text.Offset = text.HomePosition;
            if (playerRow)
                text.Offset.Y = (float)(text.Offset.Y - 0.004);
            text.SetModelOffset(text.Offset);
            if (ObjectNameBlocks[row] == null)
                text.ReplaceText(name);

            bool active = ContactEntry.Matches(entry, targetId, Filter != FilterAll);
            SetRowIcon(row, entry, @object);
            Rgba color = InterfaceColors.LightBlue;
            if (entry.Kind == ContactWaypoint || entry.Kind == ContactObjective)
                color = InterfaceColors.Waypoint;
            else
                color = NeuroNet.GetObjectColor(player, @object);
            SetRowColor(row, color, active);
            IconButtons[row]!.SetToolTip(s_contactToolTips[entry.Kind]);
            if (++row >= RowCount)
                break;
            ++entryIndex;
        }
        for (; row < RowCount; row++)
        {
            RangeTexts[row]!.Hide();
            NameTexts[row]!.Hide();
            IconButtons[row]!.Hide();
        }
        Scroll!.SetScrollRange(0, Entries.Count - 1);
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
        int mode = HudTarget.Current!.GetMode(false);
        if ((mode == HudTarget.ModeContactList || mode == HudTarget.ModeFormation) && Mouse.IsEnabled() &&
            Space.GetPlayer() != null && !Letterbox.IsOn())
            SetHidden(false);
        base.UpdateDisabled();
    }

    public virtual bool Handle(int @event)
    {
        if (NeuroNet.IsUnavailable())
            return false;
        ClientGameObject? player = Space.GetPlayer();
        Ship? ship = null;
        if (player != null && player.Kind == (int)ObjectKind.Ship)
            ship = Ship.Cast(player);
        if (ship == null)
            return false;
        int count = Entries.Count;
        if (count == 0)
            return false;

        SpaceObject? target = ship.GetTarget();
        if (target != null)
        {
            uint id = target.GetId();
            int index = 0;
            for (int entryIndex = 0; entryIndex < Entries.Count; ++entryIndex, index++)
            {
                if (!ContactEntry.Matches(Entries[entryIndex], id, true))
                    continue;
                if (@event == UserCommand.NextTarget)
                {
                    if (++index >= count)
                        index = 0;
                    if (GetEntry(index)!.ObjectId == player!.GetId() && ++index >= count)
                        index = 0;
                }
                else if (@event == UserCommand.PreviousTarget)
                {
                    if (--index < 0)
                        index = count - 1;
                    if (GetEntry(index)!.ObjectId == player!.GetId() && --index < 0)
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

    public int GetKind(SimpleObject? @object)
    {
        if (@object == null)
            return ContactNone;
        ObjectType type = @object.Type;
        Ship? ship = Ship.Cast(@object);
        if (ship != null)
        {
            if (ship.Player)
            {
                if (ship.PlayerGroupId != 0)
                {
                    ClientGameObject? player = Space.GetPlayer();
                    if (player != null && Ship.Cast(player)!.PlayerGroupId == ship.PlayerGroupId)
                        return ContactGroupPlayer;
                }
                return ContactPlayer;
            }
            if ((type & (ObjectType.Freighter | ObjectType.Mining)) != 0)
                return ContactFreighter;
            if (IsNomad(@object))
                return ContactNomad;
            if ((type & ObjectType.Transport) != 0)
                return ContactTransport;
            return (type & ObjectType.Capital) != 0 ? ContactBattleship : ContactShip;
        }
        if ((type & ObjectType.TradelaneRing) != 0)
            return ContactTradeLane;
        if ((type & (ObjectType.Moon | ObjectType.Planet)) != 0)
            return ContactPlanet;
        if ((type & ObjectType.Gates) != 0)
            return ContactJumpGate;
        if ((type & StationTypes) != 0)
            return ContactStation;
        if ((type & PlatformTypes) != 0)
            return ContactWeaponsPlatform;
        if ((type & ObjectType.DestroyableDepot) != 0)
            return ContactDepot;
        return (type & ObjectType.Loot) != 0 ? ContactLoot : ContactNone;
    }
}
