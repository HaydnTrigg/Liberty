using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Bases;

public class NavBar : WindowControl, IButtonMover, IButtonScaler
{
    public void DestroyBackground()
    {
        if (PanelBackground != null)
        {
            WindowManager.Destroy(PanelBackground);
            PanelBackground = null;
        }
    }

    public bool Usable()
    {
        return Mouse.IsEnabled() && !FadingOut && !FadingIn && !WindowManager.NeuroNetDialogOpen;
    }

    public int TabCount()
    {
        int count = 0;
        foreach (var entry in _entries)
        {
            if (!entry.IsRoom && !entry.Disabled)
            {
                count++;
            }
        }
        return count;
    }

    internal NavBarEntry? FirstEntry()
    {
        foreach (var entry in _entries)
        {
            if (entry.Target != null && entry.Target.StateRead == 1)
            {
                return entry;
            }
        }
        return null;
    }

    internal void Choose(NavBarEntry? entry)
    {
        if (entry!.Target != null && entry.Target.StateRead != 0)
        {
            if (_chosen == null)
            {
                _chosen = entry;
            }
            MoveToEntry(_chosen, entry);
        }
        else
        {
            OpenEntry(entry);
        }
    }

    public string VirtualRoom = "";
    internal List<NavBarEntry> _entries = [];
    public Dictionary<string, string> ButtonModels = new(StringComparer.Ordinal);
    public string? DefaultButtonModel;
    public Queue<string> FreeRoomControls = [];
    public Queue<string> FreeButtonControls = [];
    internal NavBarEntry? _chosen;
    public bool FadingOut = false;
    public float FadeElapsed = 0.0f;
    public bool FadingIn = false;
    public bool DeskPending = false;
    public uint DeskRoom = 0;
    public bool ScriptPlaying = false;
    public float ButtonWaitTime = 0.0f;
    public bool RepairPending = false;
    public bool ReturnToFrontDesk = false;
    public StaticControl? ManeuverFrame;
    public StaticControl? ManeuverTab;
    public CharacterObject? DealerCharacter;
    public bool DealerClickPending = false;
    public StaticControl? PanelBackground;
    internal NavBarEntry? _panelEntry;
    internal NavBarEntry? _waitingPanel;
    internal NavBarEntry? _waitingLower;

    public ButtonMoverState ButtonMoverState { get; } = new();

    public ButtonScalerState ButtonScalerState { get; } = new();

