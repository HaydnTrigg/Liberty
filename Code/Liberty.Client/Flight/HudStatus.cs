using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Files.Text;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class HudStatus : HudTargetBase, IButtonScaler, IHudItem
{
    public bool GroupsPending;

    public int FireAllGroup;

    public WindowControl?[] NameTexts = new WindowControl?[10];

    public WindowControl?[] NumberTexts = new WindowControl?[10];

    public WindowControl?[] AmmoTexts = new WindowControl?[10];

    public WindowControl? CloseButton;

    public float SecondsSinceRefresh;

    public List<WeaponEntry> Weapons = [];

    public WindowControl? MinimizedFrame;

    public bool WeaponListShown;

    public bool RowsShowWeaponList;

    public WindowControl? RepairButton;

    public WindowControl? RepairCountText;

    public WindowControl? BatteryButton;

    public WindowControl? BatteryCountText;

    public bool TurretView;

    public bool RearView;

    public WindowControl? ModeText;

    public WindowControl? CancelText;

    public WindowControl? WeaponScroll;

    public uint FirstWeapon;

    public bool InterfaceStatePending;

    public bool ModeTextShown;

    public WString TradeLaneName = new();

    public WindowControl? LootButton;

    public List<HardpointGroup> HardpointGroups = [];

    public ButtonScalerState ButtonScalerState { get; } = new();

    private static readonly int[] s_keyEvents = new int[]
    {
        UserCommand.Status, UserCommand.LaunchMissiles, UserCommand.LaunchTorpedos, UserCommand.LaunchCruiseDisruptors, UserCommand.LaunchMines,
        UserCommand.LaunchCountermeasures, UserCommand.Afterburn, UserCommand.AfterburnOn, UserCommand.AfterburnOff, UserCommand.ToggleAutoLevel,
        UserCommand.ToggleAutoAvoidance, UserCommand.SwitchToPlayerShip, UserCommand.SwitchToWeaponList,
        UserCommand.FireWeapon1, UserCommand.FireWeapon2, UserCommand.FireWeapon3, UserCommand.FireWeapon4, UserCommand.FireWeapon5,
        UserCommand.FireWeapon6, UserCommand.FireWeapon7, UserCommand.FireWeapon8, UserCommand.FireWeapon9, UserCommand.FireWeapon10,
        UserCommand.ToggleWeapon1, UserCommand.ToggleWeapon2, UserCommand.ToggleWeapon3, UserCommand.ToggleWeapon4, UserCommand.ToggleWeapon5,
        UserCommand.ToggleWeapon6, UserCommand.ToggleWeapon7, UserCommand.ToggleWeapon8, UserCommand.ToggleWeapon9, UserCommand.ToggleWeapon10,
        UserCommand.FireWeaponGroup1, UserCommand.FireWeaponGroup2, UserCommand.FireWeaponGroup3, UserCommand.FireWeaponGroup4,
        UserCommand.FireWeaponGroup5, UserCommand.FireWeaponGroup6,
        UserCommand.AssignWeaponGroup1, UserCommand.AssignWeaponGroup2, UserCommand.AssignWeaponGroup3, UserCommand.AssignWeaponGroup4,
        UserCommand.AssignWeaponGroup5, UserCommand.AssignWeaponGroup6,
        UserCommand.WeaponGroup1, UserCommand.WeaponGroup2, UserCommand.WeaponGroup3, UserCommand.WeaponGroup4, UserCommand.WeaponGroup5,
        UserCommand.WeaponGroup6,
        UserCommand.RepairHealth, UserCommand.RepairShield, UserCommand.Cancel,
        UserCommand.RemappableLeft, UserCommand.RemappableRight, UserCommand.RemappableUp, UserCommand.RemappableDown, UserCommand.CollectLoot
    };

    public HudStatus()
    {
        Instance = this;
        OpenPosition = new Vector(0.295f, -0.367f, 0.0f);
        WeaponListShown = true;
        RowsShowWeaponList = true;
        Setup(null, 0);
        Name = "HUD_Status";
        ViewCenter = new Vector(0.418f, -0.29f, -1.0f);
        Type = "HUD_Status";
        ViewHalfWidth = 0.11f;
        ViewHalfHeight = 0.11f;
        GroupsPending = true;
        FireAllGroup = 0;
        SecondsSinceRefresh = RefreshInterval;
        TurretView = false;
        RearView = false;
        FirstWeapon = 0;

        foreach (int @event in s_keyEvents)
        {
            ((Event.IHandler)this).Add(@event);
        }

        ModeTextShown = false;
        InterfaceStatePending = true;
    }

    protected override void Destruct()
    {
        Instance = null;
        TradeLaneName.Delete();
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        FrameWindow = CreateStatic("StatusBackground", "Interface\\hud\\HUD_shipinfo.cmp",
            new Vector(0.3387f, -0.243f, -0.91f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false,
            0);
        MinimizedFrame = CreateStatic("StatusMinimizedFrame", "Interface\\hud\\HUD_shipinfo_min.cmp",
            new Vector(0.4101f, -0.37f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false,
            0);
        Size = new WindowSize(0.105f, 0.02f, 0.0f);
        MouseAreaOffset = new Vector(0.4f, -0.371f, 0.0f);
        OpenButton = CreateButtonControl("HudStatusOpen", "interface\\hud\\hud_ShipInfo_button.3db", null,
            "ui_window_open", null, OpenPosition, null, new Vector(0.02f, 0.02f, 0.0f), false, false, 0x3FF,
            0, 0);
        OpenButton!.SetRotate(true);

        string name;
        for (int row = 0; row < 10; row++)
        {
            float y = -0.199f - row * 0.018f;
            name = $"WeaponNumberText{row}";
            NumberTexts[row] = CreateText(name, "HudSmall", new Vector(0.27f, y, 0.0f), null, 0.02f, 0.018f - 0.001f, 0x515 + row, 1, 0, true);
            NumberTexts[row]!.SetClickable(true);
            name = $"WeaponText{row}";
            NameTexts[row] = CreateText(name, "HudSmall", new Vector(0.288f, y, 0.0f), null, 0.165f, 0.018f - 0.001f, 0,
                0, 0, true);
            NameTexts[row]!.SetClickable(true);
            name = $"AmmoText{row}";
            AmmoTexts[row] = CreateText(name, "HudSmall", new Vector(0.458f, y, 0.0f), null, 0.04f, 0.017f, 0x514, 0,
                0, true);
            AmmoTexts[row]!.SetClickable(true);
            NumberTexts[row]!.Hide();
            NameTexts[row]!.Hide();
            AmmoTexts[row]!.Hide();
        }

        CloseButton = CreateButtonControl("StatusCloseButton", "interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(0.383f, -0.307f, -0.5f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, (int)ResourceStrings.IdsClose, 0, 0);
        RepairButton = CreateButtonControl("HudRepairButton", "interface\\hud\\HUD_repairactivate.3db", null,
            "ui_item_select", null, new Vector(0.341f, -0.371f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, 0x43E, 0, UserCommand.RepairHealth);
        RepairCountText = CreateText("RepairCountText", "HudSmall", new Vector(0.347f, -0.359f, 0.0f), null, 0.034f, 0.03f,
            0, 1, 0x4B2, true);
        RepairCountText!.ReplaceText("123");
        BatteryButton = CreateButtonControl("UseBatteryButton", "interface\\hud\\HUD_shieldgaugeicon.3db", null,
            "ui_item_select", null, new Vector(0.397f, -0.371f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, 0x4B5, 0, UserCommand.RepairShield);
        BatteryCountText = CreateText("BatteryCountText", "HudSmall", new Vector(0.404f, -0.359f, 0.0f), null, 0.034f, 0.03f,
            0, 1, 0x4B3, true);
        BatteryCountText!.ReplaceText("123");
        WeaponScroll = CreateScroll("WeaponListScroll", new Vector(0.49f, -0.234f, -1.0f), 0.016f, 0.118f, 0, 5, 10, false);
        SetButtons(true);

        ModeText = CreateText("SpecialModeText", "PageHeader", new Vector(-0.513f, -0.29f, 0.0f), null, 1.022f, 0.03f, 0, 1, 0, true);
        CancelText = CreateText("SpecialModeTextCancel", "Normal", new Vector(-0.513f, -0.321f, 0.0f), null, 1.028f, 0.03f,
            0, 1, 0, true);
        ModeText!.Hide();
        CancelText!.Hide();
        ListWeapons();

        LootButton = CreateButtonControl("LootButton", "interface\\HUD\\HUD_loot_bw.3db", null, "ui_select_item",
            null, new Vector(0.21f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, 0x3A2,
            0, UserCommand.CollectLoot);
        LootButton!.Hide();
        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        MoveTo(Transform.Translation);
        return SetupOwn(parent);
    }

    public virtual void SetTarget(SpaceObject? @object)
    {
        ItemState.Target.CopyFrom(@object);
        SetObject(@object);
        WeaponGroups.Instance.SetShip(ShownObject.Get());
    }

    public override void SetButtons(bool collapsed)
    {
        if (WeaponListShown)
        {
            for (int row = 0; row < 10; row++)
            {
                NameTexts[row]!.SetShown(!collapsed);
                NumberTexts[row]!.SetShown(!collapsed);
                AmmoTexts[row]!.SetShown(!collapsed);
            }
            WeaponScroll!.SetShown(!collapsed);
        }
        FrameWindow!.SetShown(!collapsed);
        CloseButton!.SetShown(!collapsed);
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
                if (sender == CloseButton)
                {
                    Toggle();
                    return true;
                }

                for (uint row = 0; row < 10; row++)
                {
                    if (sender == NameTexts[row] ||
                        sender == NumberTexts[row] ||
                        sender == AmmoTexts[row])
                    {
                        if (FirstWeapon + row < (uint)Weapons.Count)
                        {
                            ToggleWeapon(Weapons[(int)(FirstWeapon + row)].SubObject);
                            SecondsSinceRefresh = RefreshInterval;
                        }
                        break;
                    }
                }
                break;

            case ControlNotification.ScrollChanged:
                if (!NeuroNet.IsUnavailable() && sender == WeaponScroll)
                {
                    FirstWeapon = (uint)value;
                    SecondsSinceRefresh = RefreshInterval;
                }
                break;
        }
        return base.HandleMessage(message, sender, value);
    }

    public override void Draw()
    {
        if (Space.IsLoading() || Letterbox.IsOn())
        {
            return;
        }

        if ((((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive()) && LootButton != null && LootButton.Visible)
        {
            LootButton.Draw();
        }
        if (((IButtonScaler)this).IsActive())
        {
            FrameWindow!.Draw();
        }
        else
        {
            ColorWeaponRows();
            base.Draw();
        }
    }

    public override void Update()
    {
        if (InterfaceStatePending && ShownObject.Get() != null)
        {
            InterfaceStatePending = false;
            if (Hud.HasInterfaceState(InterfaceState.StatusOpen) != IsOpen)
            {
                Toggle();
            }
        }
        if (Hud.IsShown() != s_lastHudShown)
        {
            ShowModeTexts();
            s_lastHudShown = Hud.IsShown();
        }
        if (Hud.IsMouseSteering() != s_lastHudMouseSteering)
        {
            ShowModeTexts();
            s_lastHudMouseSteering = Hud.IsMouseSteering();
        }

        Ship? ship = Ship.Cast(Space.GetPlayer());
        if (ship != null)
        {
            BehaviorManager? behavior = ship.GetBehaviorInterface();
            if (behavior != null)
            {
                if (!behavior.Port.Steerable && !ship.IsUsingTradelane() && behavior.Port.Kind != 0)
                {
                    ModeText!.ReplaceTextIds(0x63B);
                    ModeText.Show();
                    CancelText!.Hide();
                    ModeTextShown = true;
                    SpaceObject? target = ship.GetTarget();
                    if (target != null)
                    {
                        SimpleObject? simple = SimpleObject.Cast(target.GetCommonObject());
                        if ((simple!.Type & ObjectType.TradelaneRing) != 0 &&
                            HudObjectText.Get(simple, TradeLaneName, 1, false))
                        {
                            CancelText.ReplaceText(TradeLaneName.Value);
                            CancelText.Show();
                        }
                    }
                }
                else if (ModeTextShown || ship.IsUsingTradelane())
                {
                    if (ship.IsUsingTradelane())
                    {
                        CancelText!.ReplaceText(TradeLaneName.Value);
                        CancelText.Show();
                        ModeTextShown = true;
                    }
                    else
                    {
                        ModeTextShown = false;
                        ModeText!.Hide();
                        CancelText!.Hide();
                        ShowModeTexts();
                    }
                }
            }
        }

        base.Update();
        ((IButtonScaler)this).UpdateScales();
        if (((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive())
        {
            OpenButton!.SetShown(!(IsOpen && !((IButtonMover)this).IsActive()));
            return;
        }

        if (WeaponListShown != RowsShowWeaponList)
        {
            RowsShowWeaponList = WeaponListShown;
            SecondsSinceRefresh = RefreshInterval;
            for (int row = 0; row < 10; row++)
            {
                NumberTexts[row]!.SetShown(WeaponListShown);
                NameTexts[row]!.SetShown(WeaponListShown);
                AmmoTexts[row]!.SetShown(WeaponListShown);
            }
            WeaponScroll!.SetShown(WeaponListShown);
        }

        if (GroupsPending && ShownObject.Get() != null)
        {
            GroupsPending = false;
            if (WeaponGroups.Instance.Find(0) == -1)
            {
                WeaponGroups.Instance.Store(0);
                WeaponGroups.Instance.SetCurrent(0);
            }
            else
            {
                WeaponGroups.Instance.Activate(0);
            }
        }

        if (ItemState.Target.Get() != null)
        {
            SecondsSinceRefresh += (float)FrameTiming.GetDelta();
            if (SecondsSinceRefresh > RefreshInterval)
            {
                SecondsSinceRefresh -= RefreshInterval;
                if (!((IButtonMover)this).IsActive() && !((IButtonScaler)this).IsActive())
                {
                    ShowRepairCounts();
                    if (HasLootInRange())
                    {
                        LootButton!.Show();
                    }
                    else
                    {
                        LootButton!.Hide();
                    }
                    if (IsOpen)
                    {
                        ShowWeaponList();
                    }
                }
            }
        }
        OpenButton!.SetShown(!(IsOpen && !((IButtonMover)this).IsActive()));
    }

    public override bool OnMouseButton(WindowEvent? @event)
    {
        if (@event!.Key == KeyMap.KeyButton0)
        {
            Liberty.Client.Screens.ToolTip.HideWindow();
            if (PickedSubObject != SubObjectIds.None && @event.Type == WindowEvent.Pressed)
            {
                ToggleWeapon(PickedSubObject);
            }
        }
        return true;
    }

    public void ToggleWeapon(ushort id)
    {
        Equip? equipment = GetEquipment(id);
        if (equipment == null || LauncherEquip.Cast(equipment) == null)
        {
            return;
        }

        InterfaceSound.PlayOrRestart(InterfaceSound.WeaponSelect);
        ShipKeyCommand command = new();
        command.Event = UserCommand.ActivateItem;
        command.SubTarget = ShipKeyCommand.ActivateToggle;
        command.Target = id;
        Space.HandleKeyCommand(command);

        Ship? ship = Ship.Cast(WatchedObject());
        SimpleObject? simple = null;
        if (ship!.GetTarget() != null)
        {
            simple = SimpleObject.Cast(ship.GetTarget()!.GetCommonObject());
        }
        GunEquip? gun = GunEquip.Cast(equipment);
        if (equipment.IsActive() && gun != null)
        {
            gun.SetTarget(simple, ship.GetSubTarget());
        }
        WeaponGroups.Instance.Store(WeaponGroups.Instance.GetCurrent());
    }

    public void FireKind(EquipType kind)
    {
        ClientGameObject? @object = Space.GetPlayer();
        if (@object == null)
        {
            return;
        }
        EquippedObject? equippedObject = EquippedObject.Cast(@object.Link.CommonObject);
        if (equippedObject == null)
        {
            return;
        }

        global::System.Span<ushort> ids = stackalloc ushort[32];
        int count = 0;
        EquipTraverser traverser = new(kind);
        for (Equip? equipment = equippedObject.EquipManager.Traverse(traverser); equipment != null && count < 32;
             equipment = equippedObject.EquipManager.Traverse(traverser))
        {
            ids[count++] = equipment.GetId();
        }
        if (count != 0)
        {
            @object.FireWeapons(ids, (uint)count, null, (int)Player.ClientId);
        }
    }

    public void FireWeapon(uint index)
    {
        if ((uint)Weapons.Count <= index)
        {
            return;
        }
        ClientGameObject? @object = Space.GetPlayer();
        if (@object == null)
        {
            return;
        }
        ushort id = Weapons[(int)index].SubObject;
        Vector aim = HudTargetableObjects.Current!.GetAim();
        @object.FireWeapons(new global::System.ReadOnlySpan<ushort>(in id), 1, aim, (int)Player.ClientId);
    }

    public void ToggleListedWeapon(uint index)
    {
        if ((uint)Weapons.Count <= index)
        {
            return;
        }
        ToggleWeapon(Weapons[(int)index].SubObject);
        SecondsSinceRefresh = RefreshInterval;
    }

    public void ChooseGroup(int group)
    {
        WeaponGroups.Instance.Store(WeaponGroups.Instance.GetCurrent());
        WeaponGroups.Instance.SetCurrent(group);
        WeaponGroups.Instance.Activate(group);
        FireAllGroup = group;
        SecondsSinceRefresh = RefreshInterval;
    }

    public void StoreGroup(int group)
    {
        WeaponGroups.Instance.Store(group);
    }

    public override bool Handle(int @event)
    {
        if (ClientMain.Server == null)
        {
            return false;
        }
        if (NeuroNet.IsUnavailable())
        {
            if (@event == UserCommand.Afterburn && !KeyMap.GetState()!.Down)
            {
                PlayerControls.SetAfterburner(false);
            }
            return false;
        }
        ClientGameObject? player = Space.GetPlayer();
        if (player == null || ClientShip.Cast(player) == null)
        {
            return false;
        }
        Ship? ship = Ship.Cast(player);
        if (ship == null)
        {
            return false;
        }

        switch (@event)
        {
            case UserCommand.CollectLoot:
                TractorLoot();
                return true;

            case UserCommand.RemappableLeft:
                if (!RearView)
                {
                    KeyMap.SendEvent(TurretView ? UserCommand.LookRotateCameraLeft : UserCommand.YRotate, true);
                }
                return true;
            case UserCommand.RemappableRight:
                if (!RearView)
                {
                    KeyMap.SendEvent(TurretView ? UserCommand.LookRotateCameraRight : UserCommand.YUnrotate, true);
                }
                return true;
            case UserCommand.RemappableUp:
                if (!RearView)
                {
                    KeyMap.SendEvent(TurretView ? UserCommand.LookRotateCameraUp : UserCommand.XRotate, true);
                }
                return true;
            case UserCommand.RemappableDown:
                if (!RearView)
                {
                    KeyMap.SendEvent(TurretView ? UserCommand.LookRotateCameraDown : UserCommand.XUnrotate, true);
                }
                return true;

            case UserCommand.MinimizeHud:
            case UserCommand.Status:
                Toggle();
                return true;

            case UserCommand.LaunchMissiles:
                FireSeeking(0);
                return true;
            case UserCommand.LaunchTorpedos:
                FireSeeking(1);
                return true;
            case UserCommand.LaunchCruiseDisruptors:
                FireSeeking(2);
                return true;
            case UserCommand.LaunchMines:
                FireKind(EquipType.MineDropper);
                return true;
            case UserCommand.LaunchCountermeasures:
                FireKind(EquipType.CountermeasureDropper);
                return true;

            case UserCommand.Afterburn:
                KeyMap.SendEvent(KeyMap.GetState()!.Down ? UserCommand.AfterburnOn : UserCommand.AfterburnOff, false);
                return true;
            case UserCommand.AfterburnOn:
                PlayerControls.SetAfterburner(true);
                return true;
            case UserCommand.AfterburnOff:
                PlayerControls.SetAfterburner(false);
                return true;
            case UserCommand.ToggleAutoLevel:
                s_autoLevel = !s_autoLevel;
                PlayerControls.SetAutoLevel(s_autoLevel);
                return true;
            case UserCommand.ToggleAutoAvoidance:
                s_autoAvoidance = !s_autoAvoidance;
                PlayerControls.SetAutoAvoidance(s_autoAvoidance);
                return true;

            case UserCommand.SwitchToPlayerShip:
                if (!IsOpen)
                {
                    Toggle();
                }
                WeaponListShown = false;
                Hud.SetInterfaceStateBits(InterfaceState.WeaponList, false);
                return true;
            case UserCommand.SwitchToWeaponList:
                if (!IsOpen)
                {
                    Toggle();
                }
                WeaponListShown = true;
                Hud.SetInterfaceStateBits(InterfaceState.WeaponList, true);
                return true;

            case UserCommand.FireWeapon1:
            case UserCommand.FireWeapon2:
            case UserCommand.FireWeapon3:
            case UserCommand.FireWeapon4:
            case UserCommand.FireWeapon5:
            case UserCommand.FireWeapon6:
            case UserCommand.FireWeapon7:
            case UserCommand.FireWeapon8:
            case UserCommand.FireWeapon9:
            case UserCommand.FireWeapon10:
                FireWeapon((uint)(@event - UserCommand.FireWeapon1));
                return true;

            case UserCommand.ToggleWeapon1:
            case UserCommand.ToggleWeapon2:
            case UserCommand.ToggleWeapon3:
            case UserCommand.ToggleWeapon4:
            case UserCommand.ToggleWeapon5:
            case UserCommand.ToggleWeapon6:
            case UserCommand.ToggleWeapon7:
            case UserCommand.ToggleWeapon8:
            case UserCommand.ToggleWeapon9:
            case UserCommand.ToggleWeapon10:
                ToggleListedWeapon((uint)(@event - UserCommand.ToggleWeapon1));
                return true;

            case UserCommand.WeaponGroup1:
            case UserCommand.WeaponGroup2:
            case UserCommand.WeaponGroup3:
            case UserCommand.WeaponGroup4:
            case UserCommand.WeaponGroup5:
            case UserCommand.WeaponGroup6:
                ChooseGroup(@event - UserCommand.WeaponGroup1);
                return true;

            case UserCommand.FireWeaponGroup1:
            case UserCommand.FireWeaponGroup2:
            case UserCommand.FireWeaponGroup3:
            case UserCommand.FireWeaponGroup4:
            case UserCommand.FireWeaponGroup5:
            case UserCommand.FireWeaponGroup6:
                FireGroup(@event - UserCommand.FireWeaponGroup1);
                return true;

            case UserCommand.AssignWeaponGroup1:
            case UserCommand.AssignWeaponGroup2:
            case UserCommand.AssignWeaponGroup3:
            case UserCommand.AssignWeaponGroup4:
            case UserCommand.AssignWeaponGroup5:
            case UserCommand.AssignWeaponGroup6:
                StoreGroup(@event - UserCommand.AssignWeaponGroup1);
                return true;

            case UserCommand.RepairHealth:
            {
                EquipmentItem? nanobots = Player.FindCargo(RepairItems.NanobotsId);
                if (nanobots != null && ship.GetRelativeHealth() != 1.0f)
                {
                    player.UseItem(nanobots.GetId(), (uint)nanobots.GetCount(), (int)Player.ClientId);
                    InterfaceSound.PlayOrRestart(InterfaceSound.UseNanobotsSuccess);
                }
                else
                {
                    InterfaceSound.PlayOrRestart(InterfaceSound.UseNanobotsFailure);
                }
                return true;
            }

            case UserCommand.RepairShield:
            {
                EquipmentItem? batteries = Player.FindCargo(RepairItems.BatteriesId);
                Equip? shield = null;
                if (batteries != null)
                {
                    EquipTraverser traverser = new(EquipType.Shield);
                    for (shield = ship.EquipManager.Traverse(traverser); shield != null;
                         shield = ship.EquipManager.Traverse(traverser))
                    {
                        if (shield.GetRelativeHealth() < 1.0f && shield.GetMaxHitPoints() > 0.0f)
                        {
                            break;
                        }
                    }
                }
                if (shield != null)
                {
                    player.UseItem(batteries!.GetId(), (uint)batteries.GetCount(), (int)Player.ClientId);
                    InterfaceSound.PlayOrRestart(InterfaceSound.UseShieldBatterySuccess);
                }
                else
                {
                    InterfaceSound.PlayOrRestart(InterfaceSound.UseShieldBatteryFailure);
                }
                return true;
            }

            default:
                return false;
        }
    }

    public void ShowModeTexts()
    {
        bool tradelane = false;
        bool formation = false;
        Ship? ship = Ship.Cast(Space.GetPlayer());
        if (ship != null)
        {
            if (ship.IsUsingTradelane())
            {
                tradelane = true;
            }
            BehaviorManager? behavior = ship.GetBehaviorInterface();
            if (behavior != null && behavior.CurrentBehavior == BehaviorTypes.Formation)
            {
                formation = true;
            }
        }

        bool hideModeText;
        bool hideCancelText;
        if (!TurretView && (Hud.IsShown() || formation) && !tradelane)
        {
            hideCancelText = true;
            hideModeText = !RearView && (!Hud.IsMouseSteering() || formation);
        }
        else
        {
            hideCancelText = false;
            hideModeText = false;
        }
        ModeText!.SetShown(!hideModeText);
        CancelText!.SetShown(!hideCancelText);
        if (hideModeText)
        {
            return;
        }

        if (TurretView)
        {
            ModeText.ReplaceTextIds(Hud.IsShown() ? 0x615u : 0x633u);
        }
        else if (RearView)
        {
            ModeText.ReplaceTextIds(0x62B);
        }
        else if (tradelane)
        {
            ModeText.Hide();
        }
        else
        {
            ModeText.ReplaceTextIds(0x62C);
        }
        if (tradelane)
        {
            return;
        }

        string format = "";
        ResourceStrings.Load(0x62D, ref format, NeuroNet.BufferSize);
        string key = "???";
        int command;
        if (TurretView)
        {
            command = UserCommand.AutoTurret;
        }
        else if (!Hud.IsShown())
        {
            command = UserCommand.TurnShip;
        }
        else
        {
            command = UserCommand.Cancel;
        }
        KeyBinding binding = new();
        if (KeyMap.FindBinding(command, binding))
        {
            KeyMap.GetKeyName(binding, ref key, 256);
        }
        string text = Liberty.Game.ResourceFormat.FormatWide(format, key);
        CancelText.ReplaceText(text);
    }

    public void FireGroup(int group)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
        {
            return;
        }
        Vector aim = HudTargetableObjects.Current!.GetAim();
        if (group == FireAllGroup)
        {
            player.FireWeapons(default, 0, aim, (int)Player.ClientId);
        }
        else
        {
            global::System.Span<ushort> ids = stackalloc ushort[16];
            int count = WeaponGroups.Instance.GetWeapons(group, ids, 16);
            if (count > 0)
            {
                player.FireWeapons(ids, (uint)count, aim, (int)Player.ClientId);
            }
        }
    }

    public override void Toggle()
    {
        if (((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive())
        {
            return;
        }
        if (!IsOpen)
        {
            ((IButtonMover)this).Begin(WindowMoveTime);
            ((IButtonMover)this).Add(OpenButton, OpenPosition, new Vector(0.371f, -0.27f, 0.0f));
            ((IButtonMover)this).Add(MinimizedFrame, new Vector(0.4101f, -0.37f, -1.0f), new Vector(0.4101f, -0.4f, -1.0f));
            ((IButtonMover)this).Add(RepairButton, new Vector(0.341f, -0.371f, 0.0f), new Vector(0.341f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(RepairCountText, new Vector(0.347f, -0.359f, 0.0f), new Vector(0.347f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(BatteryButton, new Vector(0.397f, -0.371f, 0.0f), new Vector(0.397f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(BatteryCountText, new Vector(0.404f, -0.359f, 0.0f), new Vector(0.404f, -0.4f, 0.0f));
            SecondsSinceRefresh = RefreshInterval;
        }
        else
        {
            SetButtons(true);
            ((IButtonScaler)this).Begin(WindowMoveTime);
            ((IButtonScaler)this).Add(FrameWindow, 1.0f, 0.1f);
            for (int row = 0; row < 10; row++)
            {
                NumberTexts[row]!.Hide();
                NameTexts[row]!.Hide();
                AmmoTexts[row]!.Hide();
            }
            WeaponScroll!.Hide();
        }
    }

    public override void MoveDone()
    {
        SecondsSinceRefresh = RefreshInterval;
        if (!IsOpen)
        {
            SetButtons(true);
            OpenButton!.Hide();
            MinimizedFrame!.Hide();
            ((IButtonScaler)this).Begin(WindowMoveTime);
            ((IButtonScaler)this).Add(FrameWindow, 0.1f, 1.0f);
            ((IButtonScaler)this).UpdateScales();
        }
        else
        {
            IsOpen = false;
            Hud.SetInterfaceStateBits(InterfaceState.StatusOpen, false);
            Size = new Vector(0.105f, 0.02f, 0.0f);
            MouseAreaOffset = new Vector(0.4f, -0.371f, 0.0f);
        }
    }

    public virtual void ScaleDone()
    {
        if (!IsOpen)
        {
            IsOpen = true;
            Hud.SetInterfaceStateBits(InterfaceState.StatusOpen, true);
            SetButtons(false);
            SetControlOffset(RepairButton, new Vector(0.3f, -0.171f, 0.0f));
            SetControlOffset(RepairCountText, new Vector(0.306f, -0.16f, 0.0f));
            SetControlOffset(BatteryButton, new Vector(0.357f, -0.171f, 0.0f));
            SetControlOffset(BatteryCountText, new Vector(0.365f, -0.16f, 0.0f));
            if (WeaponListShown)
            {
                for (int row = 0; row < 10; row++)
                {
                    NumberTexts[row]!.Show();
                    NameTexts[row]!.Show();
                    AmmoTexts[row]!.Show();
                }
                WeaponScroll!.Show();
            }
            MinimizedFrame!.Hide();
            Size = new Vector(0.131f, 0.117f, 0.0f);
            MouseAreaOffset = new Vector(0.376f, -0.267f, 0.0f);
        }
        else
        {
            MinimizedFrame!.Show();
            ((IButtonMover)this).Begin(WindowMoveTime);
            ((IButtonMover)this).Add(OpenButton, new Vector(0.371f, -0.27f, 0.0f), OpenPosition);
            SetControlOffset(RepairButton, new Vector(0.341f, -0.4f, 0.0f));
            SetControlOffset(RepairCountText, new Vector(0.347f, -0.4f, 0.0f));
            SetControlOffset(BatteryButton, new Vector(0.397f, -0.4f, 0.0f));
            SetControlOffset(BatteryCountText, new Vector(0.404f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(RepairButton, new Vector(0.341f, -0.4f, 0.0f), new Vector(0.341f, -0.371f, 0.0f));
            ((IButtonMover)this).Add(RepairCountText, new Vector(0.347f, -0.4f, 0.0f), new Vector(0.347f, -0.359f, 0.0f));
            ((IButtonMover)this).Add(BatteryButton, new Vector(0.397f, -0.4f, 0.0f), new Vector(0.397f, -0.371f, 0.0f));
            ((IButtonMover)this).Add(BatteryCountText, new Vector(0.404f, -0.4f, 0.0f), new Vector(0.404f, -0.359f, 0.0f));
            ((IButtonMover)this).Add(MinimizedFrame, new Vector(0.4101f, -0.4f, -1.0f), new Vector(0.4101f, -0.37f, -1.0f));
            SecondsSinceRefresh = RefreshInterval;
        }
    }

    public void FireSeeking(int kind)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
        {
            return;
        }
        Ship? ship = Ship.Cast(player.Link.CommonObject);
        if (ship == null)
        {
            return;
        }

        int count = 0;
        global::System.Span<ushort> weapons = stackalloc ushort[32];
        EquipTraverser traverser = new(EquipType.Gun);
        for (GunEquip? gun = GunEquip.Cast(ship.EquipManager.Traverse(traverser)); gun != null && count < 32;
             gun = GunEquip.Cast(ship.EquipManager.Traverse(traverser)))
        {
            if (gun.MunitionArchetype()!.Seeker == Archetype.Munition.SeekerType.None)
            {
                continue;
            }

            bool torpedo = false;
            bool disruptor = false;
            if (gun.MunitionArchetype()!.CruiseDisruptor)
            {
                disruptor = true;
            }
            else
            {
                CacheString hardpoint = gun.GetParentHardpointName();
                Archetype.Ship? archetype = ship.ShipArchetype();
                foreach (Archetype.Ship.HardpointsOfType hardpointType in archetype!.HardpointTypes)
                {
                    foreach (CacheString name in hardpointType.Hardpoints)
                    {
                        if (string.Equals(name, hardpoint, StringComparison.OrdinalIgnoreCase))
                        {
                            HardpointType type = hardpointType.Type;
                            if (type == HardpointType.Torpedo || type == HardpointType.TorpedoSpecial1 || type == HardpointType.TorpedoSpecial2)
                            {
                                torpedo = true;
                            }
                        }
                    }
                }
            }

            bool fire = false;
            switch (kind)
            {
                case 0:
                    fire = !torpedo && !disruptor;
                    break;
                case 1:
                    fire = torpedo;
                    break;
                case 2:
                    fire = disruptor;
                    break;
            }
            if (fire)
            {
                weapons[count++] = gun.GetId();
            }
        }

        if (count != 0)
        {
            Vector aim = HudTargetableObjects.Current!.GetAim();
            player.FireWeapons(weapons, (uint)count, aim, (int)Player.ClientId);
        }
    }

    public int FindWeaponGroup(string? hardpoint)
    {
        foreach (HardpointGroup known in HardpointGroups)
        {
            if (string.CompareOrdinal(known.Hardpoint, hardpoint) == 0)
            {
                return known.Group;
            }
        }

        if (hardpoint == null)
        {
            return 0;
        }
        uint archetypeId = Player.GetShipArchetype();
        if (archetypeId == 0)
        {
            return 0;
        }
        Archetype.Ship? ship = Archetype.GetShip(archetypeId);
        if (ship == null)
        {
            return 0;
        }

        List<HardpointType> types = [];
        foreach (Archetype.Ship.HardpointsOfType hardpointType in ship.HardpointTypes)
        {
            foreach (CacheString name in hardpointType.Hardpoints)
            {
                if (string.Equals(hardpoint, name, StringComparison.OrdinalIgnoreCase))
                {
                    types.Add(hardpointType.Type);
                }
            }
        }
        if (types.Count == 0)
        {
            return 0;
        }

        int group = 0;
        int highestType = 0;
        int count = HardpointTypes.GetCount();
        for (int typeIndex = 0; typeIndex < count; typeIndex++)
        {
            int type = HardpointTypes.Get(typeIndex);
            foreach (HardpointType known in types)
            {
                if (type == (int)known && type > highestType)
                {
                    highestType = type;
                    group = typeIndex;
                }
            }
        }
        HardpointGroups.Add(new HardpointGroup(hardpoint, group));
        return group;
    }

    public void ListWeapons()
    {
        Weapons.Clear();
        List<WeaponEntry> unordered = [];
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
        {
            EquippedObject? ship = EquippedObject.Cast(player.Link.CommonObject);
            if (ship != null)
            {
                EquipTraverser traverser = new(EquipType.Launchers);
                EquipManager equipment = ship.EquipManager;
                for (LauncherEquip? launcher = LauncherEquip.Cast(equipment.Traverse(traverser)); launcher != null;
                     launcher = LauncherEquip.Cast(equipment.Traverse(traverser)))
                {
                    Archetype.Equipment? archetype = launcher.GetArchetype();
                    string? hardpoint = null;
                    EquipmentItem description = new();
                    if (launcher.GetEquipmentItem(description))
                    {
                        hardpoint = description.GetHardpoint().Value;
                    }
                    int group = FindWeaponGroup(hardpoint);
                    unordered.Add(new WeaponEntry(launcher.GetId(), launcher.GetAmmoCount(), archetype!.IdsName,
                        launcher.IsActive(), hardpoint, group));
                }
            }
        }

        int count = unordered.Count;
        List<int> order = [];
        for (int entryIndex = 0; entryIndex < count; entryIndex++)
        {
            order.Add(entryIndex);
        }
        bool sorted;
        do
        {
            sorted = true;
            for (int orderIndex = 0; orderIndex < count - 1; orderIndex++)
            {
                WeaponEntry first = unordered[order[orderIndex]];
                WeaponEntry second = unordered[order[orderIndex + 1]];
                if (first.Group < second.Group || (first.Group == second.Group && AsciiLowerCaseComparer.Instance.Compare(first.Hardpoint, second.Hardpoint) < 0))
                {
                    (order[orderIndex], order[orderIndex + 1]) = (order[orderIndex + 1], order[orderIndex]);
                    sorted = false;
                }
            }
        }
        while (!sorted);

        for (int orderIndex = count - 1; orderIndex >= 0; orderIndex--)
        {
            Weapons.Add(unordered[order[orderIndex]]);
        }
    }

    public void ShowWeaponList()
    {
        ListWeapons();
        int count = Weapons.Count;
        int maxFirstWeapon = count > 10 ? count - 10 : 0;
        if ((int)FirstWeapon > maxFirstWeapon)
        {
            FirstWeapon = (uint)maxFirstWeapon;
        }

        int row = 0;
        for (int weaponIndex = (int)FirstWeapon; weaponIndex < count; weaponIndex++)
        {
            WeaponEntry entry = Weapons[weaponIndex];
            string text = "";
            ResourceStrings.Load(entry.IdsName, ref text, NeuroNet.BufferSize);
            NameTexts[row]!.Show();
            NumberTexts[row]!.Show();
            NameTexts[row]!.ReplaceText(text);

            string number = $"{weaponIndex + 1}";
            ((TextControl)NumberTexts[row]!).SetTextAscii(number);
            if (entry.Ammo >= 0)
            {
                AmmoTexts[row]!.Show();
                string ammo = $"{entry.Ammo}";
                ((TextControl)AmmoTexts[row]!).SetTextAscii(ammo);
            }
            else
            {
                AmmoTexts[row]!.Hide();
            }
            if (++row >= 10)
            {
                break;
            }
        }
        WeaponScroll!.SetScrollRange(0, count - 1);
        for (; row < 10; row++)
        {
            NumberTexts[row]!.Hide();
            AmmoTexts[row]!.Hide();
            NameTexts[row]!.Hide();
        }
    }

    public void ColorWeaponRows()
    {
        ListWeapons();
        int count = Weapons.Count;
        int maxFirstWeapon = count > 10 ? count - 10 : 0;
        if ((int)FirstWeapon > maxFirstWeapon)
        {
            FirstWeapon = (uint)maxFirstWeapon;
        }

        Vector direction = default;
        MouseRay.PixelDirection(ref direction);
        int row = 0;
        for (int weaponIndex = (int)FirstWeapon; weaponIndex < count; weaponIndex++)
        {
            Rgba color = Weapons[weaponIndex].Active ? InterfaceColors.Green : InterfaceColors.LightBlue;
            if ((NumberTexts[row]!.HitTest(direction) || NameTexts[row]!.HitTest(direction) || AmmoTexts[row]!.HitTest(direction)) &&
                !NeuroNet.IsUnavailable())
            {
                color = InterfaceColors.Blink(color);
            }
            NumberTexts[row]!.SetCustomColor(color, true);
            NameTexts[row]!.SetCustomColor(color, true);
            AmmoTexts[row]!.SetCustomColor(color, true);
            if (++row >= 10)
            {
                break;
            }
        }
    }

    public void ShowRepairCounts()
    {
        string text;
        EquipmentItem? nanobots = Player.FindCargo(RepairItems.NanobotsId);
        int count = 0;
        if (nanobots != null)
        {
            count = nanobots.Count > 999 ? 999 : nanobots.Count;
        }
        text = count.ToString(CultureInfo.InvariantCulture);
        RepairCountText!.ReplaceText(text);

        EquipmentItem? batteries = Player.FindCargo(RepairItems.BatteriesId);
        count = 0;
        if (batteries != null)
        {
            count = batteries.Count > 999 ? 999 : batteries.Count;
        }
        text = count.ToString(CultureInfo.InvariantCulture);
        BatteryCountText!.ReplaceText(text);
    }

    public bool HasLootInRange()
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null || PlayerControls.IsCruiseEngaged())
        {
            return false;
        }
        Ship? ship = Ship.Cast(player);
        if (ship == null)
        {
            return false;
        }
        BehaviorManager? behavior = ship.GetBehaviorInterface();
        if (behavior == null || !behavior.Port.Steerable || ship.IsUsingTradelane())
        {
            return false;
        }

        for (ClientGameObject? loot = ObjectDatabase.First((int)ObjectKind.Loot); loot != null; loot = loot.Next)
        {
            Vector offset = loot.GetPosition() - player.GetPosition();
            if (offset.MagnitudeSquared() < LootRangeSquared &&
                ship.GetSpaceForCargoType(Loot.Cast(loot)!.ContentsArchetype()) > 0)
            {
                return true;
            }
        }
        return false;
    }

    public void TractorLoot()
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
        {
            return;
        }

        List<SpaceObject> loot = [];
        for (ClientGameObject? @object = ObjectDatabase.First((int)ObjectKind.Loot); @object != null; @object = @object.Next)
        {
            Vector offset = @object.GetPosition() - player.GetPosition();
            if (offset.MagnitudeSquared() < LootRangeSquared)
            {
                loot.Add(@object);
            }
        }

        int count = loot.Count;
        List<float> values = [];
        for (int lootIndex = 0; lootIndex < count; lootIndex++)
        {
            float value = 0.0f;
            Loot? item = Loot.Cast(loot[lootIndex].GetCommonObject());
            if (item != null)
            {
                Archetype.Equipment? archetype = item.ContentsArchetype();
                uint id = archetype!.Nickname.GetId();
                if (archetype.Volume == 0.0f)
                {
                    value = 1.0e30f;
                }
                else if (id == RepairItems.NanobotsId || id == RepairItems.BatteriesId)
                {
                    value = 1.0e20f;
                }
                else
                {
                    GoodInfo? good = GoodList.FindById(GoodList.GetGoodId(id));
                    if (good != null)
                    {
                        value = good.Price;
                    }
                }
            }
            values.Add(value);
        }

        bool sorted;
        do
        {
            sorted = true;
            for (int lootIndex = 0; lootIndex < count - 1; lootIndex++)
            {
                if (values[lootIndex] < values[lootIndex + 1])
                {
                    (values[lootIndex], values[lootIndex + 1]) = (values[lootIndex + 1], values[lootIndex]);
                    (loot[lootIndex], loot[lootIndex + 1]) = (loot[lootIndex + 1], loot[lootIndex]);
                    sorted = false;
                }
            }
        }
        while (!sorted);

        ClientShip? ship = ClientShip.Cast(player);
        if (ship != null)
        {
            ship.TractorAll(loot);
        }
    }

    public static HudStatus? Instance;

    internal const float RefreshInterval = 1.0f;

    internal const float LootRangeSquared = 1000000.0f;

    internal static bool s_autoLevel = true;

    internal static bool s_autoAvoidance = false;

    internal static bool s_lastHudShown = false;

    internal static bool s_lastHudMouseSteering = false;
}
