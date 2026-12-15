using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class HudTarget : HudTargetBase, IButtonScaler
{
    public ushort PartId(SortedDictionary<ushort, int> list, int index)
    {
        ListParts(list);
        int position = 0;
        foreach (ushort id in list.Keys)
        {
            if (index == position++)
            {
                return id;
            }
        }
        return SubObjectIds.None;
    }

    public TextControl NameText;
    public TextControl SubTargetText;
    public ButtonControl ScanButton;
    public ButtonControl TractorButton;
    public WindowControl TradeButton;
    public WindowControl PreviousButton;
    public WindowControl NextButton;
    public ButtonControl CommButton;
    public ButtonControl RequestGroupButton;
    public WindowControl CloseButton;
    public RenderDisplayList TradeRequestTitle = new();
    public SubObjectFlash Flash = new();
    public float DetailsTimer;
    public bool HadObject;
    public SortedDictionary<ushort, int> Parts = [];
    public int PartIndex;
    public int PartCount;
    public List<string> Hardpoints = [];
    public int ScanPointCount;
    public int ScanNextHardpoint;
    public bool ScannerOpen;
    public Vector ScanFrom;
    public Vector ScanTo;
    public float ScanTime;
    public bool ScanRestart;
    public Vector[] ScanTrail = new Vector[ScanTrailLength];
    public int ScanTrailCount;
    public StaticControl MinimizedFrame;
    public ButtonControl ContactListButton;
    public ButtonControl TargetButton;
    public ButtonControl NextEnemyButton;
    public ButtonControl FormationList;
    public TargetWindowMode Mode;
    public TargetWindowMode ShownMode;
    public bool FormationShown;
    public WindowControl RankText;
    public float RankShown;
    public float Rank;
    public bool Hostile;
    public IFont? SmallFont;
    public IFont? PlayerNameFont;
    public bool FirstUpdate;

    public ButtonScalerState ButtonScalerState { get; } = new();

    internal static readonly uint s_scanningCargoLineId = NicknameId.Create("scanning_cargo");
    internal const StringId IdsTargetStatus = (StringId)0x3FE;
    internal const StringId IdsPreviousSubTarget = (StringId)0x420;
    internal const StringId IdsNextSubTarget = (StringId)0x41F;
    internal const StringId IdsStartScanner = (StringId)0x440;
    internal const StringId IdsToggleTractorBeam = (StringId)0xBC2;
    internal const StringId IdsHail = (StringId)0x3FD;
    internal const StringId IdsInviteToGroup = (StringId)0x621;
    internal const StringId IdsRequestTrade = (StringId)0xBC3;
    internal const StringId IdsSwitchToContactList = (StringId)0x448;
    internal const StringId IdsSwitchToTarget = (StringId)0x5FF;
    internal const StringId IdsClosestEnemy = (StringId)0x3E2;
    internal const StringId IdsFormationMembers = (StringId)0x60C;
    internal const StringId IdsToughnessRating = (StringId)0x574;
    internal const StringId IdsLevel = (StringId)0x619;
    internal const int ScanTrailLength = 10;
    internal const float RefreshTime = 1.0f;
    internal const uint TypeSpeed = 20;
    internal const StringId TradeRequestTitleInfocard = (StringId)0x60070;
    internal const float TradeRange = 1500.0f;
    internal const float TargetRangeSquared = 100000000.0f;
    internal const float ScanStepTime = 0.3f;

    internal static void StopTrade()
    {
        ClientMain.Server.StopTradeRequest(Player.ClientId);
        ClientMain.Server.TerminateTrade(Player.ClientId, TradeResult.Stopped);
        TradeRequestSent = false;
    }

    public static HudTarget? Current;
    public static HudTarget Required => Current ?? throw new InvalidOperationException("There is no target window.");
    public static bool TradeRequestSent = false;

    private static readonly UserCommand[] s_handledEvents = new UserCommand[]
    {
        UserCommand.Target, UserCommand.NextSubtarget, UserCommand.PreviousSubtarget, UserCommand.TargetChanged, UserCommand.ContactList,
        UserCommand.SwitchToTarget, UserCommand.FormationList, UserCommand.TractorBeam, UserCommand.NextEnemy, UserCommand.PreviousEnemy,
        UserCommand.ClosestEnemy, UserCommand.FireForward, UserCommand.GroupInvite, UserCommand.TradeRequest, UserCommand.ClearTarget,
        UserCommand.ScanCargo
    };

    public HudTarget()
    {
        Current = this;
        OpenPosition = new Vector(-0.296f, -0.367f, 0.0f);
        Mode = TargetWindowMode.ContactList;
        ShownMode = TargetWindowMode.ContactList;
        Setup(null, null);
        Name = "HUD_Target";
        ViewCenter = new Vector(-0.387f, -0.29f, -1.0f);
        Type = "HUD_Target";
        ViewHalfWidth = 0.11f;
        ViewHalfHeight = 0.11f;
        ShownObject.CopyFrom((SpaceObject?)null);
        HadObject = false;
        DetailsTimer = 0.0f;
        PartIndex = 0;
        PartCount = 0;
        ScannerOpen = false;
        ScanRestart = true;
        ScanTime = 0.0f;
        ScanTrailCount = 0;
        Hostile = false;
        RankShown = -1.0f;
        Rank = 0.0f;
        FormationShown = false;
        SmallFont = Font.FindFont("HudSmall");
        PlayerNameFont = Font.FindFont("PlayerName");

        foreach (UserCommand @event in s_handledEvents)
        {
            ((Event.IHandler)this).Add(@event);
        }

        FirstUpdate = true;
    }

    protected override void Destruct()
    {
        Current = null;
        TradeRequestTitle.Delete();
        base.Destruct();
    }

    [MemberNotNull(nameof(NameText), nameof(SubTargetText), nameof(ScanButton), nameof(TractorButton),
        nameof(TradeButton), nameof(PreviousButton), nameof(NextButton), nameof(CommButton),
        nameof(RequestGroupButton), nameof(CloseButton), nameof(MinimizedFrame), nameof(ContactListButton),
        nameof(TargetButton), nameof(NextEnemyButton), nameof(FormationList), nameof(RankText))]
    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        FrameWindow = CreateStatic("TargetBackground", "Interface\\hud\\HUD_target.cmp", new Vector(-0.3405f, -0.243f, -0.91f),
            null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        MinimizedFrame = CreateStatic("TargetMinimizedFrame", "Interface\\hud\\HUD_target_min.cmp",
            new Vector(-0.4105f, -0.37f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false,
            0);
        Size = new WindowSize(0.109f, 0.02f, 0.0f);
        MouseAreaOffset = new Vector(-0.402f, -0.371f, 0.0f);
        OpenButton = CreateButtonControl("HudTargetOpen", "interface\\hud\\hud_ShipTarget.3db", null, "ui_window_open",
            null, OpenPosition, null, new Vector(0.02f, 0.02f, 0.0f), false, false, IdsTargetStatus, StringId.None, UserCommand.None);
        OpenButton.SetRotate(true);

        NameText = CreateText("TargetShipName", "HudSmall", new Vector(-0.488f, -0.2f, 0.0f), null, 0.205f, 0.03f, StringId.None,
            TextAlignment.Center, StringId.None, true);
        NameText.TypeOut(TypeSpeed);
        NameText.HomePosition = new Vector(-0.488f, -0.2f, 0.0f);
        SubTargetText = CreateText("SubtargetName", "HudSmall", new Vector(-0.488f, -0.218f, 0.0f), null, 0.205f, 0.03f,
            StringId.None, TextAlignment.Center, StringId.None, true);
        SubTargetText.TypeOut(TypeSpeed);
        SubTargetText.HomePosition = new Vector(-0.488f, -0.218f, 0.0f);

        PreviousButton = CreateButtonControl("TargetPreviousButton", "interface\\hud\\HUD_previoussub.3db", null,
            "ui_item_select", null, new Vector(-0.262f, -0.237f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsPreviousSubTarget, StringId.None, UserCommand.None);
        NextButton = CreateButtonControl("TargetNextButton", "interface\\hud\\HUD_nextsub.3db", null, "ui_item_select",
            null, new Vector(-0.262f, -0.268f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsNextSubTarget, StringId.None, UserCommand.None);
        ScanButton = CreateButtonControl("TargetScanButton", "interface\\hud\\HUD_scanshipinactive.3db", null,
            "ui_item_select", null, new Vector(-0.411f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsStartScanner, StringId.None, UserCommand.ScanCargo);
        TractorButton = CreateButtonControl("TargetTractorButton", "interface\\hud\\HUD_tractorbeam2.3db", null,
            "ui_item_select", null, new Vector(-0.411f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsToggleTractorBeam, StringId.None, UserCommand.TractorBeam);
        CommButton = CreateButtonControl("TargetCommButton", "interface\\hud\\HUD_communication.3db", null,
            "ui_item_select", null, new Vector(-0.445f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsHail, StringId.None, UserCommand.None);
        RequestGroupButton = CreateButtonControl("TargetRequestGroupButton", "interface\\hud\\HUD_grouprequest.3db",
            null, "ui_item_select", null, new Vector(-0.445f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false,
            false, IdsInviteToGroup, StringId.None, UserCommand.None);
        TradeButton = CreateButtonControl("TargetTradeButton", "interface\\hud\\HUD_trade.3db", null, "ui_item_select",
            null, new Vector(-0.202f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsRequestTrade,
            StringId.None, UserCommand.None);
        CloseButton = CreateButtonControl("TargetCloseButton", "interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(-0.386f, -0.308f, -0.5f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
        ContactListButton = CreateButtonControl("SwitchToContactList", "interface\\hud\\HUD_contactlist.3db", null,
            "ui_select_item", null, new Vector(-0.343f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsSwitchToContactList, StringId.None, UserCommand.ContactList);
        TargetButton = CreateButtonControl("SwitchToTarget", "interface\\HUD\\HUD_targetedobject.3db", null,
            "ui_select_item", null, new Vector(-0.377f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsSwitchToTarget, StringId.None, UserCommand.SwitchToTarget);
        NextEnemyButton = CreateButtonControl("NextEnemyButton", "interface\\HUD\\HUD_nextenemy.3db", null,
            "ui_select_item", null, new Vector(-0.479f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsClosestEnemy, StringId.None, UserCommand.ClosestEnemy);
        FormationList = CreateButtonControl("FormationList", "interface\\HUD\\HUD_formation.3db", null,
            "ui_select_item", null, new Vector(-0.278f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsFormationMembers, StringId.None, UserCommand.FormationList);
        FormationList.Hide();
        RankText = CreateText("TargetRankText", "HudSmall", new Vector(-0.49f, -0.361f, 0.0f), null, 0.228f, 0.03f, StringId.None, TextAlignment.Center, IdsToughnessRating, true);

        SetButtons(true);
        PreviousButton.Hide();
        NextButton.Hide();
        TradeButton.Hide();
        ContactListButton.SetSelected(Mode == TargetWindowMode.ContactList);
        TargetButton.SetSelected(Mode == TargetWindowMode.Target);

        TradeRequestTitle.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Notice)));
        if (RichText.ReadInfocard(TradeRequestTitleInfocard, TradeRequestTitle))
        {
            RichText.RemoveLastParagraph(TradeRequestTitle);
        }
        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        MoveTo(Transform.Translation);
        return SetupOwn(parent);
    }

    public override void SetButtons(bool collapsed)
    {
        FrameWindow.SetShown(!collapsed);
        NameText.SetShown(!collapsed);
        SubTargetText.SetShown(!collapsed);
        CloseButton.SetShown(!collapsed);
        RankText.SetShown(!collapsed);
        PreviousButton.SetShown(!collapsed);
        NextButton.SetShown(!collapsed);
        TradeButton.SetShown(!collapsed);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked)
        {
            if (sender == CloseButton)
            {
                Toggle();
                return true;
            }
            if (ShownObject.Get() != null)
            {
                if (sender == NextButton)
                {
                    TargetNextPart();
                    ShowNames();
                    SubTargetText.TypeOut(TypeSpeed);
                    return true;
                }
                if (sender == PreviousButton)
                {
                    TargetPreviousPart();
                    ShowNames();
                    SubTargetText.TypeOut(TypeSpeed);
                    return true;
                }
                if (sender == RequestGroupButton)
                {
                    if (Space.GetPlayer() != null && ShownObject.Get() != null)
                    {
                        Ship? ship = Ship.Cast(ViewObject());
                        if (ship != null && ship.OwnerPlayer != ClientId.None)
                        {
                            return KeyMap.SendEvent(UserCommand.GroupInvite, false);
                        }
                    }
                    return true;
                }
                if (sender == CommButton)
                {
                    ClientGameObject? player = Space.GetPlayer();
                    if (player != null && ShownObject.Get() != null)
                    {
                        ClientMain.Server.Hail(player.GetId(), RequiredShownObject.GetId(), Player.GetSystem());
                    }
                    return true;
                }
                if (sender == TradeButton)
                {
                    return KeyMap.SendEvent(UserCommand.TradeRequest, false);
                }
            }
        }
        return base.HandleMessage(message, sender, value);
    }

    public override void Draw()
    {
        if (Space.IsLoading() || Letterbox.IsOn())
        {
            return;
        }

        if ((((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive()) && TradeButton.Visible)
        {
            TradeButton.Draw();
        }
        if (((IButtonScaler)this).IsActive())
        {
            FrameWindow.Draw();
        }
        else
        {
            base.Draw();
        }
    }

    public override void Update()
    {
        if (FirstUpdate)
        {
            FirstUpdate = false;
            if (Hud.InterfaceState.HasFlag(InterfaceState.TargetOpen) != IsOpen)
            {
                Toggle();
            }
        }

        SpaceObject? targetTarget = VerifyTarget();
        if (targetTarget != null && ItemState.Target.Get() is { } watched)
        {
            ClientSimple? @object = (ClientSimple?)ObjectDatabase.FindById(targetTarget.GetId(), ObjectKind.Ship);
            if (@object != null)
            {
                Ship? other = Ship.Cast(@object.Link.CommonObject);
                if (other != null && other.CloakPercentage >= 1.0f)
                {
                    watched.SetTarget(null, SubObjectIds.None, Player.ClientId);
                }
                else if (!@object.Listed)
                {
                    Vector offset = watched.GetPosition() - @object.GetPosition();
                    if (offset.MagnitudeSquared() > TargetRangeSquared)
                    {
                        watched.SetTarget(null, SubObjectIds.None, Player.ClientId);
                    }
                }
            }
        }

        if (((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive())
        {
            OpenButton.SetShown(!(IsOpen && !((IButtonMover)this).IsActive()));
            ((IButtonScaler)this).UpdateScales();
            UpdateTradeButton();
            base.Update();
            return;
        }

        if (IsOpen)
        {
            bool formation = false;
            ClientGameObject? player = Space.GetPlayer();
            if (player != null && Ship.Cast(player) is { } own)
            {
                BehaviorManager? behavior = own.GetBehaviorInterface();
                if (behavior != null)
                {
                    formation = behavior.CurrentBehavior == BehaviorType.Formation;
                }
                if (GameMode.IsSinglePlayer())
                {
                    if (!formation && own.FormationFollowers.Count != 0)
                    {
                        formation = true;
                    }
                }
                else
                {
                    int count = Player.GetFormationCount();
                    bool leader = count != 0 && Player.GetFormationShip(0) == own.GetId();
                    if (own.FormationLeader.Get() != null || leader)
                    {
                        int members = 0;
                        bool self = false;
                        for (int shipIndex = 0; shipIndex < count; shipIndex++)
                        {
                            ObjectId id = Player.GetFormationShip(shipIndex);
                            if (id != ObjectId.None && ObjectDatabase.FindById(id, ObjectKind.Ship) != null)
                            {
                                if (id == player.GetId())
                                {
                                    self = true;
                                }
                                members++;
                            }
                        }
                        if (members > 1 && self)
                        {
                            formation = true;
                        }
                    }
                }
            }
            FormationList.SetShown(formation);
            if (!formation && Mode == TargetWindowMode.Formation)
            {
                Mode = TargetWindowMode.ContactList;
            }
            FormationShown = formation;
        }

        Ship? ship = Ship.Cast(WatchedObject());
        if (ship != null)
        {
            SpaceObject? ownTarget = VerifyTarget();
            if (ownTarget == null && HadObject && IsOpen)
            {
                Mode = TargetWindowMode.ContactList;
            }
            SetObject(ownTarget);
            HadObject = ShownObject.Get() != null;
        }

        if (Mode != ShownMode)
        {
            ContactListButton.SetSelected(Mode == TargetWindowMode.ContactList);
            TargetButton.SetSelected(Mode == TargetWindowMode.Target);
            FormationList.SetSelected(Mode == TargetWindowMode.Formation);
        }

        if (ShownObject.Get() == null && Hostile)
        {
            Hostile = false;
            KeyMap.SendEvent(UserCommand.ClosestEnemy, false);
            if (VerifyTarget() != null)
            {
                InterfaceSound.PlayOrRestart(InterfaceSoundId.TargetChange);
            }
        }

        if (IsOpen && Mode != TargetWindowMode.Target)
        {
            if (ShownMode == TargetWindowMode.Target)
            {
                SetHidden(true);
                Show();
                FrameWindow.Show();
                CloseButton.Show();
                ContactListButton.Show();
                NextEnemyButton.Show();
                TargetButton.Show();
                FormationList.SetShown(FormationShown);
                DetailsTimer = RefreshTime;
            }
            ShownMode = Mode;
            UpdateOwn();
            ((IButtonMover)this).UpdateMoves();
            ((IButtonScaler)this).UpdateScales();
            UpdateDetails(false);
            return;
        }

        if (IsOpen && ShownMode != TargetWindowMode.Target)
        {
            ShownMode = Mode;
            NameText.Show();
            SubTargetText.Show();
            RankText.Show();
            PreviousButton.Show();
            NextButton.Show();
            TradeButton.Show();
            OpenButton.Hide();
        }
        base.Update();
        if (ship != null && ShownObject.Get() != null)
        {
            ushort subTarget = ship.GetSubTarget();
            bool changed = subTarget != Flash.SubObject;
            Flash.Update((float)FrameTiming.GetDelta(), subTarget);
            if (IsOpen && changed)
            {
                ShowNames();
                SubTargetText.TypeOut(TypeSpeed);
            }
        }
        else
        {
            NameText.Hide();
            SubTargetText.Hide();
            RankText.Hide();
            PreviousButton.Hide();
            NextButton.Hide();
            TradeButton.Hide();
        }
        UpdateDetails(true);
    }

    public void UpdateDetails(bool full)
    {
        DetailsTimer += (float)FrameTiming.GetDelta();
        if (DetailsTimer <= RefreshTime)
        {
            return;
        }
        DetailsTimer -= RefreshTime;

        if (IsOpen && ShownObject.Get() != null && full)
        {
            if (ItemState.Target.Get() != null)
            {
                Rgba color = NeuroNet.GetObjectColor(WatchedObject(), ViewObject());
                NameText.SetCustomColor(color, true);
                SubTargetText.SetCustomColor(color, true);
            }
            ShowNames();
        }

        Ship? ship = Ship.Cast(ViewObject());
        bool hasParts = ShownObject.Get() != null && PartCount > 0;
        if (ship != null && ship.Type != ObjectType.Capital)
        {
            hasParts = false;
        }
        if (full)
        {
            PreviousButton.SetShown(hasParts && IsOpen);
        }
        if (full)
        {
            NextButton.SetShown(hasParts && IsOpen);
        }

        if (full)
        {
            if (ship != null)
            {
                if (IsOpen && !((IButtonMover)this).IsActive())
                {
                    RankText.Show();
                    Rank = (float)RequiredShownObject.GetToughness();
                    if (Rank < 0.0f || Rank > 10000.0f)
                    {
                        Rank = RankShown;
                    }
                    if (Rank != RankShown)
                    {
                        RankShown = Rank;
                        string text = "";
                        ResourceStrings.Load(IdsLevel, ref text, NeuroNet.BufferSize);
                        text += $" {FloatToInt(Rank)}";
                        RankText.ReplaceText(text);
                    }
                }
            }
            else
            {
                RankText.Hide();
            }
        }

        Loot? loot = Loot.Cast(ViewObject());
        float distance = 999999.0f;
        ClientGameObject? player = Space.GetPlayer();
        if (loot == null && ship != null && player != null)
        {
            distance = (RequiredShownObject.GetPosition() - player.GetPosition()).Magnitude();
        }
        bool hideScan = true;
        if (loot == null && ship != null && player != null)
        {
            Ship? own = Ship.Cast(player);
            if (own != null)
            {
                ScannerEquip? scanner = ScannerEquip.Cast(own.EquipManager.FindFirst(EquipType.Scanner));
                if (scanner != null && distance <= scanner.ScannerArchetype().CargoScanRange)
                {
                    hideScan = false;
                }
            }
        }
        ScanButton.SetShown(!hideScan);
        Window3D? window = WindowManager.Find("NN_Scanner");
        ScannerOpen = window != null;
        ScanButton.SetSelected(ScannerOpen);
        if (window != null && hideScan)
        {
            window.HandleCommand(WindowCommand.Hide, null, 0);
        }

        TractorButton.SetShown(loot != null);
        bool isPlayerShip = ship != null && ship.Player;
        CommButton.SetShown(!(ship == null || isPlayerShip));
        RequestGroupButton.SetShown(isPlayerShip);
        UpdateTradeButton();
    }

    public void UpdateTradeButton()
    {
        Ship? ship = Ship.Cast(ViewObject());
        float distance = 999999.0f;
        ClientGameObject? player = Space.GetPlayer();
        if (ship != null && player != null)
        {
            distance = (RequiredShownObject.GetPosition() - player.GetPosition()).Magnitude();
        }
        if (distance > TradeRange && (TradeRequestSent || NeuroNetTrade.OpenWindow != null))
        {
            StopTrade();
        }

        bool show = NeuroNetTrade.OpenWindow == null && distance <= TradeRange && ship != null && ship.OwnerPlayer != ClientId.None &&
            ship.OwnerPlayer != Player.ClientId;
        TradeButton.SetShown(show);
    }

    public override bool Handle(UserCommand @event)
    {
        if (NeuroNet.IsUnavailable())
        {
            return false;
        }
        ClientGameObject? player = Space.GetPlayer();
        ClientShip? playerShip = player != null ? ClientShip.Cast(player) : null;
        if (playerShip == null)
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
            case UserCommand.FireForward:
                playerShip.FireWeapons(default, 0, null, Player.ClientId);
                return true;

            case UserCommand.PreviousEnemy:
            {
                SpaceObject? enemy = ship.PreviousEnemy();
                if (enemy != null)
                {
                    playerShip.TargetObject(enemy, SubObjectIds.None);
                }
                return true;
            }
            case UserCommand.NextEnemy:
            {
                SpaceObject? enemy = ship.NextEnemy();
                if (enemy != null)
                {
                    playerShip.TargetObject(enemy, SubObjectIds.None);
                }
                return true;
            }
            case UserCommand.ClosestEnemy:
            {
                SpaceObject? enemy = playerShip.FindNearestEnemy();
                if (enemy != null)
                {
                    playerShip.TargetObject(enemy, SubObjectIds.None);
                }
                return true;
            }

            case UserCommand.TractorBeam:
            {
                Ship? watched = Ship.Cast(WatchedObject());
                if (watched != null)
                {
                    playerShip.TractorObject(watched.GetTarget());
                }
                return true;
            }

            case UserCommand.MinimizeHud:
            case UserCommand.Target:
                Toggle();
                return true;

            case UserCommand.ScanCargo:
            {
                DetailsTimer = RefreshTime;
                Window3D? scanner = WindowManager.Find("NN_Scanner");
                if (scanner == null)
                {
                    ScanCargo();
                }
                else
                {
                    scanner.HandleCommand(WindowCommand.Hide, null, 0);
                }
                return true;
            }

            case UserCommand.TargetChanged:
                DetailsTimer = RefreshTime;
                if (!IsOpen)
                {
                    return false;
                }
                if (Mode == TargetWindowMode.Target)
                {
                    ShowNames();
                }
                return false;

            case UserCommand.NextSubtarget:
                TargetNextPart();
                ShowNames();
                SubTargetText.TypeOut(TypeSpeed);
                return true;
            case UserCommand.PreviousSubtarget:
                TargetPreviousPart();
                ShowNames();
                SubTargetText.TypeOut(TypeSpeed);
                return true;

            case UserCommand.ContactList:
                Mode = TargetWindowMode.ContactList;
                if (!IsOpen)
                {
                    Toggle();
                }
                return true;
            case UserCommand.FormationList:
                Mode = TargetWindowMode.Formation;
                if (!IsOpen)
                {
                    Toggle();
                }
                return true;
            case UserCommand.SwitchToTarget:
                Mode = TargetWindowMode.Target;
                if (!IsOpen)
                {
                    Toggle();
                }
                DetailsTimer = RefreshTime;
                return true;

            case UserCommand.GroupInvite:
            {
                Ship? watched = Ship.Cast(WatchedObject());
                SpaceObject? @object = watched != null ? watched.GetTarget() : null;
                if (@object != null)
                {
                    Ship? other = Ship.Cast(@object.GetCommonObject());
                    if (other != null)
                    {
                        ClientId owner = other.OwnerPlayer;
                        if (owner != ClientId.None)
                        {
                            Chat.SendGroupMessage(GroupMessageType.Invite, owner);
                        }
                    }
                }
                return true;
            }

            case UserCommand.TradeRequest:
                if (!TradeRequestSent)
                {
                    SimpleObject? simple = SimpleObject.Cast(ViewObject());
                    if (simple != null && simple.OwnerPlayer != ClientId.None)
                    {
                        ClientMain.Server.RequestTrade(Player.ClientId, simple.OwnerPlayer);
                        TradeRequestSent = true;
                        RenderDisplayList? name = Chat.GetMemberName(simple.GetOwnerPlayer());
                        if (name != null)
                        {
                            RenderDisplayList line = Chat.NewLogLine();
                            foreach (RdlEntry node in TradeRequestTitle.Nodes)
                            {
                                line.Nodes.Add(node.Clone());
                            }
                            foreach (RdlEntry node in name.Nodes)
                            {
                                line.Nodes.Add(node.Clone());
                            }
                            Chat.RebuildLog();
                        }
                    }
                }
                return true;

            case UserCommand.ClearTarget:
                if (ItemState.Target.Get() is { } cleared)
                {
                    cleared.SetTarget(null, SubObjectIds.None, Player.ClientId);
                }
                Hostile = false;
                return false;
        }
        return false;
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
            ((IButtonMover)this).Add(OpenButton, OpenPosition, new Vector(-0.375f, -0.27f, 0.0f));
            ((IButtonMover)this).Add(NextEnemyButton, new Vector(-0.479f, -0.37f, 0.0f), new Vector(-0.479f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(ScanButton, new Vector(-0.411f, -0.37f, 0.0f), new Vector(-0.411f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(TractorButton, new Vector(-0.411f, -0.37f, 0.0f), new Vector(-0.411f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(CommButton, new Vector(-0.445f, -0.37f, 0.0f), new Vector(-0.445f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(RequestGroupButton, new Vector(-0.445f, -0.37f, 0.0f), new Vector(-0.445f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(ContactListButton, new Vector(-0.343f, -0.37f, 0.0f), new Vector(-0.343f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(TargetButton, new Vector(-0.377f, -0.37f, 0.0f), new Vector(-0.377f, -0.4f, 0.0f));
            ((IButtonMover)this).Add(MinimizedFrame, new Vector(-0.4105f, -0.37f, -1.0f), new Vector(-0.4105f, -0.4f, -1.0f));
            DetailsTimer = RefreshTime;
            NameText.TypeOut(TypeSpeed);
            SubTargetText.TypeOut(TypeSpeed);
        }
        else
        {
            SetButtons(true);
            ((IButtonScaler)this).Begin(WindowMoveTime);
            ((IButtonScaler)this).Add(FrameWindow, 1.0f, 0.1f);
            FormationList.Hide();
        }
    }

    public override void MoveDone()
    {
        if (!IsOpen)
        {
            SetButtons(false);
            OpenButton.Hide();
            MinimizedFrame.Hide();
            ((IButtonScaler)this).Begin(WindowMoveTime);
            ((IButtonScaler)this).Add(FrameWindow, 0.1f, 1.0f);
            ((IButtonScaler)this).UpdateScales();
        }
        else
        {
            IsOpen = false;
            Hud.UpdateInterfaceState(Hud.InterfaceState & ~InterfaceState.TargetOpen);
            ContactListButton.SetSelected(Mode == TargetWindowMode.ContactList);
            TargetButton.SetSelected(Mode == TargetWindowMode.Target);
            FormationList.SetSelected(Mode == TargetWindowMode.Formation);
            Size = new Vector(0.109f, 0.02f, 0.0f);
            MouseAreaOffset = new Vector(-0.402f, -0.371f, 0.0f);
            DetailsTimer = RefreshTime;
        }
    }

    public virtual void ScaleDone()
    {
        if (!IsOpen)
        {
            IsOpen = true;
            Hud.UpdateInterfaceState(Hud.InterfaceState | InterfaceState.TargetOpen);

            SetControlOffset(NextEnemyButton, new Vector(-0.465f, -0.171f, 0.0f));
            SetControlOffset(ScanButton, new Vector(-0.397f, -0.171f, 0.0f));
            SetControlOffset(TractorButton, new Vector(-0.397f, -0.171f, 0.0f));
            SetControlOffset(CommButton, new Vector(-0.431f, -0.171f, 0.0f));
            SetControlOffset(RequestGroupButton, new Vector(-0.431f, -0.171f, 0.0f));
            SetControlOffset(ContactListButton, new Vector(-0.295f, -0.171f, 0.0f));
            SetControlOffset(TargetButton, new Vector(-0.329f, -0.171f, 0.0f));
            SetControlOffset(FormationList, new Vector(-0.363f, -0.171f, 0.0f));
            if (Mode != TargetWindowMode.Target)
            {
                SetHidden(true);
                Show();
                FrameWindow.Show();
                CloseButton.Show();
                NameText.Hide();
                SubTargetText.Hide();
                RankText.Hide();
                PreviousButton.Hide();
                NextButton.Hide();
                TradeButton.Hide();
            }
            else
            {
                OpenButton.Hide();
                MinimizedFrame.Hide();
                ShowNames();
                RankText.Show();
                PreviousButton.Show();
                NextButton.Show();
                TradeButton.Show();
            }
            DetailsTimer = RefreshTime;
            ContactListButton.Show();
            TargetButton.Show();
            NextEnemyButton.Show();
            FormationList.SetShown(FormationShown);
            ContactListButton.SetSelected(Mode == TargetWindowMode.ContactList);
            TargetButton.SetSelected(Mode == TargetWindowMode.Target);
            FormationList.SetSelected(Mode == TargetWindowMode.Formation);
            Size = new Vector(0.131f, 0.117f, 0.0f);
            MouseAreaOffset = new Vector(-0.379f, -0.266f, 0.0f);
        }
        else
        {
            ((IButtonMover)this).Begin(WindowMoveTime);
            ((IButtonMover)this).Add(OpenButton, new Vector(-0.375f, -0.27f, 0.0f), OpenPosition);
            SetControlOffset(NextEnemyButton, new Vector(-0.479f, -0.4f, 0.0f));
            SetControlOffset(ScanButton, new Vector(-0.411f, -0.4f, 0.0f));
            SetControlOffset(TractorButton, new Vector(-0.411f, -0.4f, 0.0f));
            SetControlOffset(CommButton, new Vector(-0.445f, -0.4f, 0.0f));
            SetControlOffset(RequestGroupButton, new Vector(-0.445f, -0.4f, 0.0f));
            SetControlOffset(ContactListButton, new Vector(-0.343f, -0.4f, 0.0f));
            SetControlOffset(TargetButton, new Vector(-0.377f, -0.4f, 0.0f));
            MinimizedFrame.Show();
            SetControlOffset(MinimizedFrame, new Vector(-0.4105f, -0.4f, -1.0f));
            ((IButtonMover)this).Add(NextEnemyButton, new Vector(-0.479f, -0.4f, 0.0f), new Vector(-0.479f, -0.37f, 0.0f));
            ((IButtonMover)this).Add(ScanButton, new Vector(-0.411f, -0.4f, 0.0f), new Vector(-0.411f, -0.37f, 0.0f));
            ((IButtonMover)this).Add(TractorButton, new Vector(-0.411f, -0.4f, 0.0f), new Vector(-0.411f, -0.37f, 0.0f));
            ((IButtonMover)this).Add(RequestGroupButton, new Vector(-0.445f, -0.4f, 0.0f), new Vector(-0.445f, -0.37f, 0.0f));
            ((IButtonMover)this).Add(CommButton, new Vector(-0.445f, -0.4f, 0.0f), new Vector(-0.445f, -0.37f, 0.0f));
            ((IButtonMover)this).Add(ContactListButton, new Vector(-0.343f, -0.4f, 0.0f), new Vector(-0.343f, -0.37f, 0.0f));
            ((IButtonMover)this).Add(TargetButton, new Vector(-0.377f, -0.4f, 0.0f), new Vector(-0.377f, -0.37f, 0.0f));
            ((IButtonMover)this).Add(MinimizedFrame, new Vector(-0.4105f, -0.4f, -1.0f), new Vector(-0.4105f, -0.37f, -1.0f));
        }
    }

    public SpaceObject? VerifyTarget()
    {
        Ship? ship = Ship.Cast(WatchedObject());
        if (ship == null)
        {
            return null;
        }
        ship.VerifyTarget();
        if (ShownObject.Get() != null)
        {
            ClientGameObject? @object = ObjectDatabase.FindById(RequiredShownObject.GetId(), ObjectKind.Any);
            if (@object == null || @object.IsVanished())
            {
                ItemState.RequiredTarget.SetTarget(null, SubObjectIds.None, Player.ClientId);
            }
        }
        return ship.GetTarget();
    }

    public void DrawSphere(SimpleObject simple)
    {
        Rgba color = Rgba.Scale(InterfaceColors.LightBlueAlpha, 0.8f);
        OpenGl.Color4ubv(stackalloc byte[] { color.R, color.G, color.B, color.A });
        Vector center = default;
        float radius = simple.GetPhysicalRadius(ref center);
        WireSphere.Draw(Camera, RequiredShownObject.GetTransform(), radius, 16, 16);
    }

    public void DrawFlash(SimpleObject? simple)
    {
        if (Flash.SubObject == SubObjectIds.None)
        {
            return;
        }
        EquippedObject? @object = EquippedObject.Cast(simple);
        if (@object == null)
        {
            return;
        }
        Vector position = default;
        if (!@object.GetSubObjectCenterOfMass(Flash.SubObject, ref position))
        {
            position = RequiredShownObject.GetPosition();
        }
        Vector screen = default;
        if (Camera.VectorToScreen(ref screen, position))
        {
            Flash.Draw(WindowManager.Camera, ref screen);
        }
    }

    public override void DrawView()
    {
        if (ShownObject.Get() == null || ItemState.Target.Get() == null || !ClientConfig.IsOptionOn(ConfigOption.ShipWires) ||
            Mode != TargetWindowMode.Target)
        {
            return;
        }

        global::System.Span<int> viewport = stackalloc int[4];
        OpenGl.GetViewport(viewport);
        SetView(ClientConfig.IsOptionOn(ConfigOption.TargetWindowLock), -0.0125f);
        SimpleObject? simple = SimpleObject.Cast(ViewObject());
        if (simple != null)
        {
            if (simple.Type.IsPlanetary)
            {
                OpenGl.Disable(GlCapability.DepthTest);
                Camera.SetFovY(45.0f);
                OpenGl.PerspectiveCamera(Camera);
                DrawSphere(simple);
            }
            else
            {
                ShowWireParts();
                Wire.Draw(Camera, RequiredShownObject.GetTransform());
            }
            DrawScanLine();
        }
        OpenGl.SetCamera(WindowManager.Camera);
        OpenGl.SetViewport(viewport[0], viewport[1], viewport[2], viewport[3]);
        DrawFlash(simple);
    }

    public override void ShowNames()
    {
        NameText.Hide();
        SubTargetText.Hide();
        NameText.ReplaceTextIds(FormattedStringIds.IdsSpace);
        SubTargetText.ReplaceTextIds(FormattedStringIds.IdsSpace);
        if (ShownObject.Get() == null)
        {
            return;
        }
        SimpleObject? simple = SimpleObject.Cast(ViewObject());
        if (simple == null)
        {
            return;
        }
        bool visible = IsOpen && !((IButtonMover)this).IsActive() && !((IButtonScaler)this).IsActive();

        string typeName = "";
        if (HudObjectInfo.IsUnvisitedSolar(simple))
        {
            if (ResourceStrings.Load(HudObjectInfo.GetTypeName(simple), ref typeName, 128) == 0)
            {
                typeName = "";
            }
            NameText.ReplaceText(typeName);
            NameText.SetShown(visible);
            SubTargetText.Hide();
            return;
        }

        bool playerShip = false;
        Ship? ship = Ship.Cast(simple);
        if (ship != null && ship.Player)
        {
            playerShip = true;
        }
        foreach (TextControl text in new[] { NameText, SubTargetText })
        {
            text.SetFont(playerShip ? PlayerNameFont : SmallFont);
            text.Offset = text.HomePosition;
            if (playerShip)
            {
                text.Offset.Y -= 0.004f;
            }
            SetControlOffset(text, text.Offset);
        }

        string picked = "";
        WString label = new();
        if (HudObjectText.Get(simple, label, ObjectTextLines.Name, true))
        {
            NameText.ReplaceText(label.Value);
            NameText.SetShown(visible);
            if (Flash.SubObject != SubObjectIds.None)
            {
                GetPickedName(ref picked);
                if (picked.Length != 0)
                {
                    SubTargetText.ReplaceText(picked);
                    SubTargetText.SetShown(visible);
                    return;
                }
            }
            if (HudObjectText.Get(simple, label, ObjectTextLines.Details, true))
            {
                SubTargetText.ReplaceText(label.Value);
            }
            SubTargetText.SetShown(visible);
            return;
        }

        string name = "";
        string group = "";
        if (HudObjectInfo.IsUnvisitedSolar(simple))
        {
            if (ResourceStrings.Load(HudObjectInfo.GetTypeName(simple), ref typeName, 128) == 0)
            {
                typeName = "";
            }
            name = typeName;
        }
        else
        {
            bool named = false;
            WString pilot = new();
            ObjectNames.GetPilotName(simple, pilot);
            if (pilot.Value != null && pilot.Value.Length != 0)
            {
                name = pilot.Value;
                named = true;
            }
            if (Flash.SubObject != SubObjectIds.None)
            {
                GetPickedName(ref picked);
                if (picked.Length != 0)
                {
                    group = picked;
                }
            }
            else if (ship != null)
            {
                StringId ids = ship.GetGroupName();
                if (ids != StringId.None)
                {
                    if (ResourceStrings.Load(ids, ref typeName, 128) == 0)
                    {
                        typeName = "";
                    }
                    group = typeName;
                }
            }
            if (!named)
            {
                string objectName = "";
                if (ResourceStrings.Load(ObjectNames.GetNameResourceId(simple), ref objectName, 128) == 0)
                {
                    objectName = "";
                }
                name = objectName;
            }
        }
        NameText.ReplaceText(name);
        NameText.SetShown(visible);
        SubTargetText.ReplaceText(group);
        SubTargetText.SetShown(visible);
    }

    public override void ObjectChanged()
    {
        Flash.SubObject = SubObjectIds.None;
        Window3D? scanner = WindowManager.Find("NN_Scanner");
        if (scanner != null)
        {
            scanner.HandleCommand(WindowCommand.Hide, null, 0);
        }

        if (ShownObject.Get() != null)
        {
            NeuroNetHelp? help = (NeuroNetHelp?)WindowManager.Find("NN_Help");
            if (help != null)
            {
                help.ShowObject(ViewObject());
            }

            if (ItemState.Target.Get() != null)
            {
                Rgba color = NeuroNet.GetObjectColor(WatchedObject(), ViewObject());
                NameText.SetCustomColor(color, true);
                SubTargetText.SetCustomColor(color, true);
            }
            NameText.TypeOut(TypeSpeed);
            SubTargetText.TypeOut(TypeSpeed);
            PartCount = ListParts(Parts);

            Hardpoints.Clear();
            int instance = RequiredShownObject.GetIndex();
            int archetype = EngineHost.Engine.GetInstanceArchetype(instance);
            EngineHost.Engine.ReleaseArchetype(archetype);
            EngineHost.Hardpoint.EnumerateHardpoints(Hardpoints.Add, archetype);
            int child = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            while ((child = EngineHost.Engine.GetInstanceChildNext(RequiredShownObject.GetIndex(), child)) !=
                global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                archetype = EngineHost.Engine.GetInstanceArchetype(child);
                EngineHost.Engine.ReleaseArchetype(archetype);
                EngineHost.Hardpoint.EnumerateHardpoints(Hardpoints.Add, archetype);
            }
            ScanPointCount = Hardpoints.Count;
            ScanNextHardpoint = 0;

            Hostile = false;
            ClientGameObject? player = Space.GetPlayer();
            if (ShownObject.Get() != null && player != null && NeuroNet.GetStanding(player, ViewObject()) == Standing.Hostile)
            {
                Hostile = true;
            }

            if (scanner != null)
            {
                ScanCargo();
            }
        }
        if (TradeRequestSent || NeuroNetTrade.OpenWindow != null)
        {
            StopTrade();
        }
    }

    public void GetPickedName(ref string name)
    {
        name = "";
        if (Flash.SubObject == SubObjectIds.None)
        {
            return;
        }
        EquippedObject? @object = EquippedObject.Cast(ViewObject());
        if (@object == null)
        {
            return;
        }

        StringId ids;
        CollisionGroupInstance? group = @object.CollisionGroupManager.FindById(Flash.SubObject);
        if (group != null)
        {
            ids = NeuroNet.GetPartName(group.GetCollisionGroupType());
        }
        else
        {
            AttachedEquip? equipment = AttachedEquip.Cast(@object.EquipManager.FindById(Flash.SubObject));
            if (equipment == null || !equipment.IsConnected())
            {
                return;
            }
            ids = equipment.GetArchetype().IdsName;
        }
        string buffer = "";
        if (ResourceStrings.Load(ids, ref buffer, 128) == 0)
        {
            buffer = "";
        }
        name = buffer;
    }

    public override bool OnMouseButton(WindowEvent @event)
    {
        if (@event.Key == KeyMap.KeyButton0)
        {
            Liberty.Client.Screens.ToolTip.HideWindow();

            if (PickedSubObject != SubObjectIds.None && @event.Type == WindowEventType.Pressed && ShownObject.Get() != null)
            {
                InterfaceSound.PlayOrRestart(InterfaceSoundId.Subtarget);
                Hud.TargetObject(RequiredShownObject.GetId(), PickedSubObject);
            }
        }
        return true;
    }

    public void TargetNextPart()
    {
        if (PartCount != ListParts(Parts))
        {
            PartCount = ListParts(Parts);
            PartIndex = 0;
        }
        if (PartCount <= 0 || ShownObject.Get() == null)
        {
            return;
        }
        if (++PartIndex >= PartCount)
        {
            PartIndex = 0;
        }
        ushort id = PartId(Parts, PartIndex);
        if (id != SubObjectIds.None)
        {
            Hud.TargetObject(RequiredShownObject.GetId(), id);
        }
    }

    public void TargetPreviousPart()
    {
        if (PartCount != ListParts(Parts))
        {
            PartCount = ListParts(Parts);
            PartIndex = 0;
        }
        if (PartCount <= 0 || ShownObject.Get() == null)
        {
            return;
        }
        if (--PartIndex < 0)
        {
            PartIndex = PartCount - 1;
        }
        ushort id = PartId(Parts, PartIndex);
        if (id != SubObjectIds.None)
        {
            Hud.TargetObject(RequiredShownObject.GetId(), id);
        }
    }

    public int ListParts(SortedDictionary<ushort, int> parts)
    {
        parts.Clear();
        EquippedObject? @object = EquippedObject.Cast(ViewObject());
        if (@object != null)
        {
            CollisionGroupTraverser groups = new();
            for (CollisionGroupInstance? group = @object.CollisionGroupManager.Traverse(groups); group != null;
                 group = @object.CollisionGroupManager.Traverse(groups))
            {
                parts[group.GetId()] = group.GetRootIndex();
            }

            EquipTraverser equips = new((EquipType.Attached & ~EquipType.Shield));
            for (Equip? equipment = @object.EquipManager.Traverse(equips); equipment != null;
                 equipment = @object.EquipManager.Traverse(equips))
            {
                AttachedEquip attached = (AttachedEquip)equipment;
                if (attached.IsConnected() && attached.GetArchetype().IdsName != StringId.None)
                {
                    parts[attached.GetId()] = attached.GetRootIndex();
                }
            }
        }
        return parts.Count;
    }

    public void NextScanPoint(ref Vector point)
    {
        if (ScanNextHardpoint >= ScanPointCount)
        {
            ScanNextHardpoint = 0;
        }
        int index = ScanNextHardpoint++;
        if (ScanNextHardpoint >= ScanPointCount)
        {
            ScanNextHardpoint = 0;
        }

        int instance = 0;
        global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
        if (!Hierarchy.FindHardpointInObjectSpace(RequiredShownObject.GetIndex(), Hardpoints[index], ref instance, ref hardpoint) || instance == -1)
        {
            return;
        }

        Vector world = EngineHost.Engine.GetTransform(instance).RotateTranslate(hardpoint.Point);
        if (!Camera.VectorToScreen(ref point, world))
        {
            point.X = Camera.CenterX;
            point.Y = Camera.CenterY;
        }
        else
        {
            global::Liberty.Engine.Cameras.ViewPane pane = Camera.Pane;
            point.X -= pane.Left;
            point.Y -= pane.Top;
        }
    }

    public void DrawScanLine()
    {
        if (!ScannerOpen || ScanPointCount == 0)
        {
            ScanRestart = true;
            return;
        }
        if (ScanRestart)
        {
            ScanRestart = false;
            NextScanPoint(ref ScanFrom);
            NextScanPoint(ref ScanTo);
            ScanTime = 0.0f;
            ScanTrailCount = 0;
        }

        ScanTime += (float)FrameTiming.GetDelta();
        while (ScanTime >= ScanStepTime)
        {
            ScanTime -= ScanStepTime;
            ScanFrom = ScanTo;
            NextScanPoint(ref ScanTo);
        }
        float progress = ScanTime / ScanStepTime;
        Vector delta = ScanTo - ScanFrom;
        Vector point = default;
        point.X = global::System.MathF.Floor(delta.X * progress + ScanFrom.X + 0.49999f);
        point.Y = global::System.MathF.Floor(delta.Y * progress + ScanFrom.Y + 0.49999f);
        point.Z = 0.0f;

        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.OrthoCamera(Camera);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
        Rgba red = new(255, 0, 0, 128);
        OpenGl.Color4ubv(stackalloc byte[] { red.R, red.G, red.B, red.A });
        OpenGl.Begin(PrimitiveMode.Lines);
        float height = (float)(Camera.ScreenPane.Bottom - Camera.ScreenPane.Top + 1);
        float width = (float)(Camera.ScreenPane.Right - Camera.ScreenPane.Left + 1);
        OpenGl.Vertex3f(point.X, 0.0f, 0.0f);
        OpenGl.Vertex3f(point.X, height, 0.0f);
        OpenGl.Vertex3f(0.0f, point.Y, 0.0f);
        OpenGl.Vertex3f(width, point.Y, 0.0f);
        float alpha = 128.0f;
        float step = (float)(128 / (ScanTrailCount + 1));
        for (int trailIndex = ScanTrailCount - 1; trailIndex >= 0; trailIndex--)
        {
            alpha -= step;
            Rgba fade = new(255, 0, 0, (byte)FloatToInt(alpha));
            OpenGl.Color4ubv(new byte[] { fade.R, fade.G, fade.B, fade.A });
            OpenGl.Vertex3f(ScanTrail[trailIndex].X, 0.0f, 0.0f);
            OpenGl.Vertex3f(ScanTrail[trailIndex].X, height, 0.0f);
            OpenGl.Vertex3f(0.0f, ScanTrail[trailIndex].Y, 0.0f);
            OpenGl.Vertex3f(width, ScanTrail[trailIndex].Y, 0.0f);
        }
        OpenGl.End();

        if (ScanTrailCount < ScanTrailLength)
        {
            ScanTrail[ScanTrailCount++] = point;
        }
        else
        {
            global::System.Array.Copy(ScanTrail, 1, ScanTrail, 0, ScanTrailLength - 1);
            ScanTrail[9] = point;
        }
    }

    public void SetMode(TargetWindowMode value)
    {
        Mode = value;
    }

    public TargetWindowMode GetMode(bool now)
    {
        if (now)
        {
            return Mode;
        }
        if (IsOpen && !((IButtonMover)this).IsActive() && !((IButtonScaler)this).IsActive())
        {
            return Mode;
        }
        return TargetWindowMode.Busy;
    }

    public void ScanCargo()
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
        {
            return;
        }
        SpaceObject? @object = null;
        player.GetTarget(ref @object);
        if (@object == null)
        {
            return;
        }
        ObjectType type = ObjectType.None;
        if (@object.QueryObjectType(ref type) != ObjectResult.Ok || !type.IsShip)
        {
            return;
        }

        Messaging.Say(s_scanningCargoLineId);
        EquipmentItemVector cargo = new();
        if (player.ScanCargo(@object, cargo) == ObjectResult.Ok)
        {
            ArchetypeId archetypeId = ArchetypeId.None;
            GameObject? commonObject = @object.GetCommonObject();
            if (commonObject != null)
            {
                archetypeId = commonObject.GetArchetype().GetId();
            }
            EquipmentItemList list = new(cargo);
            NeuroNetScanner.Open(list, archetypeId);
        }
    }
}