    public static void PlacePlayer(string? name)
    {
        RoomObject? room = LocationController.Instance.GetCurrentRoom();
        OwnerVector<SetpointInfo> setpoints = LocationController.Instance.GetRoomData(LocationController.Instance.CurrentRoom)!.Setpoints;
        for (int setpointIndex = 0; setpointIndex < setpoints.Count(); setpointIndex++)
        {
            SetpointInfo? setpoint = setpoints[setpointIndex];
            if (!string.Equals(setpoint!.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            CharacterObject? player = room!.FindPlayerCharacter();
            if (player != null)
            {
                var deformable = player.Model.Deformable;
                deformable?.SetPosition(setpoint.Csys.Position);
                deformable?.SetOrientation(setpoint.Csys.Orientation);
                player.SetFloorHeight(setpoint.Csys.Position.Y);
            }
            break;
        }
    }

    public static void Open()
    {
        Window3D? window = WindowManager.Find("NavBar");
        if (window == null)
        {
            window = WindowManager.CreateWindow("NavBar", "NavBar", null, null);
        }
        if (window != null && window.AsControl() != null)
        {
            ((NavBar)window.AsControl()!).OpenInRoom();
        }
    }

    public static void Close()
    {
        NavBar? navBar = (NavBar?)WindowManager.Find("NavBar");
        if (navBar != null)
        {
            navBar.DestroyBackground();
            DeleteRoomControls();
            navBar.OnClose();
            navBar.Delete();
        }
    }

    public static void ShowInventoryItem(int item)
    {
        NavBar? navBar = FindOpen();
        if (navBar != null)
        {
            ((IButtonMover)navBar).Finish();
            navBar.SwapDealerEntries(true);
            navBar.ReturnToFrontDesk = true;
            NeuroNetInventory.OpenShipDealer((uint)item);
        }
    }

    public static void SelectEntryOfKind(int kind)
    {
        NavBar? navBar = FindOpen();
        if (navBar == null || navBar.RepairPending)
        {
            return;
        }
        if (((IButtonMover)navBar).IsActive())
        {
            ((IButtonMover)navBar).Finish();
        }
        foreach (var entry in navBar._entries)
        {
            if (entry.Kind == kind)
            {
                navBar.Choose(entry);
                return;
            }
        }
    }

    public static void ResumePendingEntry(bool notifyVendors)
    {
        NavBar? navBar = FindOpen();
        if (navBar == null)
        {
            return;
        }
        if (notifyVendors)
        {
            navBar.CloseVendors();
        }
        navBar.ReopenPanel();
    }

    public static bool IsVendorOpen()
    {
        if (FindOpen() == null)
        {
            return false;
        }
        return WindowManager.Find("NN_Repair") != null || WindowManager.Find("NN_ShipTrader") != null
            || WindowManager.Find("NN_News") != null || WindowManager.Find("NN_MissionVendor") != null;
    }

    public static bool IsAnimating()
    {
        NavBar? navBar = (NavBar?)WindowManager.Find("NavBar");
        if (navBar == null)
        {
            return false;
        }
        return ((IButtonMover)navBar).IsActive() || ((IButtonScaler)navBar).IsActive();
    }

    public static void SetRepairDisabled(bool disable)
    {
        NavBar? navBar = FindOpen();
        if (navBar != null)
        {
            navBar.UpdateRepairEntry(disable);
        }
    }

    public static bool OpenDealerFor(CharacterObject? character, int kind)
    {
        NavBar? navBar = FindOpen();
        if (navBar != null)
        {
            return navBar.OpenDealerEntry(character, kind);
        }
        return false;
    }

    public static void RestoreEntries()
    {
        NavBar? navBar = FindOpen();
        if (navBar != null)
        {
            navBar.SwapDealerEntries(false);
        }
    }

    internal const float AnimationTime = 0.3f;
    internal const float TabWaitTime = 0.25f;
    internal static readonly Vector s_repairLowered = new(0.0f, -0.35f, 0.0f);
    internal static readonly Vector s_shipDealerLowered = new(0.0f, -0.35f, 0.0f);
    internal static readonly Vector s_newsLowered = new(0.0f, -0.4f, 0.0f);
    internal static readonly Vector s_missionsLowered = new(0.0f, -0.4f, 0.0f);
    internal static string?[] s_tabModels = new string?[] { "Interface\\Baseside\\CITY_maneuvertab1.cmp", "Interface\\Baseside\\CITY_maneuvertab2.cmp", "Interface\\Baseside\\CITY_maneuvertab3.cmp" };
    internal static float[] s_tabOffsetsOne = new float[] { 0.0f };
    internal static float[] s_tabOffsetsTwo = new float[] { -0.018f, 0.018f };
    internal static float[] s_tabOffsetsThree = new float[] { -0.037f, 0.0f, 0.037f };
    internal static float[][] s_tabOffsets = new float[][] { s_tabOffsetsOne, s_tabOffsetsTwo, s_tabOffsetsThree };
    internal static float[] s_buttonOffsetsOne = new float[] { 0.0f };
    internal static float[] s_buttonOffsetsTwo = new float[] { 0.0325f, -0.0325f };
    internal static float[] s_buttonOffsetsThree = new float[] { 0.065f, 0.0f, -0.065f };
    internal static float[] s_buttonOffsetsFour = new float[] { 0.0975f, 0.0325f, -0.0325f, -0.0975f };
    internal static float[] s_buttonOffsetsFive = new float[] { 0.13f, 0.065f, 0.0f, -0.065f, -0.13f };
    internal static float[][] s_buttonOffsets = new float[][] { s_buttonOffsetsOne, s_buttonOffsetsTwo, s_buttonOffsetsThree, s_buttonOffsetsFour, s_buttonOffsetsFive };
    internal static string?[] s_frameModels = new string?[] { "Interface\\HUD\\HUD_maneuverbox2.cmp", "Interface\\HUD\\HUD_maneuverbox3.cmp", "Interface\\HUD\\HUD_maneuverbox4.cmp", "Interface\\HUD\\HUD_maneuverbox5.cmp", "Interface\\HUD\\HUD_maneuverbox6.cmp" };
    internal static NameValue[] s_hotspotNames = new NameValue[]
    {
        new() { Name = "IDS_HOTSPOT_EXIT", Value = 0x1965 },
        new() { Name = "IDS_HOTSPOT_BAR", Value = 0x196A },
        new() { Name = "IDS_HOTSPOT_COMMODITYTRADER", Value = 0x1969 },
        new() { Name = "IDS_HOTSPOT_EQUIPMENTDEALER", Value = 0x1968 },
        new() { Name = "IDS_HOTSPOT_SHIPDEALER", Value = 0x196B },
        new() { Name = "IDS_HOTSPOT_PLANETSCAPE", Value = 0x1976 },
        new() { Name = "IDS_HOTSPOT_DECK", Value = 0x1977 },
        new() { Name = "IDS_HOTSPOT_LAUNCH", Value = 0x196C },
        new() { Name = "IDS_NN_REPAIR_YOUR_SHIP", Value = 0x475 },
        new() { Name = "IDS_HOTSPOT_NEWSVENDOR", Value = 0x1966 },
        new() { Name = "IDS_HOTSPOT_MISSIONVENDOR", Value = 0x1967 },
        new() { Name = "IDS_COMMODITYTRADER_NAME", Value = 0x48B },
        new() { Name = "IDS_DEALER_FRONT_DESK", Value = 0x196E },
        new() { Name = "IDS_EQUIPMENTDEALER_NAME", Value = 0x48C },
        new() { Name = "IDS_SHIPDEALER_NAME", Value = 0x48D },
        new() { Name = "IDS_EQUIPMENT_ROOM_RIGHT", Value = 0x40E },
        new() { Name = "IDS_HOTSPOT_COMMODITYTRADER_ROOM", Value = 0x527 },
        new() { Name = "IDS_HOTSPOT_EQUIPMENTDEALER_ROOM", Value = 0x528 },
        new() { Name = "IDS_HOTSPOT_SHIPDEALER_ROOM", Value = 0x529 }
    };
    internal const uint IdsHotspotEquipmentDealer = 0x1968;
    internal const uint IdsHotspotShipDealer = 0x196B;
    internal const uint IdsMustHaveEngine = 0x49D;
    internal const uint IdsMustHavePowerPlant = 0x49E;
    internal const uint IdsMustHaveScanner = 0x49F;
    internal const int ButtonTargetShown = 0x10000;

    internal static void SetBaseVisited(VisitFlags bits)
    {
        uint @base = LocationController.Instance.GetBaseObject();
        if (@base != 0)
        {
            VisitFlags state = VisitFlags.None;
            Player.GetVisitedState(@base, ref state);
            state |= bits;
            Player.SetVisitedState(@base, state, true);
        }
    }

    internal static void CloseVendor(string? name)
    {
        Window3D? window = WindowManager.Find(name);
        if (window != null && window.AsControl() != null)
        {
            window.AsControl()!.CloseVendorWindow();
        }
    }

    internal static bool IsWindowShown(string? name)
    {
        Window3D? window = WindowManager.Find(name);
        return window != null && window.Visible && window.Parent != null;
    }

    internal static void DeleteRoomControls()
    {
        for (int controlNumber = 1; controlNumber < 10; controlNumber++)
        {
            string name;
            name = $"RoomControl{controlNumber}";
            Window3D? window = WindowManager.Find(name);
            if (window != null)
            {
                window.AsControl()?.Delete();
            }
            name = $"ButtonControl{controlNumber}";
            window = WindowManager.Find(name);
            if (window != null)
            {
                window.AsControl()?.Delete();
            }
        }
    }

    internal static void SayMissing(string? line, uint toolTipId)
    {
        Messaging.Say(NicknameId.Create(line));
        Rollover.Show(toolTipId, 8.0f);
    }

    internal static bool CanLaunch()
    {
        bool engine = false;
        bool power = false;
        bool scanner = false;
        foreach (var item in Player.GetEquipment()!.Equip)
        {
            if (!item.Equipped)
            {
                continue;
            }
            Archetype.Equipment? equipment = Archetype.GetEquipment(item.ArchetypeId);
            if (equipment == null)
            {
                continue;
            }
            switch (equipment.GetClassType())
            {
                case Archetype.ClassType.Engine:
                    engine = true;
                    break;
                case Archetype.ClassType.Power:
                    power = true;
                    break;
                case Archetype.ClassType.Scanner:
                    scanner = true;
                    break;
                default:
                    break;
            }
        }
        if (!engine)
        {
            SayMissing("must_have_mounted_engine_to_launch", IdsMustHaveEngine);
            return false;
        }
        if (!power)
        {
            SayMissing("must_have_mounted_power_plant_to_launch", IdsMustHavePowerPlant);
            return false;
        }
        if (!scanner)
        {
            SayMissing("must_have_mounted_scanner_to_launch", IdsMustHaveScanner);
            return false;
        }
        return true;
    }

    internal static uint RoomId(string? room)
    {
        return BaseData.MakeLocationId(LocationController.Instance.GetCurrentBaseData()!.GetBaseId(), room);
    }

    internal static void CameraDone(NavBar navBar, bool aborted)
    {
        navBar.ScriptPlaying = false;
        Mouse.SetEnabled(true);
        if (navBar._chosen != null)
        {
            navBar.OpenEntry(navBar._chosen);
        }
    }

    internal static NavBar? FindOpen()
    {
        Window3D? window = WindowManager.Find("NavBar");
        if (window == null)
        {
            return null;
        }
        return (NavBar?)window.AsControl();
    }

    protected override void Destruct()
    {
        DestroyBackground();
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? parameter)
    {
        ManeuverFrame = CreateStatic("ManeuverFrame", "Interface\\HUD\\HUD_maneuverbox6.cmp", new Vector(0.0f, 0.176f, -0.5f),
            null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        ManeuverTab = CreateStatic("ManeuverTab", "Interface\\Baseside\\CITY_maneuvertab3.cmp",
            new Vector(0.0f, 0.282f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        ManeuverTab!.Hide();
        if (!base.Setup(parent, parameter))
        {
            WindowManager.Destroy(ManeuverFrame);
            WindowManager.Destroy(ManeuverTab);
            return false;
        }

        string path = "";
        GamePaths.GetFileSystemPath(ref path, "interface\\baseside\\navbar.ini", null);
        ReadIni(path);
        IniFileReader ini = new();
        if (ini.Open(path) && ini.FindHeader("NavBar"))
        {
            while (ini.ReadValue())
            {
                string? model = ini.GetValueString();
                string? entryName = ini.GetValueName();
                KeepModel(entryName, model);
            }
        }
        DefaultButtonModel = "interface\\baseside\\unknown.3db";
        return true;
    }

    public void OpenInRoom()
    {
        ReturnToFrontDesk = false;
        if (LocationController.Instance.GetCurrentRoom() == null || LocationController.Instance.GetCurrentBaseData() == null)
        {
            return;
        }
        BuildEntries();
        _chosen = FirstEntry();
        MarkEntries();
    }

    public void MarkEntries()
    {
        uint room = LocationController.Instance.CurrentRoom;
        foreach (var entry in _entries)
        {
            if (entry.IsRoom)
            {
                bool selected;
                if (VirtualRoom.Length == 0)
                {
                    selected = entry.Location == room;
                }
                else
                {
                    string? name = entry.Target!.RoomSwitch;
                    selected = name != null && string.CompareOrdinal(VirtualRoom, name) == 0;
                }
                entry.Button!.SetSelected(selected);
            }
            else if (entry.Kind == HotspotBehavior.FrontDesk)
            {
                entry.Disabled = true;
                entry.Button!.Active = false;
            }
            else if (entry.Kind == HotspotBehavior.Repair)
            {
                bool repair = NeuroNetRepair.IsNeeded();
                entry.Button!.Active = repair;
                entry.Disabled = !repair;
            }
            else
            {
                entry.Button!.Active = true;
            }
        }
        PlaceButtons();
        LayoutTab(true);
    }

    public void LayoutTab(bool slide)
    {
        NavBarEntry? selected = null;
        float shift = 0.0f;
        bool first = true;
        NavBarEntry? last = null;
        foreach (var entry in _entries)
        {
            if (!entry.IsRoom)
            {
                continue;
            }
            shift = 0.0f;
            if (((ButtonControl)entry.Button!).Selected)
            {
                selected = entry;
                if (first)
                {
                    shift = -0.01f;
                    break;
                }
            }
            last = entry;
            first = false;
        }
        if (last == selected)
        {
            shift = 0.01f;
        }
        if (selected == null)
        {
            return;
        }

        Vector position = selected.Button!.Offset;
        int count = TabCount();
        if (count <= 0 || count >= 4)
        {
            return;
        }
        count--;
        if (count > 0)
        {
            position.X += shift;
        }
        ManeuverTab!.SetModel(s_tabModels[count], null);
        Vector tab = new(position.X, 0.295f, -1.0f);
        ManeuverTab.SetModelOffset(tab);

        float[] offset = s_tabOffsets[count];
        int offsetIndex = 0;
        ((IButtonMover)this).Begin(AnimationTime);
        ButtonWaitTime = TabWaitTime;
        NavBarEntry? frontDesk = null;
        NavBarEntry? dealer = null;
        foreach (var entry in _entries)
        {
            if (entry.IsRoom)
            {
                continue;
            }
            if (!entry.Disabled)
            {
                Vector destination = new(offset[offsetIndex++] + position.X, position.Y - 0.065f, position.Z);
                if (slide)
                {
                    entry.Button!.SetModelOffset(position);
                    ((IButtonMover)this).Add(entry.Button, position, destination);
                }
                else
                {
                    entry.Button!.SetModelOffset(destination);
                }
                entry.Offset = destination;
            }
            if (entry.Kind == HotspotBehavior.FrontDesk)
            {
                frontDesk = entry;
            }
            if (entry.Kind == HotspotBehavior.StartDealer || entry.Kind == HotspotBehavior.StartShipDealer
                || entry.Kind == HotspotBehavior.StartEquipDealer)
            {
                dealer = entry;
            }
        }
        if (slide && frontDesk != null && dealer != null)
        {
            frontDesk.Button!.SetModelOffset(dealer.Offset);
        }
    }

    public void PlaceButtons()
    {
        int count = 0;
        foreach (var entry in _entries)
        {
            if (entry.IsRoom)
            {
                count++;
            }
        }
        if (count > 5)
        {
            count = 5;
        }
        count--;
        if (count < 0)
        {
            return;
        }
        float[] offset = s_buttonOffsets[count];
        int offsetIndex = 0;
        foreach (var entry in _entries)
        {
            if (entry.IsRoom)
            {
                if (offsetIndex >= offset.Length)
                {
                    continue;
                }
                Vector position = new(offset[offsetIndex++], 0.007f, 0.0f);
                entry.Button!.SetModelOffset(position);
            }
        }
        ManeuverFrame!.SetModel(s_frameModels[count], null);
    }

    public void UpdateRepairEntry(bool disable)
    {
        foreach (var entry in _entries)
        {
            if (!entry.IsRoom && entry.Kind == HotspotBehavior.Repair)
            {
                bool repair = NeuroNetRepair.IsNeeded();
                bool disabled = !repair || disable;
                entry.Button!.Active = !disabled;
                bool wasDisabled = entry.Disabled;
                entry.Disabled = disabled;
                if (wasDisabled != entry.Disabled)
                {
                    LayoutTab(false);
                }
                break;
            }
        }
    }

    public void CloseVendors()
    {
        CloseVendor("NN_Repair");
        CloseVendor("NN_ShipTrader");
        CloseVendor("NN_News");
        CloseVendor("NN_MissionVendor");
    }

    public override void Draw()
    {
        if (Mouse.IsEnabled() && !FadingOut && !FadingIn && !NeuroNet.IsUnavailable())
        {
            base.Draw();
        }
    }

    public override void Update()
    {
        UpdateOwn();

        bool visible = Usable();
        ManeuverFrame!.SetShown(visible);
        int count = TabCount();
        ManeuverTab!.SetShown(visible && count != 0);
        foreach (var entry in _entries)
        {
            entry.Button!.SetShown(visible);
            if (entry.Disabled)
            {
                entry.Button.Active = false;
            }
        }

        if (Usable())
        {
            bool repair = false;
            if (ReturnToFrontDesk)
            {
                foreach (var entry in _entries)
                {
                    if (!entry.IsRoom && entry.Lowered && entry.Kind == HotspotBehavior.Repair)
                    {
                        repair = true;
                    }
                }
            }
            if (ReturnToFrontDesk && (repair || (!((IButtonMover)this).IsActive() && !((IButtonScaler)this).IsActive()))
                && WindowManager.Find("NN_Dealer") == null && WindowManager.Find("NN_ShipTrader") == null)
            {
                ReturnToFrontDesk = false;
                foreach (var entry in _entries)
                {
                    if (!entry.IsRoom && entry.Kind == HotspotBehavior.FrontDesk)
                    {
                        MoveToEntry(_chosen, entry);
                        break;
                    }
                }
            }
            if (ButtonWaitTime > 0.0f)
            {
                ButtonWaitTime = (float)(ButtonWaitTime - FrameTiming.GetDelta());
            }
            else
            {
                ((IButtonMover)this).UpdateMoves();
                ((IButtonScaler)this).UpdateScales();
            }
        }

        if (FadingOut || FadingIn)
        {
            FadeElapsed = (float)(FadeElapsed + FrameTiming.GetDelta());
            if (FadeElapsed >= ScreenFade.Duration)
            {
                if (FadingOut)
                {
                    FadingOut = false;
                    PlaceCamera();
                }
                else if (FadingIn)
                {
                    FadingIn = false;
                    Mouse.SetEnabled(true);
                    SelectEntry(_chosen);
                }
            }
        }

        if (DeskPending && DeskRoom != LocationController.Instance.CurrentRoom)
        {
            DeskPending = false;
            if (VirtualRoom.Length != 0)
            {
                RoomObject? room = LocationController.Instance.GetCurrentRoom();
                if (string.Equals(VirtualRoom, "Trader", StringComparison.OrdinalIgnoreCase))
                {
                    room!.SetCamera("Camera_Trader_Desk");
                    PlacePlayer("Player_Trader");
                }
                if (string.Equals(VirtualRoom, "Equipment", StringComparison.OrdinalIgnoreCase))
                {
                    room!.SetCamera("Camera_Equip_Desk");
                    PlacePlayer("Player_Equip");
                }
                if (string.Equals(VirtualRoom, "ShipDealer", StringComparison.OrdinalIgnoreCase))
                {
                    room!.SetCamera("Camera_Ship_Desk");
                    PlacePlayer("Player_Ship");
                }
            }
        }

        if (RepairPending && !FadingOut && !FadingIn && ButtonWaitTime <= 0.0f && !((IButtonMover)this).IsActive()
            && !((IButtonScaler)this).IsActive() && Usable())
        {
            bool equipment;
            if (VirtualRoom.Length != 0)
            {
                equipment = string.Equals(VirtualRoom, "Equipment", StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                uint room = LocationController.Instance.CurrentRoom;
                equipment = room == RoomId("Equipment");
            }
            if (equipment)
            {
                RepairPending = false;
                foreach (var entry in _entries)
                {
                    if (!entry.IsRoom && entry.Kind == HotspotBehavior.Repair)
                    {
                        LowerEntry(entry);
                        break;
                    }
                }
            }
        }

        if (DealerClickPending && !FadingOut && !FadingIn && Usable())
        {
            ((IButtonMover)this).Finish();
            if (DealerCharacter != null)
            {
                DealerCharacter.OnHotspotClick();
                DealerCharacter = null;
                DealerClickPending = false;
            }
        }

        if (!((IButtonMover)this).IsActive() && !((IButtonScaler)this).IsActive() && _waitingPanel != null)
        {
            CloseVendors();
            OpenPanel(_waitingPanel);
            _waitingPanel = null;
            return;
        }
        if (!((IButtonMover)this).IsActive() && !((IButtonScaler)this).IsActive() && _waitingLower != null)
        {
            LowerEntry(_waitingLower);
            _waitingLower = null;
        }
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        if (message != ControlNotification.Clicked || WindowManager.NeuroNetDialogOpen)
        {
            return false;
        }
        if (((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive())
        {
            return true;
        }
        RoomObject? room = LocationController.Instance.GetCurrentRoom();
        if (room != null && room.IsCameraMoving())
        {
            return true;
        }
        foreach (var entry in _entries)
        {
            if (entry.Button != sender)
            {
                continue;
            }
            if (!entry.IsRoom)
            {
                int dealer = 0;
                if (entry.Kind == HotspotBehavior.StartDealer)
                {
                    dealer = CharacterObject.VendorTrader;
                }
                else if (entry.Kind == HotspotBehavior.StartShipDealer)
                {
                    dealer = CharacterObject.VendorShipDealer;
                }
                else if (entry.Kind == HotspotBehavior.StartEquipDealer)
                {
                    dealer = CharacterObject.VendorEquipmentDealer;
                }
                if (dealer != 0)
                {
                    CharacterObject? character = LocationController.Instance.GetCurrentRoom()!.FindCharacterByType(dealer);
                    if (character != null)
                    {
                        character.OnHotspotClick();
                        return true;
                    }
                }
            }
            Choose(entry);
            return true;
        }
        return false;
    }

    public void KeepModel(string? entryName, string? model)
    {
        ButtonModels[entryName!] = model!;
    }

    public void BuildEntries()
    {
        _entries.Clear();
        for (int controlNumber = 1; controlNumber < 10; controlNumber++)
        {
            string name;
            name = $"RoomControl{controlNumber}";
            FreeRoomControls.Enqueue(name);
            name = $"ButtonControl{controlNumber}";
            FreeButtonControls.Enqueue(name);
        }

        RoomData roomData = LocationController.Instance.GetCurrentRoom()!.RoomData!;
        for (int hotspotIndex = 0; hotspotIndex < roomData.Hotspots.Count(); hotspotIndex++)
        {
            RoomButtonInfo hotspot = roomData.Hotspots[hotspotIndex]!;
            if (hotspot.VirtualRoom != null && string.CompareOrdinal(VirtualRoom, hotspot.VirtualRoom) != 0)
            {
                if (!string.Equals(hotspot.VirtualRoom, "Deck", StringComparison.OrdinalIgnoreCase) && !string.Equals(hotspot.VirtualRoom, "Planetscape", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (VirtualRoom.Length != 0)
                {
                    continue;
                }
            }
            if (hotspot.Behavior == HotspotBehavior.NewsVendor)
            {
                uint @base = LocationController.Instance.GetCurrentRoom()!.Base;
                if (LocationController.Instance.GetNews(@base)!.Count() == 0)
                {
                    continue;
                }
            }

            NavBarEntry? entry;
            if (hotspot.SetVirtualRoom != null && hotspot.RoomSwitch != null)
            {
                entry = AddEntry((int)RoomId(hotspot.RoomSwitch), true, hotspot.SetVirtualRoom, hotspot.Name);
            }
            else if (hotspot.RoomSwitch != null)
            {
                entry = AddEntry((int)RoomId(hotspot.RoomSwitch), true, hotspot.RoomSwitch, hotspot.Name);
            }
            else
            {
                entry = AddEntry(hotspot.Behavior, false, hotspot.Name, hotspot.Name);
            }
            if (entry != null)
            {
                entry.Target = hotspot;
                if (hotspot.RoomSwitch != null && string.CompareOrdinal(VirtualRoom, hotspot.RoomSwitch) == 0)
                {
                    _chosen = entry;
                }
            }
        }

        if (string.CompareOrdinal(roomData.Nickname, "Cityscape") == 0 || string.CompareOrdinal(roomData.Nickname, "Deck") == 0
            || string.CompareOrdinal(roomData.Nickname, "Planetscape") == 0)
        {
            if (VirtualRoom.Length == 0 || string.CompareOrdinal(VirtualRoom, "Deck") == 0
                || string.CompareOrdinal(VirtualRoom, "Planetscape") == 0)
            {
                if (Player.GetShipArchetype() != 0)
                {
                    AddEntry(HotspotBehavior.Launch, false, "IDS_HOTSPOT_LAUNCH", "IDS_HOTSPOT_LAUNCH");
                }
            }
        }

        foreach (Queue<string> pool in new[] { FreeButtonControls, FreeRoomControls })
        {
            foreach (string name in pool)
            {
                WindowControl? window = FindChild(name);
                if (window != null)
                {
                    window.SetModel(DefaultButtonModel, null);
                    window.SetToolTip(0);
                    window.Hide();
                    window.Active = false;
                }
            }
            pool.Clear();
        }
    }

    internal NavBarEntry? AddEntry(int kind, bool roomButton, string? entryName, string? hotspot)
    {
        if (string.CompareOrdinal(entryName, "Cityscape") == 0 || string.CompareOrdinal(entryName, "Deck") == 0
            || string.CompareOrdinal(entryName, "Planetscape") == 0 || string.CompareOrdinal(entryName, "IDS_HOTSPOT_DECK") == 0
            || string.CompareOrdinal(entryName, "IDS_HOTSPOT_PLANETSCAPE") == 0)
        {
            roomButton = true;
        }

        Queue<string> pool = roomButton ? FreeButtonControls : FreeRoomControls;
        if (!pool.TryDequeue(out string? window))
        {
            return null;
        }

        if (kind == -1)
        {
            kind = (int)RoomId(entryName);
        }
        WindowControl? button = FindChild(window);
        if (button == null)
        {
            return null;
        }

        NavBarEntry entry = new();
        _entries.Insert(0, entry);
        entry.HotspotName = hotspot;
        entry.Name = entryName!;
        entry.Kind = kind;
        entry.Button = button;
        entry.IsRoom = roomButton;

        uint toolTipId = 0;
        if (!NameValue.Find(s_hotspotNames, entry.HotspotName, ref toolTipId, (uint)s_hotspotNames.Length))
        {
            GameLog.Warning($"unknown HotspotName = '{entry.HotspotName}'");
        }
        button.Show();
        button.SetToolTip((int)toolTipId);
        if (toolTipId == IdsHotspotShipDealer && kind == HotspotBehavior.StartEquipDealer)
        {
            button.SetToolTip((int)IdsHotspotEquipmentDealer);
        }
        button.UserValue = (int)toolTipId;
        if (!roomButton)
        {
            button.SetRotate(true);
        }

        if (ButtonModels.TryGetValue(entry.Name, out string? kept))
        {
            button.SetModel(kept, null);
        }
        else
        {
            button.SetModel(DefaultButtonModel, null);
            KeepModel(entry.Name, button.ModelFile);
        }
        return entry;
    }

    internal void SelectEntry(NavBarEntry? entry)
    {
        if (entry!.Target!.RoomSwitch != null && string.CompareOrdinal(VirtualRoom, entry.Target.RoomSwitch) == 0)
        {
            return;
        }

        WindowControl button = entry.Button!;
        if ((button.UserValue & ButtonTargetShown) != 0)
        {
            button.UserValue &= 0xFFFF;
            if (entry.Target == null || entry.Target.RoomSwitch == null)
            {
                VirtualRoom = "";
            }
            else
            {
                VirtualRoom = entry.Target.RoomSwitch;
            }
            _chosen = null;
            BuildEntries();
            MarkEntries();
        }
        else
        {
            button.UserValue |= ButtonTargetShown;
            _chosen = entry;
            ScreenFade.Fade(1.0f, (float)(1.0 / ScreenFade.Duration));
            FadingOut = true;
            FadeElapsed = 0.0f;
            LocationController.Instance.GetCurrentRoom()!.StopCamera();
            Mouse.SetEnabled(false);
            CloseVendors();
        }
    }

    public void PlaceCamera()
    {
        NavBarEntry entry = _chosen!;
        RoomObject room = LocationController.Instance.GetCurrentRoom()!;
        if (entry.Target == null || entry.Target.RoomSwitch == null)
        {
            room.SetCamera("Camera_0");
        }
        else if (string.Equals(entry.Target.RoomSwitch, "Trader", StringComparison.OrdinalIgnoreCase))
        {
            room.SetCamera("Camera_Trader_Desk");
            PlacePlayer("Player_Trader");
        }
        else if (string.Equals(entry.Target.RoomSwitch, "Equipment", StringComparison.OrdinalIgnoreCase))
        {
            room.SetCamera("Camera_Equip_Desk");
            PlacePlayer("Player_Equip");
        }
        else if (string.Equals(entry.Target.RoomSwitch, "ShipDealer", StringComparison.OrdinalIgnoreCase))
        {
            room.SetCamera("Camera_Ship_Desk");
            PlacePlayer("Player_Ship");
        }
        else if (string.Equals(entry.Target.RoomSwitch, "Planetscape", StringComparison.OrdinalIgnoreCase)
            || string.Equals(entry.Target.RoomSwitch, "Deck", StringComparison.OrdinalIgnoreCase))
        {
            room.SetCamera("Camera_0");
        }
        ScreenFade.Fade(0.0f, (float)(1.0 / ScreenFade.Duration));
        FadingIn = true;
        FadeElapsed = 0.0f;
    }

    internal void LowerEntry(NavBarEntry? entry)
    {
        if (((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive())
        {
            _waitingLower = entry;
            return;
        }
        NeuroNet.CloseWindow();
        InterfaceSound.PlayOrRestart(InterfaceSound.MotionSwish);

        Vector lowered;
        switch (entry!.Kind)
        {
            case HotspotBehavior.Repair:
                lowered = s_repairLowered;
                ReturnToFrontDesk = true;
                break;
            case HotspotBehavior.StartShipDealer:
                lowered = s_shipDealerLowered;
                break;
            case HotspotBehavior.MissionVendor:
                lowered = s_missionsLowered;
                break;
            case HotspotBehavior.NewsVendor:
                lowered = s_newsLowered;
                break;
            default:
                return;
        }
        entry.Lowered = true;
        entry.Offset = entry.Button!.Offset;
        ((IButtonMover)this).Begin(AnimationTime);
        ((IButtonMover)this).Add(entry.Button, entry.Offset, lowered);
    }

    internal void OpenPanel(NavBarEntry? entry)
    {
        if (((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive())
        {
            _waitingPanel = entry;
            return;
        }
        _panelEntry = entry;
        InterfaceSound.PlayOrRestart(InterfaceSound.MotionSwish);
        ShowBackground(entry!.Kind, 1.0f);
        float scale = PanelScale(entry.Kind);
        ((IButtonScaler)this).Begin(AnimationTime);
        ((IButtonScaler)this).Add(PanelBackground, 1.0f, scale);
    }

    public float PanelScale(int kind)
    {
        switch (kind)
        {
            case HotspotBehavior.NewsVendor:
            case HotspotBehavior.MissionVendor:
            case HotspotBehavior.Repair:
                return 0.08f;
            case HotspotBehavior.StartShipDealer:
                return 0.05f;
        }
        return 1.0f;
    }

    public void ShowBackground(int kind, float scale)
    {
        switch (kind)
        {
            case HotspotBehavior.Repair:
                CreateBackground(scale, "Interface\\NeuroNet\\Inventory\\repair_bakgrnd.cmp", new Vector(0.0f, 0.0f, -1.1f));
                break;
            case HotspotBehavior.StartShipDealer:
                CreateBackground(scale, "Interface\\NeuroNet\\Inventory\\INV_biginforcard_center.cmp",
                    new Vector(0.0f, -0.086f, -1.288f));
                break;
            case HotspotBehavior.NewsVendor:
            case HotspotBehavior.MissionVendor:
                CreateBackground(scale, "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp", new Vector(0.0f, -0.1f, -1.498f));
                break;
        }
    }

    public virtual void ScaleDone()
    {
        DestroyBackground();
        if (_panelEntry != null)
        {
            Vector lowered;
            switch (_panelEntry.Kind)
            {
                case HotspotBehavior.Repair:
                    lowered = s_repairLowered;
                    break;
                case HotspotBehavior.StartShipDealer:
                    lowered = s_shipDealerLowered;
                    break;
                case HotspotBehavior.NewsVendor:
                    lowered = s_newsLowered;
                    break;
                case HotspotBehavior.MissionVendor:
                    lowered = s_missionsLowered;
                    break;
                default:
                    return;
            }
            ((IButtonMover)this).Begin(AnimationTime);
            _panelEntry.Lowered = false;
            ((IButtonMover)this).Add(_panelEntry.Button, lowered, _panelEntry.Offset);
            _panelEntry.Disabled = false;
            _panelEntry.Button!.Active = true;
            return;
        }

        foreach (var entry in _entries)
        {
            if (entry.IsRoom || !entry.Lowered)
            {
                continue;
            }
            switch (entry.Kind)
            {
                case HotspotBehavior.NewsVendor:
                case HotspotBehavior.MissionVendor:
                {
                    NeuroNet.CloseWindow();
                    RoomObject? room = LocationController.GetRoom();
                    if (room != null)
                    {
                        room.ActivateButtons(3, (uint)entry.Kind);
                    }
                    break;
                }
                case HotspotBehavior.Repair:
                {
                    Window3D? window = WindowManager.CreateWindow("NN_Repair", "NN_Repair", null, null);
                    if (window != null)
                    {
                        Vector position = new(0.0f, 0.0f, -1.1f);
                        window.AsControl()!.ShowAt(position);
                    }
                    break;
                }
                case HotspotBehavior.StartShipDealer:
                    SetBaseVisited(VisitFlags.Ships);
                    WindowManager.CreateWindow("NN_ShipTrader", "NN_ShipTrader", null, null);
                    SwapDealerEntries(true);
                    break;
            }
            return;
        }
    }

    public virtual void MoveDone()
    {
        if (_panelEntry != null)
        {
            if (_panelEntry.Kind == HotspotBehavior.StartShipDealer)
            {
                SwapDealerEntries(false);
            }
            _panelEntry = null;
            UpdateRepairEntry(false);
            return;
        }

        DestroyBackground();
        foreach (var entry in _entries)
        {
            if (!entry.IsRoom && entry.Lowered)
            {
                float scale = PanelScale(entry.Kind);
                ShowBackground(entry.Kind, scale);
                ((IButtonScaler)this).Begin(AnimationTime);
                ((IButtonScaler)this).Add(PanelBackground, scale, 1.0f);
                entry.Disabled = true;
                entry.Button!.Active = false;
                return;
            }
        }
    }

    internal void OpenEntry(NavBarEntry? entry)
    {
        RepairPending = false;
        RoomObject? room = LocationController.GetRoom();
        if (entry!.Target != null && entry.Target.Behavior == HotspotBehavior.VirtualRoom)
        {
            SelectEntry(entry);
            return;
        }
        if (entry.Location != 0 && entry.Location == LocationController.Instance.CurrentRoom)
        {
            if (VirtualRoom.Length == 0)
            {
                return;
            }
            VirtualRoom = "";
            SelectEntry(entry);
            return;
        }
        if (entry.IsRoom && entry.Location != 0 && entry.Target != null)
        {
            VirtualRoom = "";
            if (entry.Target.SetVirtualRoom != null)
            {
                VirtualRoom = entry.Target.SetVirtualRoom;
                DeskPending = true;
                DeskRoom = LocationController.Instance.CurrentRoom;
            }
            room!.ActivateButtons(3, entry.Location);
            CloseVendors();
            return;
        }

        switch (entry.Kind)
        {
            case HotspotBehavior.Repair:
            {
                if (entry.Lowered)
                {
                    CloseVendor("NN_Repair");
                    OpenPanel(entry);
                    return;
                }

                NeuroNet.CloseWindow();
                uint equipment = RoomId("Equipment");
                if (VirtualRoom.Length == 0 && equipment != 0)
                {
                    if (LocationController.Instance.CurrentRoom == equipment)
                    {
                        LowerEntry(entry);
                        return;
                    }
                    foreach (var other in _entries)
                    {
                        if (other.IsRoom && other.Location == equipment)
                        {
                            OpenEntry(other);
                            RepairPending = true;
                            break;
                        }
                    }
                    if (RepairPending)
                    {
                        return;
                    }
                    foreach (var other in _entries)
                    {
                        if (other.IsRoom && other.Target!.SetVirtualRoom != null
                            && string.CompareOrdinal("Equipment", other.Target.SetVirtualRoom) == 0)
                        {
                            ButtonWaitTime = TabWaitTime;
                            OpenEntry(other);
                            RepairPending = true;
                            return;
                        }
                    }
                    return;
                }
                if (string.Equals(VirtualRoom, "Equipment", StringComparison.OrdinalIgnoreCase))
                {
                    LowerEntry(entry);
                    return;
                }
                foreach (var other in _entries)
                {
                    if (other.IsRoom && other.Target!.RoomSwitch != null
                        && string.CompareOrdinal("Equipment", other.Target.RoomSwitch) == 0)
                    {
                        SelectEntry(other);
                        RepairPending = true;
                        break;
                    }
                }
                if (RepairPending)
                {
                    return;
                }
                foreach (var other in _entries)
                {
                    if (other.IsRoom && other.Target!.SetVirtualRoom != null
                        && string.CompareOrdinal("Equipment", other.Target.SetVirtualRoom) == 0)
                    {
                        ButtonWaitTime = TabWaitTime;
                        OpenEntry(other);
                        RepairPending = true;
                        return;
                    }
                }
                return;
            }
            case HotspotBehavior.Launch:
            {
                if (!CanLaunch() || Player.GetShipArchetype() == 0)
                {
                    return;
                }
                ShipObject? ship = ShipObject.GetPlayer();
                if (ship != null)
                {
                    ship.Launch();
                }
                else
                {
                    BaseSupport.EndInSpaceflight();
                }
                Close();
                return;
            }
            case HotspotBehavior.StartDealer:
                SetBaseVisited(VisitFlags.Commodities);
                NeuroNetInventory.OpenDealer(NeuroNetInventory.DealerCommodities, 0);
                return;
            case HotspotBehavior.StartShipDealer:
                if (!entry.Lowered)
                {
                    LowerEntry(entry);
                    return;
                }
                CloseVendor("NN_ShipTrader");
                OpenPanel(entry);
                return;
            case HotspotBehavior.StartEquipDealer:
                SetBaseVisited(VisitFlags.Equipment);
                NeuroNetInventory.OpenDealer(NeuroNetInventory.DealerEquipment, 0);
                return;
            case HotspotBehavior.MissionVendor:
                if (!entry.Lowered)
                {
                    CloseVendors();
                    ReopenPanel();
                    LowerEntry(entry);
                    return;
                }
                CloseVendor("NN_MissionVendor");
                OpenPanel(entry);
                return;
            case HotspotBehavior.NewsVendor:
                if (!entry.Lowered)
                {
                    CloseVendors();
                    ReopenPanel();
                    LowerEntry(entry);
                    return;
                }
                CloseVendor("NN_News");
                OpenPanel(entry);
                return;
            case HotspotBehavior.FrontDesk:
            case HotspotBehavior.MoveRight:
            case HotspotBehavior.MoveLeft:
                return;
            default:
                if (IsWindowShown("NN_Inventory"))
                {
                    KeyMap.SendEvent(UserCommand.InventoryClose, false);
                }
                room!.ActivateButtons(3, entry.Location);
                return;
        }
    }

    internal void MoveToEntry(NavBarEntry? from, NavBarEntry? destination)
    {
        Liberty.Client.Screens.ToolTip.HideWindow();
        _chosen = destination;
        if (destination!.Target != null)
        {
            string number = string.Create(CultureInfo.InvariantCulture, $"{destination.Target.StateRead},");
            for (int transitionIndex = 0; transitionIndex < 4 && from?.Target != null; transitionIndex++)
            {
                string? transition = from.Target.StateTransitions[transitionIndex];
                if (transition != null && transition.StartsWith(number, global::System.StringComparison.Ordinal))
                {
                    PlayScript(transition.Substring(number.Length), false, false);
                    return;
                }
            }

            RoomObject room = LocationController.Instance.GetCurrentRoom()!;
            switch (destination.Target.Behavior)
            {
                case HotspotBehavior.StartEquipDealer:
                    NeuroNet.CloseWindow();
                    CloseVendors();
                    room.SkippableMove = true;
                    if (room.MoveCamera("Camera_Track_1", aborted => CameraDone(this, aborted)))
                    {
                        Mouse.SetEnabled(false);
                        SwapDealerEntries(true);
                        ReturnToFrontDesk = true;
                        return;
                    }
                    SwapDealerEntries(true);
                    ReturnToFrontDesk = true;
                    break;
                case HotspotBehavior.StartDealer:
                case HotspotBehavior.StartShipDealer:
                {
                    if (destination.Target.Behavior != HotspotBehavior.StartShipDealer)
                    {
                        NeuroNet.CloseWindow();
                    }
                    string camera = "Camera_Wide";
                    if (VirtualRoom.Length != 0 && destination.Target.Behavior == HotspotBehavior.StartDealer)
                    {
                        camera = "Camera_Trader_Wide";
                    }
                    room.SkippableMove = true;
                    if (room.MoveCamera(camera, aborted => CameraDone(this, aborted)))
                    {
                        Mouse.SetEnabled(false);
                        ReturnToFrontDesk = true;
                        if (destination.Target.Behavior == HotspotBehavior.StartShipDealer)
                        {
                            return;
                        }
                        SwapDealerEntries(true);
                        return;
                    }
                    break;
                }
                case HotspotBehavior.FrontDesk:
                {
                    string camera = "Camera_0";
                    if (VirtualRoom.Length != 0)
                    {
                        if (string.Equals(VirtualRoom, "Trader", StringComparison.OrdinalIgnoreCase))
                        {
                            camera = "Camera_Trader_Desk";
                        }
                        else if (string.Equals(VirtualRoom, "Equipment", StringComparison.OrdinalIgnoreCase))
                        {
                            camera = "Camera_Equip_Desk";
                        }
                        else if (string.Equals(VirtualRoom, "ShipDealer", StringComparison.OrdinalIgnoreCase))
                        {
                            camera = "Camera_Ship_Desk";
                        }
                    }
                    if (IsWindowShown("NN_Dealer") && IsWindowShown("NN_Inventory"))
                    {
                        KeyMap.SendEvent(UserCommand.InventoryClose, false);
                    }
                    CloseVendor("NN_ShipTrader");
                    room.SkippableMove = true;
                    room.StopCamera();
                    if (room.MoveCamera(camera, aborted => CameraDone(this, aborted)))
                    {
                        Mouse.SetEnabled(false);
                        SwapDealerEntries(false);
                        ReturnToFrontDesk = false;
                        return;
                    }
                    break;
                }
                case HotspotBehavior.MoveRight:
                case HotspotBehavior.MoveLeft:
                    room.SkippableMove = false;
                    if (room.NextCameraTrack(false, aborted => CameraDone(this, aborted), true))
                    {
                        return;
                    }
                    break;
            }
        }
        OpenEntry(_chosen);
    }

    public void SwapDealerEntries(bool vendor)
    {
        NavBarEntry? frontDesk = null;
        NavBarEntry? dealer = null;
        foreach (var entry in _entries)
        {
            if (entry.IsRoom)
            {
                continue;
            }
            if (entry.Kind == HotspotBehavior.FrontDesk)
            {
                frontDesk = entry;
            }
            else if (entry.Kind == HotspotBehavior.StartDealer || entry.Kind == HotspotBehavior.StartShipDealer
                || entry.Kind == HotspotBehavior.StartEquipDealer)
            {
                dealer = entry;
            }
        }
        if (frontDesk == null || dealer == null)
        {
            return;
        }

        if (vendor)
        {
            if (dealer.Lowered)
            {
                dealer.Lowered = false;
                dealer.Button!.SetModelOffset(dealer.Offset);
            }
            frontDesk.Disabled = false;
            frontDesk.Button!.Active = true;
            frontDesk.Button.SetModelOffset(dealer.Button!.Offset);
            dealer.Disabled = true;
            dealer.Button.Active = false;
        }
        else
        {
            dealer.Disabled = false;
            dealer.Button!.Active = true;
            dealer.Button.SetModelOffset(frontDesk.Button!.Offset);
            frontDesk.Disabled = true;
            frontDesk.Button.Active = false;
        }
    }

    public void PlayScript(string? script, bool fadeOut, bool letterbox)
    {
        if (ScriptPlaying)
        {
            return;
        }
        ScriptPlaying = true;
        RoomObject? room = LocationController.Instance.GetCurrentRoom();
        ScriptSequence sequence = ScriptSequenceController.Instance.Create(room, false)!;
        sequence.AddScript(script);
        sequence.SetBindingMethod(0);
        sequence.UseLetterbox(letterbox);
        sequence.FadeOut = fadeOut;
        sequence.SetPlaceEntities(true);
        sequence.SetRestoreCamera(false);
        sequence.SetCameraPriority(1);
        sequence.SetCallback(aborted => CameraDone(this, aborted));
        sequence.Start();
        Mouse.SetEnabled(false);
    }

    public bool OpenDealer(string? dealer, CharacterObject? character)
    {
        if (string.Equals(VirtualRoom, dealer, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        foreach (var entry in _entries)
        {
            if (entry.IsRoom && entry.Target != null && entry.Target.RoomSwitch != null
                && string.CompareOrdinal(dealer, entry.Target.RoomSwitch) == 0)
            {
                DealerCharacter = character;
                DealerClickPending = true;
                Choose(entry);
                return true;
            }
        }
        return false;
    }

    public bool OpenDealerEntry(CharacterObject? character, int kind)
    {
        if (DealerClickPending)
        {
            return false;
        }
        if (IsWindowShown("NN_Dealer"))
        {
            return true;
        }
        if (kind == CharacterObject.VendorEquipmentDealer && OpenDealer("Equipment", character))
        {
            return true;
        }
        if (kind == CharacterObject.VendorTrader && OpenDealer("Trader", character))
        {
            return true;
        }
        if (kind == CharacterObject.VendorShipDealer && OpenDealer("ShipDealer", character))
        {
            return true;
        }
        return false;
    }

    public void ReopenPanel()
    {
        foreach (var entry in _entries)
        {
            if (!entry.IsRoom && entry.Lowered)
            {
                switch (entry.Kind)
                {
                    case HotspotBehavior.NewsVendor:
                    case HotspotBehavior.MissionVendor:
                    case HotspotBehavior.StartShipDealer:
                    case HotspotBehavior.Repair:
                        OpenPanel(entry);
                        break;
                }
                return;
            }
        }
    }

    public void CreateBackground(float scale, string? file, in Vector position)
    {
        DestroyBackground();
        PanelBackground = CreateStatic("ScaledBackground", file, position, null, new Vector(0.0f, 0.0f, 0.0f), false, false,
            false, true, false, false, 0);
        int instance = PanelBackground!.Object.GetInstance();
        Transform transform = Transform.Identity;
        transform.Translation = EngineHost.Engine.GetTransform(instance).Translation;
        transform.Orientation.Scale(scale);
        EngineHost.Engine.SetTransform(instance, transform);
        EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
    }
}
