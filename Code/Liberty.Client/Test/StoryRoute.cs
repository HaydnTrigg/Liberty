using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.MissionScripts;
using Liberty.Game.Content.Players;
using Liberty.Game.Server;
using Liberty.Game.Server.Space;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class StoryRoute
{
    public static readonly TestRoute Route = new() { Name = "story", Start = Start, Update = Update };

    private sealed record Story(string Name, bool NewGame, StoryState End, string[][] Lines, (StringId Text, string Ship)[] Formations,
        Shop[] Shops, Home? Home, string? Branch = null, string? Hunt = null, string? Spare = null);

    private static readonly (StringId, string)[] Mission1Formation =
        [((StringId)21845, "transport1"), ((StringId)21850, "transport1"), ((StringId)21890, "transport1")];

    private const string Mission1Bounty = "d_mostwave2";

    private sealed record Home(string Base, string Dock);

    private static readonly Home Manhattan = new("Li01_01_Base", "Dock_Ring_Li01_01");

    private static readonly Shop[] Mission1Shops =
    [
        new("Li01_01_Base", StoryState.Mission01aAccepted,
        [
            Trade.SellMounted("HpWeapon02"), Trade.SellCargo("ge_s_battery_01"), Trade.SellCargo("ge_s_repair_01"),
            Trade.BuyMounted("li_gun01_mark02", "HpWeapon02"), Trade.BuyMounted("li_gun01_mark02", "HpWeapon03"),
            Trade.BuyCargo("commodity_water", 8),
        ]),
        new("Li01_02_Base", StoryState.Mission01bAccepted,
        [
            Trade.SellCommodities(), Trade.SellMounted("HpWeapon01"), Trade.BuyMounted("co_gun01_mark02", "HpWeapon01"),
        ]),
    ];

    private static readonly Story[] s_stories =
    [
        new("m01a", true, StoryState.Freetime0102, [["DX_M01_0640_KING", "DX_M01_0640B_KING"]], Mission1Formation, Mission1Shops, Manhattan),
        new("m01b", true, StoryState.Freetime0102, [["DX_M01_0630_KING"], ["DX_M01_0690_KING", "DX_M01_0690C_KING"]], Mission1Formation,
            Mission1Shops, Manhattan, "Li01_Trade_Lane_Ring_34", Spare: Mission1Bounty),
        new("m01c", true, StoryState.Freetime0102, [["DX_M01_0630_KING"], ["DX_M01_0690B_KING"]], Mission1Formation,
            Mission1Shops, Manhattan, "Li01_Trade_Lane_Ring_34", Hunt: Mission1Bounty),
        new("m02", false, StoryState.Freetime0203, [], [], [], Manhattan),
        new("m03", false, StoryState.Freetime0304, [], [], [], null),
        new("m04", false, StoryState.Freetime0405, [], [], [], null),
        new("m05", false, StoryState.Freetime0506, [], [], [], null),
        new("m06", false, StoryState.Freetime0607, [], [((StringId)23142, "quint")], [], null),
        new("m07", false, StoryState.Freetime0708, [], [], [], null),
        new("m08", false, StoryState.Freetime0809, [], [], [], null),
        new("m09", false, StoryState.Freetime0910, [], [], [], null),
        new("m10", false, StoryState.Freetime1011, [], [], [], null),
        new("m11", false, StoryState.Freetime1112, [], [], [], null),
        new("m12", false, StoryState.Freetime1213, [], [], [], null),
        new("m13", false, StoryState.End, [], [], [], null),
    ];

    private const float EngageRange = 5000.0f, ScanRange = 1500.0f, BranchRange = 12000.0f, LeashRange = 3000.0f, PlaceRange = 500.0f, ArriveRange = 100.0f, CloseRange = 100.0f, NearRange = 10000.0f, WantedRange = 30000.0f, CloseGap = 300.0f, FireGap = 500.0f, LootRange = 3000.0f, HuntRange = 7000.0f, HomeRange = 5000.0f, RingRange = 10000.0f, HomeProgress = 1000.0f, NagLeash = 1000.0f, TravelRange = 10000.0f, BoundaryShare = 0.9f, EnclosureRadius = 1000.0f, PathStep = 150.0f, ShipMargin = 25.0f;

    private const int PathBudget = 1500;
    private const ulong SpotPatience = 10000, PathPatience = 20000, PathRetry = 2000, StatusInterval = 10000, StuckTime = 300000, SettleTime = 5000, ScanInterval = 5000, ShopTime = 1000;

    private static Story? s_story;
    private static StoryState s_state = (StoryState)(-1);
    private static string s_objective = "";
    private static ulong s_lastStatus, s_progressTime;
    private static int s_results;
    private static readonly HashSet<uint> s_heard = [];
    private static readonly HashSet<uint> s_clicked = [];
    private static readonly HashSet<RoomId> s_visited = [];
    private static bool s_launching, s_accepted;
    private static bool s_wasDocked;
    private static ulong s_settled;
    private static bool s_homeward;
    private static float s_homeDistance = float.MaxValue;
    private static bool s_throughGate;
    private static Vector s_travel;
    private static (Vector Place, SystemId System)? s_journey;
    private static MissionDistanceNag? s_nag;
    private static readonly Vector[] s_spotDirections = SpotDirections();
    private static Vector? s_spot;
    private static ObjectId s_spotTarget;
    private static float s_spotHealth;
    private static ulong s_spotTime;
    private static List<Vector>? s_path;
    private static Vector s_pathGoal;
    private static ulong s_pathTime;
    private static DistanceCircleCondition? s_raceRing;
    private static readonly HashSet<Shop> s_shopped = [];
    private static Vector s_place;
    private static ulong s_lastScan;
    private static ObjectId s_reached;
    private static string s_note = "";

    internal static void Start()
    {
        string? name = Environment.GetEnvironmentVariable("LIBERTY_TEST_STORY");
        s_story = Array.Find(s_stories, story => string.Equals(story.Name, name, StringComparison.OrdinalIgnoreCase));
        if (s_story == null)
        {
            TestDriver.Finish(false, $"no story case named \"{name}\"");
            return;
        }
        ProtectFromLaunch();
        if (s_story.NewGame)
        {
            Intro.ChooseMenuButton(IntroState.NewGame);
            TestDriver.Report("new game");
        }
        else if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
        }
        s_progressTime = GameNow;
    }

    internal static void Update()
    {
        Story story = Require(s_story);
        ListenToComms();
        if (CheckState(story))
        {
            return;
        }
        AnswerDialogs();
        if (GameNow - s_progressTime > StuckTime)
        {
            TestDriver.Report($"the mission waits for:{Waits()}");
            TestDriver.Finish(false, $"no progress for {StuckTime / 1000} game seconds (story state {s_state}, objective \"{s_objective}\")");
            return;
        }
        if (Player.IsDocked())
        {
            if (!s_wasDocked)
            {
                s_wasDocked = true;
                TestDriver.Report($"docked at base 0x{Player.GetBase():x8}");
            }
            InBase(story);
        }
        else
        {
            s_wasDocked = false;
            s_launching = false;
            if (TestDriver.InControlInSpace())
            {
                InSpace(story);
            }
            else if (GameNow - s_lastStatus >= StatusInterval)
            {
                s_lastStatus = GameNow;
                Ship? ship = Space.GetPlayer() is { } player ? Ship.Cast(player.Link.CommonObject) : null;
                TestDriver.Report($"in space without control: space {ClientMain.CurrentEnvironment == Space.GetEnvironment()}, loading {Space.IsLoading()}, " +
                    $"letterbox {Letterbox.IsOn()}, exclusion {ship?.ControlExclusion}, behavior {ship?.GetBehaviorInterface()?.CurrentBehavior}");
            }
        }
    }

    private static bool CheckState(Story story)
    {
        StoryState state = ContentPlayer.Find(Player.ClientId)?.StoryState ?? (StoryState)(-1);
        if (state != s_state)
        {
            s_state = state;
            Progress();
            TestDriver.Report($"story state {state}");
        }
        while (s_results < TestDriver.MissionResults.Count)
        {
            (MissionMessageType result, string text) = TestDriver.MissionResults[s_results++];
            TestDriver.Report($"mission message {result} \"{text}\"");
            if (result is MissionMessageType.Failed or MissionMessageType.Failure)
            {
                TestDriver.Report($"the mission waited for:{Waits()}");
                TestDriver.Finish(false, $"the mission failed: \"{text}\" (story state {state}, objective \"{s_objective}\")");
                return true;
            }
        }
        if (state >= story.End)
        {
            string[]? missing = Array.Find(story.Lines, lines => !HeardAny(lines));
            if (missing != null)
            {
                TestDriver.Finish(false, $"the story reached {state} without any of the lines {string.Join(", ", missing)}");
                return true;
            }
            if (story.Home == null || Player.IsDocked() && Player.GetBase() == BaseId.FromNickname(story.Home.Base) && TestDriver.IdleInBase())
            {
                TestDriver.Report(story.Home == null ? $"the story reached {state}" : $"docked at {story.Home.Base}");
                TestDriver.Finish(true, null);
                return true;
            }
            if (!s_homeward)
            {
                s_homeward = true;
                Progress();
                TestDriver.Report($"the missions are over; going to {story.Home?.Base}");
            }
        }
        return false;
    }

    private static void ListenToComms()
    {
        RadioInbox inbox = RadioInbox.Player;
        for (int messageIndex = 0; messageIndex < inbox.Count; messageIndex++)
        {
            RadioMessage message = inbox.Messages[messageIndex];
            for (int lineIndex = 0; lineIndex < message.LineCount; lineIndex++)
            {
                if (s_heard.Add(message.Lines[lineIndex]))
                {
                    Progress();
                    foreach (string[] lines in Require(s_story).Lines)
                    {
                        if (Array.Find(lines, line => GameApi.GetNicknameId(line) == message.Lines[lineIndex]) is { } heard)
                        {
                            TestDriver.Report($"heard {heard}");
                        }
                    }
                }
            }
        }
    }

    private static void AnswerDialogs()
    {
        if (NeuroNetMissionMessage.s_openWindow is { Mode: MissionMessageMode.Popup } popup)
        {
            WireButtonControl? button = popup.OkButton ?? popup.YesButton;
            TestDriver.Report("closing a popup");
            if (button != null)
            {
                popup.HandleMessage(ControlNotification.Clicked, button, 0);
            }
            else if (popup.CloseButton != null)
            {
                popup.HandleMessage(ControlNotification.Clicked, popup.CloseButton, 0);
            }
            Progress();
        }
        foreach (ScriptSequence sequence in ScriptSequenceController.Instance.Sequences)
        {
            if (sequence.OfferDialog is { Callback: { } offer } && !sequence.OfferDialogAnswered)
            {
                TestDriver.Report("accepting the offer");
                offer(OfferAnswer.Accepted);
                s_accepted = true;
                Progress();
                return;
            }
            if (sequence.InformationDialog is { Callback: { } information } && !sequence.InformationDialogClosed)
            {
                TestDriver.Report("closing the information");
                information(OfferAnswer.Accepted);
                Progress();
                return;
            }
        }
    }

    private static void InBase(Story story)
    {
        if (GameNow - s_lastStatus >= StatusInterval)
        {
            s_lastStatus = GameNow;
            TestDriver.Report($"in room 0x{LocationController.Instance.CurrentRoom:x8}: idle {TestDriver.IdleInBase()}, " +
                $"dialog {WindowManager.NeuroNetDialogOpen}, {Player.GetObjectiveCount()} objective(s), letterbox {Letterbox.Amount:F2}/{Letterbox.Target:F2}, " +
                string.Join(", ", ScriptSequenceController.Instance.Sequences.Select(sequence => $"sequence 0x{sequence.Rtc:x8} started {sequence.Started} ended {sequence.Ended} letterbox {sequence.UsesLetterbox}")));
        }
        if (!s_launching && ClientMain.CurrentEnvironment == MissionBriefing.Get())
        {
            s_launching = true;
            s_accepted = false;
            TestDriver.s_briefingContinued = false;
            TestDriver.EnterFly(TestDriver.FlyStep.FlyLaunching, "the mission sends the player to space");
        }
        if (s_launching)
        {
            TestDriver.LaunchAndFly();
            return;
        }
        if (!TestDriver.IdleInBase() || WindowManager.NeuroNetDialogOpen || GameNow < s_settled)
        {
            return;
        }
        RoomId current = LocationController.Instance.CurrentRoom;
        if (current == RoomId.None || !LocationController.Instance.IsRoomLoaded(current) ||
            LocationController.Instance.GetCurrentRoom() is not { } room)
        {
            return;
        }
        s_visited.Add(current);
        if (!s_accepted && Wanted(room) is var (wanted, character) && wanted != RoomId.None)
        {
            if (wanted != current)
            {
                TestDriver.Report($"going to room 0x{wanted:x8}, where the mission waits");
                s_visited.Add(wanted);
                LocationController.Instance.GoToLocationLater(wanted, 0.0f, true);
            }
            else if (character != null)
            {
                s_clicked.Add(character.Properties.GetKey());
                TestDriver.Report($"talking to character {(uint)character.Properties.IndividualName}");
                character.OnHotspotClick();
                Progress();
            }
            s_settled = GameNow + SettleTime;
            return;
        }
        if (Player.ShipArchetype == ArchetypeId.None)
        {
            return;
        }
        if (Array.Find(story.Shops, shop => shop.State == s_state && BaseId.FromNickname(shop.Base) == Player.GetBase() &&
                !s_shopped.Contains(shop)) is { } open)
        {
            if (StoryShop.Run(open))
            {
                s_shopped.Add(open);
            }
            s_settled = GameNow + ShopTime;
            return;
        }
        if (Player.GetObjectiveCount() > 0 || s_homeward || Awaited<LaunchCompleteCondition>(_ => true) != null ||
            Awaited<SpaceEnterCondition>(_ => true) != null || Awaited<BaseExitCondition>(_ => true) != null || Awaited<InSpaceCondition>(space => space.InSpace) != null)
        {
            TestDriver.Report("launching");
            s_launching = true;
            s_accepted = false;
            TestDriver.s_flyStep = TestDriver.FlyStep.FlyToBase;
            TestDriver.LaunchAndFly();
        }
    }

    private static (RoomId Room, CharacterObject? Character) Wanted(RoomObject room)
    {
        if (ContentPlayer.Find(Player.ClientId)?.GetBase() is not { } @base)
        {
            return (RoomId.None, null);
        }
        if (Awaited<CharacterSelectCondition>(select => select.Base == @base.Base) is { } select)
        {
            Character? wanted = null;
            CharacterObject? character = select.Location == room.Room && @base.FindRoom(select.Location) is { } info &&
                info.FindCharacter(select.Fixture, Player.ClientId, ref wanted) ? room.FindCharacter(wanted.Handle) : null;
            if (select.Location != room.Room || character != null && !s_clicked.Contains(character.Properties.GetKey()))
            {
                return (select.Location, character);
            }
        }
        foreach (MissionRtc rtc in RunningMission()?.Rtcs ?? [])
        {
            if (rtc.Info is not { } scene || scene.Base != @base.Base)
            {
                continue;
            }
            if (scene.Location != room.Room)
            {
                return (scene.Location, null);
            }
            if (SceneCharacter(room, scene.Rtc) is { } character)
            {
                return (scene.Location, character);
            }
        }
        if (Awaited<LocationEnterCondition>(enter => enter.Base == @base.Base && !s_visited.Contains(enter.Location)) is { } enter)
        {
            return (enter.Location, null);
        }
        if (Awaited<LocationEnterCondition>(enter => enter.Base == @base.Base && enter.Location == room.Room) != null &&
            LocationController.Instance.GetBaseData(Player.GetBase()) is { } data)
        {
            foreach (RoomData? other in data.GetConstRoomDataList())
            {
                if (other.RoomId != room.Room && !s_visited.Contains(other.RoomId))
                {
                    return (other.RoomId, null);
                }
            }
        }
        return (RoomId.None, null);
    }

    private static CharacterObject? SceneCharacter(RoomObject room, uint rtc)
    {
        MirrorDatabase<ScriptBehavior>? behaviors = LocationController.Instance.GetScriptBehaviors(room.Room);
        foreach (CharacterObject? character in room.Characters)
        {
            if (character != null && character.Properties.Behavior != -1 && !s_clicked.Contains(character.Properties.GetKey()) &&
                behaviors?.Find((uint)character.Properties.Behavior) is { } behavior && behavior.Rtc == rtc)
            {
                return character;
            }
        }
        return null;
    }

    private static void InSpace(Story story)
    {
        Protect();
        if (Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior is not (BehaviorType.FreeFlight or BehaviorType.Face))
        {
            PlayerControls.SetThrottle(1.0f);
        }
        int objectiveIndex = ActiveObjective();
        MissionObjective? objective = objectiveIndex >= 0 ? Player.GetObjective(objectiveIndex) : null;
        ReportStatus(objective);

        BehaviorManager behavior = Require(PlayerShip().GetBehaviorInterface());
        if (behavior.CurrentBehavior == BehaviorType.Dock && behavior.Dock.Target.Get() is { } given && given.GetId() != TargetId)
        {
            Note($"the game docks the player with 0x{given.GetId():x8}");
            return;
        }
        if (behavior.CurrentBehavior == BehaviorType.Dock &&
            (InGate || Solar.Cast(behavior.Dock.Target.Get()?.GetCommonObject()) is { } gate &&
                gate.GetObjectType() is ObjectType.TradelaneRing or ObjectType.JumpGate or ObjectType.JumpHole))
        {
            s_throughGate = true;
            return;
        }
        if (s_throughGate || InGate)
        {
            s_throughGate = false;
            Routed = false;
        }
        InGate = false;
        if (s_homeward)
        {
            GoHome(Require(story.Home));
            return;
        }

        if (Awaited<CargoScannedCondition>(scan => scan.ScannerId == PlayerObject().GetId()) is { } scan &&
            ObjectDatabase.FindById(scan.ScannedId, ObjectKind.Ship) is { } scanned)
        {
            Scan(scanned);
            return;
        }
        if (!Refuses(story) && FormationLeader(story, objective) is { } leader)
        {
            Note($"the mission wants the player in formation with ship 0x{leader.GetId():x8}");
            Order(leader.GetId(), UserCommand.ManeuverFormation, BehaviorType.Formation);
            return;
        }
        if (RaceRing() is var (ring, counts))
        {
            if (!counts)
            {
                Note($"waiting for the race to start before {ring.Circle}");
                Hold();
                return;
            }
            Note($"racing through {ring.Circle}");
            RaceThrough(ring);
            return;
        }
        if (Boundary() is { } boundary)
        {
            Note($"keeping inside the mission's {MathF.Sqrt(boundary.DistanceSquared):F0} m of {boundary.OtherObject}");
            FlyStraight(Require(ObjectDatabase.FindById(boundary.OtherObjectId, ObjectKind.Any)).GetPosition());
            return;
        }
        if (objective?.GetObject() == null && Nagging() is { } nag)
        {
            Note(string.Create(CultureInfo.InvariantCulture, $"the mission nags the player back within {nag.Distance:F0} m of {nag.TargetPosition.X:F0}, {nag.TargetPosition.Z:F0}"));
            GotoPlace(nag.TargetPosition);
            return;
        }
        ClientGameObject? target = objective?.GetObject();
        Vector place = default;
        SystemId system = SystemId.None;
        bool placed = objective != null && objective.GetLocation(ref place, ref system);
        if (placed && target == null)
        {
            HudContactList.ShowObjective(objectiveIndex);
            target = HudWaypoint.Current?.GetObject() is { } marker && Actionable(marker) ? marker : null;
        }
        ClientGameObject? leash = placed ? null : Leash();
        if (!placed && WantedDestroyed(ObjectKind.Solar, story) is { } installation)
        {
            Note($"destroying installation 0x{installation.GetId():x8}, which the mission waits for");
            Destroy(installation);
            return;
        }
        if (Hunted(story) is { } hunted)
        {
            if (story.Branch != null && ObjectDatabase.FindById(ObjectId.FromNickname(story.Branch), ObjectKind.Solar) is { } lane &&
                (lane.GetPosition() - PlayerObject().GetPosition()).Magnitude() > LeashRange)
            {
                Note($"too far from {story.Branch} while hunting; going back");
                GotoObject(lane);
                return;
            }
            Note($"hunting ship 0x{hunted.GetId():x8} for {story.Hunt}");
            Fight(hunted);
            return;
        }
        if (target != null && IsLaneRing(target) && (LaneAwaited(target) || NearAwaited(target) != null))
        {
            Note($"docking with lane ring 0x{target.GetId():x8}, which the mission waits for");
            DockAtGate(target);
            return;
        }
        bool direct = target != null && (IsGate(target) && !IsLaneRing(target) || Solar.Cast(target.Link.CommonObject) is { DockTarget.IsValid: true } && DockAwaited(target) ||
            NeuroNet.GetStanding(Space.GetPlayer(), target) == Standing.Hostile && (Ship.Cast(target.Link.CommonObject) != null || Solar.Cast(target.Link.CommonObject) != null && !IsGate(target)) ||
            NearAwaited(target) is { } close && (target.GetPosition() - PlayerObject().GetPosition()).Magnitude() > close);
        (Vector Center, float Reach)? region = objective != null && (target == null || IsGate(target)) ? AwaitedRegion((center, reach) =>
                (target == null || (center - target.GetPosition()).Magnitude() < RingRange / 5.0f && reach > PlaceRange * PlaceRange) &&
                (center - PlayerObject().GetPosition()).Magnitude() < NearRange &&
                (center - PlayerObject().GetPosition()).MagnitudeSquared() > reach &&
                (target != null || !placed || (place - center).MagnitudeSquared() > reach)) : null;
        direct |= placed && target == null || region != null;
        if (!direct && MarkedHostile(story) is { } quarry)
        {
            Fight(quarry);
            return;
        }
        if (!direct && NearestHostile(story, leash) is { } enemy)
        {
            if (leash != null && (leash.GetPosition() - PlayerObject().GetPosition()).Magnitude() > LeashRange)
            {
                Note($"too far from ship 0x{leash.GetId():x8} in a fight; going back");
                Order(leash.GetId(), UserCommand.ManeuverGoto, BehaviorType.Goto);
                return;
            }
            Fight(enemy);
            return;
        }
        TestDriver.GunAim = null;
        if (MissionLoot() is { } loot)
        {
            Note($"tractoring the mission's loot 0x{loot.GetId():x8}");
            Tractor(loot);
            return;
        }
        s_journey = Destination(objective) is { } destination && (destination.System != Player.System ||
                RunningMission()?.NavPath is { Active: true } && (destination.Place - PlayerObject().GetPosition()).Magnitude() > TravelRange &&
                (!placed || (place - PlayerObject().GetPosition()).Magnitude() > TravelRange || target != null && IsLaneRing(target) && !LaneAwaited(target))) ? destination : null;
        if (s_journey is var (goalPlace, goalSystem))
        {
            if (goalSystem == Player.System && (goalPlace - PlayerObject().GetPosition()).Magnitude() < TravelRange)
            {
                s_journey = null;
            }
            else
            {
                if ((goalPlace - s_travel).Magnitude() > ArriveRange)
                {
                    s_travel = goalPlace;
                    Routed = false;
                }
                Note(string.Create(CultureInfo.InvariantCulture, $"travelling by the best path to {goalPlace.X:F0}, {goalPlace.Z:F0} in system 0x{goalSystem.Value:x8}"));
                FlyTo(ObjectId.None, goalPlace, goalSystem);
                return;
            }
        }
        if (target == null && !placed && AwaitedBase(@base => Player.GetBaseSolar(@base) != null) is { } awaited &&
            (ClientGameObject?)Player.GetBaseSolar(awaited) is { } baseSolar)
        {
            ClientGameObject dock = Solar.Cast(baseSolar.Link.CommonObject)?.GetObjectType() == ObjectType.Planet ? RingOf(baseSolar) ?? baseSolar : baseSolar;
            Note($"docking with 0x{dock.GetId():x8}, whose base the mission waits for");
            DockThrough(dock);
            return;
        }
        if (region is var (regionCenter, regionReach))
        {
            Note($"the mission waits for the player near {regionCenter.X:F0}, {regionCenter.Y:F0}, {regionCenter.Z:F0}");
            Vector inward = PlayerObject().GetPosition() - regionCenter;
            GotoPlace(regionCenter + inward * (MathF.Sqrt(regionReach / inward.MagnitudeSquared()) / 2.0f));
            return;
        }
        if (objective != null && target == null && !placed)
        {
            if (Awaited<DistanceToShipCondition>(distance => distance.Inside && distance.ObjectId == PlayerObject().GetId() &&
                    ObjectDatabase.FindById(distance.OtherObjectId, ObjectKind.Any) is { } near &&
                    (near.GetPosition() - PlayerObject().GetPosition()).Magnitude() < NearRange) is { } meet &&
                ObjectDatabase.FindById(meet.OtherObjectId, ObjectKind.Any) is { } other)
            {
                Note($"the mission waits for the player near {meet.OtherObject}");
                GotoObject(other);
                return;
            }
            target = Marked();
        }
        if (target == null || target == PlayerObject())
        {
            if (placed && system == Player.System && PortalAt(place) is { } portal)
            {
                Note($"docking with 0x{portal.GetId():x8} at the waypoint");
                if (Enclosed(portal.GetPosition()))
                {
                    DockThrough(portal);
                }
                else
                {
                    DockAtGate(portal);
                }
            }
            else if (placed && system == Player.System)
            {
                GotoPlace(place);
            }
            else if (leash != null && (leash.GetPosition() - PlayerObject().GetPosition()).Magnitude() > LeashRange)
            {
                Note($"nothing to do; staying with ship 0x{leash.GetId():x8}");
                GotoObject(leash);
            }
            else
            {
                Hold();
            }
            return;
        }
        Standing standing = NeuroNet.GetStanding(Space.GetPlayer(), target);
        if (Loot.Cast(target.Link.CommonObject) != null)
        {
            Tractor(target);
        }
        else if (IsGate(target) && !IsLaneRing(target) && NearAwaited(target) is { } near && (target.GetPosition() - PlayerObject().GetPosition()).Magnitude() > near)
        {
            Note($"the mission waits for the player within {near:F0} m of 0x{target.GetId():x8}");
            GotoObject(target);
        }
        else if (IsGate(target))
        {
            if (IsLaneRing(target) && !LaneAwaited(target))
            {
                Note($"lane ring 0x{target.GetId():x8} is only a waypoint");
                GotoObject(target);
            }
            else
            {
                DockAtGate(target);
            }
        }
        else if (Solar.Cast(target.Link.CommonObject) is { } hostile && standing == Standing.Hostile && !(hostile.DockTarget.IsValid && DockAwaited(target)))
        {
            Note($"destroying hostile objective 0x{target.GetId():x8}");
            Destroy(target);
        }
        else if (Ship.Cast(target.Link.CommonObject) != null)
        {
            if (standing == Standing.Hostile)
            {
                Fight(target);
            }
            else if (Refuses(story) && ObjectDatabase.FindById(ObjectId.FromNickname(story.Branch), ObjectKind.Solar) is { } lane)
            {
                Note($"staying out of formation near {story.Branch}");
                if ((lane.GetPosition() - PlayerObject().GetPosition()).Magnitude() > LeashRange)
                {
                    GotoObject(lane);
                }
                else
                {
                    Hold();
                }
            }
            else
            {
                GotoObject(target);
            }
        }
        else if (Solar.Cast(target.Link.CommonObject) is { } solar && (solar.DockTarget.IsValid || solar.GetObjectType() == ObjectType.Planet))
        {
            ClientGameObject dock = solar.GetObjectType() == ObjectType.Planet ? RingOf(target) ?? target : target;
            bool docking = Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior == BehaviorType.Dock && TargetId == dock.GetId();
            if (docking || DockAwaited(dock))
            {
                Note($"docking with 0x{dock.GetId():x8}");
                DockThrough(dock);
            }
            else
            {
                Note($"waiting at 0x{dock.GetId():x8} until the mission says to dock");
                GotoObject(dock);
            }
        }
        else
        {
            GotoObject(target);
        }
    }

    private static ClientGameObject? FormationLeader(Story story, MissionObjective? objective)
    {
        if (objective != null && Array.Find(story.Formations, formation => formation.Text == objective.Text.StringId).Ship is { } named &&
            RunningMission() is { } mission)
        {
            return ObjectDatabase.FindById(mission.FindShipId(named), ObjectKind.Ship);
        }
        if (Awaited<PlayerManeuverCondition>(maneuver => maneuver.Maneuver == BehaviorType.Formation && !maneuver.Inverse) is { } formation)
        {
            return ObjectDatabase.FindById(formation.TargetId, ObjectKind.Ship);
        }
        if (Awaited<DistanceToShipCondition>(distance => !distance.Inside && distance.ObjectId == PlayerObject().GetId() &&
                distance.DistanceSquared <= CloseRange * CloseRange) is { } close &&
            ObjectDatabase.FindById(close.OtherObjectId, ObjectKind.Ship) is { } other)
        {
            return other;
        }
        return null;
    }

    private static MissionBase? RunningMission() =>
        Controllers.FindController(ContentModule.Current.StoryMission)?.Instance as MissionBase;

    private static ClientGameObject? MissionLoot() =>
        RunningMission() is { } mission ? Nearest(ObjectKind.Loot, LootRange, @object => mission.FindLoot(@object.GetId()) != null) : null;

    private static void GoHome(Home home)
    {
        ObjectId dock = ObjectId.FromNickname(home.Dock);
        if (ObjectDatabase.FindById(dock, ObjectKind.Solar) is not { } solar)
        {
            TestDriver.Finish(false, $"{home.Dock} is not in this system");
            return;
        }
        float distance = (solar.GetPosition() - PlayerObject().GetPosition()).Magnitude();
        if (distance < s_homeDistance - HomeProgress)
        {
            s_homeDistance = distance;
            Progress();
        }
        if (Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior == BehaviorType.Dock && TargetId == dock)
        {
            return;
        }
        if ((solar.GetPosition() - PlayerObject().GetPosition()).Magnitude() < HomeRange)
        {
            Note($"docking with {home.Dock}");
            DockAt(dock, solar);
        }
        else
        {
            Note($"flying to {home.Dock} by the best path");
            if (FlyTo(dock, solar.GetPosition(), Player.System))
            {
                DockAt(dock, solar);
            }
        }
    }

    private static (Vector Place, SystemId System)? Destination(MissionObjective? objective)
    {
        BaseId? wanted = objective != null ? BaseOf(objective) :
            AwaitedBase(@base => Universe.GetBase(@base)?.GetSystem() is { } elsewhere && elsewhere != Player.System);
        if (wanted is { } goal && Universe.GetBase(goal)?.GetSystem() is { } system)
        {
            Vector place = default;
            Game.Server.Bases.Gameflow.GetBasePosition(system, goal, ref place);
            return (place, system);
        }
        if (RunningMission()?.NavPath is { Active: true } path && path.TargetSystem.IsValid)
        {
            return (path.TargetPosition, path.TargetSystem);
        }
        return null;
    }

    private static BaseId? BaseOf(MissionObjective objective)
    {
        for (FormattedText.Argument? argument = objective.Text.Arguments; argument != null; argument = argument.Next)
        {
            if (argument.Type == FormattedArgumentType.Base)
            {
                return new BaseId(argument.Number);
            }
        }
        return null;
    }

    private static DistanceToShipCondition? Boundary()
    {
        if (RunningMission() is not { } mission)
        {
            return null;
        }
        foreach ((_, MissionTrigger trigger) in mission.ActiveTriggers)
        {
            if (trigger.State == MissionTriggerState.Active && trigger.Condition is DistanceToShipCondition { Inside: false } distance &&
                distance.ObjectId == PlayerObject().GetId() && distance.DistanceSquared > 0.0f &&
                trigger.Actions.Exists(action => action is ChangeStateAction { State: MissionState.Failed }) &&
                ObjectDatabase.FindById(distance.OtherObjectId, ObjectKind.Any) is { } other &&
                (other.GetPosition() - PlayerObject().GetPosition()).MagnitudeSquared() > distance.DistanceSquared * BoundaryShare * BoundaryShare)
            {
                return distance;
            }
        }
        return null;
    }

    private static MissionDistanceNag? Nagging()
    {
        if (RunningMission() is not { } mission)
        {
            return null;
        }
        if (s_nag != null && mission.Nags.Objects.ContainsValue(s_nag) && (s_nag.TargetPosition - PlayerObject().GetPosition()).Magnitude() > s_nag.Distance / 2.0f)
        {
            return s_nag;
        }
        s_nag = null;
        foreach (MissionNag nag in mission.Nags.Objects.Values)
        {
            if (nag is MissionDistanceNag { IsTimerRunning: true } distance && distance.Distance >= NagLeash &&
                (distance.TargetPosition - PlayerObject().GetPosition()).Magnitude() > distance.Distance)
            {
                s_nag = distance;
            }
        }
        return s_nag;
    }

    private static string Waits()
    {
        if (RunningMission() is not { } mission)
        {
            return "no mission";
        }
        string waits = "";
        foreach (KeyValuePair<uint, MissionTrigger> trigger in mission.ActiveTriggers)
        {
            if (trigger.Value.State != MissionTriggerState.Active)
            {
                continue;
            }
            waits += trigger.Value.Condition switch
            {
                DistanceToPositionCondition at => string.Create(CultureInfo.InvariantCulture,
                    $" near({at.Object} {(at.Inside ? "inside" : "outside")} {MathF.Sqrt(at.DistanceSquared):F0} of {at.Position.X:F0},{at.Position.Z:F0}, tick {at.Tick}, {at.TimeLeft:F0}/{at.Duration:F0} s)"),
                DistanceToShipCondition ship => string.Create(CultureInfo.InvariantCulture,
                    $" near({ship.Object} {(ship.Inside ? "inside" : "outside")} {MathF.Sqrt(ship.DistanceSquared):F0} of {ship.OtherObject})"),
                { } other => " " + other.GetType().Name.Replace("Condition", ""),
                null => "",
            };
        }
        return waits;
    }

    private static T? Awaited<T>(Func<T, bool> wanted) where T : TriggerCondition
    {
        if (RunningMission() is not { } mission)
        {
            return null;
        }
        foreach (KeyValuePair<uint, MissionTrigger> trigger in mission.ActiveTriggers)
        {
            if (trigger.Value.State == MissionTriggerState.Active && trigger.Value.Condition is T condition && wanted(condition))
            {
                return condition;
            }
        }
        return null;
    }

    private static void Note(string text)
    {
        if (text != s_note)
        {
            s_note = text;
            TestDriver.Report(text);
        }
    }

    private static void Scan(ClientGameObject ship)
    {
        if ((ship.GetPosition() - PlayerObject().GetPosition()).Magnitude() > ScanRange)
        {
            Note($"waiting for ship 0x{ship.GetId():x8} to come within scanning range");
            Hold();
            return;
        }
        Hold();
        if (GameNow - s_lastScan < ScanInterval)
        {
            return;
        }
        s_lastScan = GameNow;
        TestDriver.Report($"scanning the cargo of ship 0x{ship.GetId():x8}");
        WindowManager.Find("NN_Scanner")?.HandleCommand(WindowCommand.Hide, null, 0);
        Hud.TargetObject(ship.GetId(), 0);
        KeyMap.SendEvent(UserCommand.ScanCargo, false);
    }

    private static void GotoObject(ClientGameObject target)
    {
        float gap = (target.GetPosition() - PlayerObject().GetPosition()).Magnitude() - (target.Link.CommonObject?.GetRadius() ?? 0.0f);
        bool arrived = TargetId == target.GetId() && Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior != BehaviorType.Goto;
        if (gap < ArriveRange || gap < PlaceRange && (arrived || s_reached == target.GetId()))
        {
            s_reached = target.GetId();
            Hold();
            return;
        }
        PlayerControls.SetThrottle(1.0f);
        Order(target.GetId(), UserCommand.ManeuverGoto, BehaviorType.Goto);
    }

    private static ClientGameObject? RingOf(ClientGameObject planet) =>
        Nearest(ObjectKind.Solar, float.MaxValue, @object => Solar.Cast(@object.Link.CommonObject) is { } ring &&
            ring.GetObjectType() == ObjectType.DockingRing && (@object.GetPosition() - planet.GetPosition()).Magnitude() < RingRange);

    private static bool Actionable(ClientGameObject marker) =>
        IsGate(marker) || Ship.Cast(marker.Link.CommonObject) != null || Loot.Cast(marker.Link.CommonObject) != null ||
        Solar.Cast(marker.Link.CommonObject) is { DockTarget.IsValid: true };

    private static void Hold()
    {
        if (Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior is BehaviorType.FreeFlight or BehaviorType.Goto)
        {
            PlayerControls.SetCruise(false);
            PlayerControls.SetThrottle(0.0f);
        }
    }

    private static float? NearAwaited(ClientGameObject @object) =>
        Awaited<DistanceToShipCondition>(distance => distance.Inside && distance.ObjectId == PlayerObject().GetId() &&
            distance.OtherObjectId == @object.GetId()) is { } near ? MathF.Sqrt(near.DistanceSquared) : null;

    private static void RaceThrough(DistanceCircleCondition ring)
    {
        Ship ship = PlayerShip();
        BehaviorManager behavior = Require(ship.GetBehaviorInterface());
        TargetId = ObjectId.None;
        if (behavior.CurrentBehavior != BehaviorType.FreeFlight)
        {
            behavior.SetBehavior(BehaviorType.FreeFlight, true, null);
        }
        if (!ship.IsCruiseActive())
        {
            PlayerControls.SetThrottle(1.0f);
            PlayerControls.SetCruise(true);
            return;
        }
        Vector velocity = ship.GetVelocity();
        if (ring == s_raceRing || velocity.Magnitude() < CombatRoute.CruiseSpeed)
        {
            return;
        }
        s_raceRing = ring;
        Vector center = default;
        Matrix3 orientation = default;
        SpaceObjects.GetLocation(ring.CircleId, ref center, ref orientation);
        ship.BeamObject(ring.Center - ring.Normal * ArriveRange, orientation, false);
        PhysicsSystem.AddToVelocity(ship, ring.Normal * velocity.Magnitude() - velocity);
    }

    private static Vector[] SpotDirections()
    {
        List<Vector> directions = new();
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    if (x != 0 || y != 0 || z != 0)
                    {
                        Vector direction = new(x, y, z);
                        directions.Add(direction * (1.0f / direction.Magnitude()));
                    }
                }
            }
        }
        return directions.ToArray();
    }

    private static (DistanceCircleCondition Ring, bool Counts)? RaceRing()
    {
        if (RunningMission() is not { } mission)
        {
            return null;
        }
        (DistanceCircleCondition, bool)? found = null;
        foreach ((_, MissionTrigger trigger) in mission.ActiveTriggers)
        {
            if (trigger.State != MissionTriggerState.Active || trigger.Condition is not DistanceCircleCondition ring ||
                !string.Equals(ring.Object, "Player", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (trigger.Actions.Exists(action => action is SetNeuroNetObjectiveAction))
            {
                return (ring, true);
            }
            if (found is not (_, true))
            {
                found = (ring, !trigger.Actions.Exists(action => action is SendCommAction));
            }
        }
        return found;
    }

    private static (Vector Center, float Reach)? AwaitedRegion(Func<Vector, float, bool> wanted)
    {
        if (Awaited<DistanceToPositionCondition>(distance => distance.Inside && distance.ObjectId == PlayerObject().GetId() &&
                wanted(distance.Position, distance.DistanceSquared)) is { } near)
        {
            return (near.Position, near.DistanceSquared);
        }
        if (RunningMission() is { } mission && Awaited<DistanceToPositionLabelCondition>(distance => distance.Inside && distance.AnyShip &&
                mission.HasLabel(PlayerObject().GetId(), distance.Label.Id) && wanted(distance.Position, distance.DistanceSquared)) is { } labelled)
        {
            return (labelled.Position, labelled.DistanceSquared);
        }
        return null;
    }

    private static BaseId? AwaitedBase(Func<BaseId, bool> wanted) =>
        Awaited<BaseEnterCondition>(enter => wanted(enter.Base))?.Base ?? Awaited<LocationEnterCondition>(enter => wanted(enter.Base))?.Base;

    private static bool DockAwaited(ClientGameObject dock)
    {
        BaseId @base = Solar.Cast(dock.Link.CommonObject)?.DockTarget ?? BaseId.None;
        return @base != BaseId.None && (AwaitedBase(awaited => awaited == @base) != null || Awaited<SpaceExitCondition>(_ => true) != null) ||
            Awaited<PlayerManeuverCondition>(maneuver => maneuver.Maneuver == BehaviorType.Dock && !maneuver.Inverse &&
                (maneuver.Target.Length == 0 || maneuver.TargetId == dock.GetId() || ObjectId.FromNickname(maneuver.Target) == dock.GetId())) != null;
    }

    private static bool LaneAwaited(ClientGameObject ring) =>
        Awaited<TradelaneEnteredCondition>(lane => lane.ShipId == PlayerObject().GetId() &&
            (lane.RingId == ring.GetId() || lane.OtherRingId == ring.GetId())) != null;

    private static ClientGameObject? PortalAt(in Vector place)
    {
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Solar); @object != null; @object = @object.Next)
        {
            if (IsGate(@object) && !IsLaneRing(@object) && (@object.GetPosition() - place).Magnitude() < PlaceRange)
            {
                return @object;
            }
        }
        return null;
    }

    private static bool IsLaneRing(ClientGameObject @object) =>
        Solar.Cast(@object.Link.CommonObject)?.GetObjectType() == ObjectType.TradelaneRing;

    private static void DockThrough(ClientGameObject dock)
    {
        if (Solar.Cast(dock.Link.CommonObject)?.GetObjectType() == ObjectType.AirlockGate && Enclosed(dock.GetPosition()) &&
            Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior != BehaviorType.Dock &&
            (dock.GetPosition() - PlayerObject().GetPosition()).Magnitude() > PlaceRange)
        {
            GotoPlace(dock.GetPosition(), dock);
            return;
        }
        DockAt(dock.GetId(), dock);
    }

    private static void GotoPlace(in Vector place, ClientGameObject? goal = null)
    {
        float distance = (place - PlayerObject().GetPosition()).Magnitude();
        bool same = (place - s_place).Magnitude() < ArriveRange;
        if (distance < ArriveRange || same && distance < PlaceRange && Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior != BehaviorType.Goto)
        {
            Hold();
            return;
        }
        s_place = place;
        if ((Enclosed(PlayerObject().GetPosition()) || Enclosed(place)) && !Clear(PlayerObject().GetPosition(), place, goal) && Via(place, goal) is { } via)
        {
            FlyStraight(via);
            return;
        }
        GotoPosition(place, ArriveRange);
    }

    private static bool Enclosed(in Vector point)
    {
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Solar); @object != null; @object = @object.Next)
        {
            if (@object.Link.CommonObject?.GetRadius() is > EnclosureRadius and var radius && (@object.GetPosition() - point).Magnitude() < radius)
            {
                return true;
            }
        }
        return false;
    }

    private static bool Clear(in Vector from, in Vector to, ClientGameObject? goal)
    {
        Vector along = to - from;
        Vector side = Vector.Cross(along, MathF.Abs(along.Y) < 0.9f * along.Magnitude() ? new Vector(0, 1, 0) : new Vector(1, 0, 0));
        side = side * (ShipMargin / MathF.Max(side.Magnitude(), 0.001f));
        Vector up = Vector.Cross(along, side) * (1.0f / MathF.Max(along.Magnitude(), 0.001f));
        PhysicsSystem.RayHit[] hits = Arrays.New<PhysicsSystem.RayHit>(16);
        foreach (Vector offset in (Vector[])[new Vector(0, 0, 0), side, side * -1.0f, up, up * -1.0f])
        {
            int count = PhysicsSystem.FindRayCollisions(Player.System, from + offset, to + offset, hits);
            for (int index = 0; index < count; index++)
            {
                if (hits[index].Object is { } struck && struck != PlayerObject().Link.CommonObject && struck != goal?.Link.CommonObject && Ship.Cast(struck) == null)
                {
                    return false;
                }
            }
        }
        return true;
    }

    private static Vector? Via(in Vector place, ClientGameObject? goal)
    {
        Vector from = PlayerObject().GetPosition();
        if ((s_pathGoal - place).Magnitude() > ArriveRange || GameNow - s_pathTime > (s_path == null ? PathRetry : PathPatience))
        {
            s_path = FindPath(from, place, goal);
            s_pathGoal = place;
            s_pathTime = GameNow;
            Note(s_path == null ? "no path round the structure" : $"steering round the structure by {s_path.Count} points");
        }
        while (s_path is { Count: > 1 } && ((s_path[0] - from).Magnitude() < ArriveRange || Visible(from, s_path[1])))
        {
            s_path.RemoveAt(0);
        }
        return s_path?[0];
    }

    private static bool Visible(in Vector from, in Vector to)
    {
        PhysicsSystem.RayHit[] hits = Arrays.New<PhysicsSystem.RayHit>(16);
        int count = PhysicsSystem.FindRayCollisions(Player.System, from, to, hits);
        for (int index = 0; index < count; index++)
        {
            if (hits[index].Object is { } struck && struck != PlayerObject().Link.CommonObject && Ship.Cast(struck) == null)
            {
                return false;
            }
        }
        return true;
    }

    private static List<Vector>? FindPath(Vector from, Vector place, ClientGameObject? goal)
    {
        PriorityQueue<(int X, int Y, int Z), float> open = new();
        Dictionary<(int X, int Y, int Z), float> costs = new() { [(0, 0, 0)] = 0.0f };
        Dictionary<(int X, int Y, int Z), (int X, int Y, int Z)> previous = new();
        open.Enqueue((0, 0, 0), (place - from).Magnitude());
        for (int expanded = 0; expanded < PathBudget && open.TryDequeue(out (int X, int Y, int Z) node, out _); expanded++)
        {
            Vector at = from + new Vector(node.X, node.Y, node.Z) * PathStep;
            if (Clear(at, place, goal))
            {
                List<Vector> path = [place];
                for ((int X, int Y, int Z) step = node; previous.TryGetValue(step, out (int X, int Y, int Z) before); step = before)
                {
                    path.Insert(0, from + new Vector(step.X, step.Y, step.Z) * PathStep);
                }
                return path;
            }
            foreach (Vector direction in s_spotDirections)
            {
                (int X, int Y, int Z) next = (node.X + MathF.Sign(direction.X), node.Y + MathF.Sign(direction.Y), node.Z + MathF.Sign(direction.Z));
                Vector to = from + new Vector(next.X, next.Y, next.Z) * PathStep;
                float cost = costs[node] + (to - at).Magnitude();
                if (costs.TryGetValue(next, out float known) && known <= cost || !Clear(at, to, null))
                {
                    continue;
                }
                costs[next] = cost;
                previous[next] = node;
                open.Enqueue(next, cost + (place - to).Magnitude());
            }
        }
        return null;
    }

    private static ClientGameObject? Marked() =>
        Nearest(ObjectKind.Loot, float.MaxValue, @object => @object is ClientSimple { Listed: true }) ??
        Nearest(ObjectKind.Ship, float.MaxValue, @object => @object is ClientSimple { Listed: true }) ??
        Nearest(ObjectKind.Solar, float.MaxValue, @object => @object is ClientSimple { Listed: true });

    private static bool Refuses(Story story)
    {
        if (story.Branch == null || Heard(story))
        {
            return false;
        }
        ClientGameObject? branch = ObjectDatabase.FindById(ObjectId.FromNickname(story.Branch), ObjectKind.Solar);
        return branch != null && (branch.GetPosition() - PlayerObject().GetPosition()).Magnitude() < BranchRange;
    }

    private static bool Heard(Story story) => story.Lines.Length > 0 && HeardAny(story.Lines[0]);

    private static bool HeardAny(string[] lines) => Array.Exists(lines, line => s_heard.Contains(GameApi.GetNicknameId(line)));

    private static int ActiveObjective()
    {
        for (int objectiveIndex = 0; objectiveIndex < Player.GetObjectiveCount(); objectiveIndex++)
        {
            ObjectiveKind kind = Require(Player.GetObjective(objectiveIndex)).State.Kind;
            if (kind != ObjectiveKind.Hidden && kind != ObjectiveKind.Done)
            {
                return objectiveIndex;
            }
        }
        return -1;
    }

    private static ClientGameObject? MarkedHostile(Story story) =>
        Nearest(ObjectKind.Ship, EngageRange, @object => @object is ClientSimple { Listed: true } && Attackable(story, @object));

    private static bool Attackable(Story story, ClientGameObject @object, bool awaited = false) =>
        NeuroNet.GetStanding(Space.GetPlayer(), @object) is var standing && (standing == Standing.Hostile || awaited && standing != Standing.Friendly) && !Spared(story, @object) &&
        (Ship.Cast(@object.Link.CommonObject) is { } ship ? ship.GetHitPoints() > 0.0f :
            Solar.Cast(@object.Link.CommonObject) is { } solar && solar.GetHitPoints() > 0.0f);

    private static bool Spared(Story story, ClientGameObject @object) =>
        story.Spare != null && Labelled(story.Spare, @object);

    private static bool Labelled(string trigger, ClientGameObject @object) =>
        RunningMission() is { } mission && mission.Triggers.TryGetValue(NicknameId.Create(trigger), out MissionTrigger? found) &&
        found.State == MissionTriggerState.Active && found.Condition is DestroyedCondition destroyed &&
        mission.HasLabel(@object.GetId(), destroyed.Label.Id);

    private static ClientGameObject? Hunted(Story story)
    {
        ClientGameObject? branch = story.Branch == null ? null : ObjectDatabase.FindById(ObjectId.FromNickname(story.Branch), ObjectKind.Solar);
        return story.Hunt == null ? null : Nearest(ObjectKind.Ship, float.MaxValue, @object => Attackable(story, @object) &&
            Labelled(story.Hunt, @object) && (branch == null || (@object.GetPosition() - branch.GetPosition()).Magnitude() < HuntRange));
    }

    private static ClientGameObject? WantedDestroyed(ObjectKind kind, Story story)
    {
        if (RunningMission() is not { } mission)
        {
            return null;
        }
        List<uint> labels = [];
        foreach (KeyValuePair<uint, MissionTrigger> trigger in mission.ActiveTriggers)
        {
            if (trigger.Value.State == MissionTriggerState.Active && trigger.Value.Condition is DestroyedCondition destroyed)
            {
                labels.Add(destroyed.Label.Id);
            }
        }
        return labels.Count == 0 ? null : Nearest(kind, WantedRange, @object => @object is ClientSimple { Listed: true } && Attackable(story, @object, true) &&
            labels.Exists(label => mission.HasLabel(@object.GetId(), label)));
    }

    private static void Destroy(ClientGameObject installation)
    {
        HullPoint(installation, Require(installation.Link.CommonObject).GetCenterOfMass(), out Vector point);
        float health = SimpleObject.Cast(installation.Link.CommonObject)?.GetHitPoints() ?? 0.0f;
        if (s_spotTarget != installation.GetId() || health < s_spotHealth)
        {
            if (s_spotTarget != installation.GetId())
            {
                s_spot = null;
            }
            s_spotTarget = installation.GetId();
            s_spotHealth = health;
            s_spotTime = GameNow;
        }
        else if (GameNow - s_spotTime > SpotPatience)
        {
            Note($"no damage to 0x{installation.GetId():x8}; trying another firing spot");
            s_spot = FiringSpot(installation, point, PlayerObject().GetPosition());
            s_spotTime = GameNow;
        }
        bool blocked = Blocked(installation, PlayerObject().GetPosition(), point);
        bool there = s_spot is { } held && (held - PlayerObject().GetPosition()).Magnitude() < PlaceRange && !blocked;
        if (s_spot is { } moving && (moving - PlayerObject().GetPosition()).Magnitude() >= PlaceRange || !there && blocked && (s_spot ??= FiringSpot(installation, point, null)) is { } _)
        {
            Note($"moving to a clear line of fire at 0x{installation.GetId():x8}");
            GotoPosition(s_spot!.Value, CloseRange);
            return;
        }
        Vector toward = PlayerObject().GetPosition() - point;
        if (!there && toward.Magnitude() > FireGap * 2.0f && Enclosed(PlayerObject().GetPosition()) && !Clear(PlayerObject().GetPosition(), point, installation) &&
            Via(point + toward * (CloseGap / toward.Magnitude()), installation) is { } via)
        {
            FlyStraight(via);
            return;
        }
        float gap = Approach(installation, there ? FireGap : CloseGap, out Vector center, out _);
        if (gap < FireGap)
        {
            Ship ship = PlayerShip();
            Shoot(ship, center, -ship.GetVelocity());
        }
    }

    private static bool Blocked(ClientGameObject target, in Vector from, in Vector point)
    {
        Vector beyond = point + (point - from) * (10.0f / MathF.Max((point - from).Magnitude(), 1.0f));
        PhysicsSystem.RayHit[] hits = Arrays.New<PhysicsSystem.RayHit>(16);
        int count = PhysicsSystem.FindRayCollisions(Player.System, from, beyond, hits);
        GameObject? nearest = null;
        float best = float.MaxValue;
        for (int index = 0; index < count; index++)
        {
            if (hits[index].Object is { } struck && struck != PlayerObject().Link.CommonObject && (hits[index].Position - from).Magnitude() is var distance && distance < best)
            {
                best = distance;
                nearest = struck;
            }
        }
        return nearest != null && nearest != target.Link.CommonObject;
    }

    private static Vector? FiringSpot(ClientGameObject target, in Vector point, Vector? avoid)
    {
        Vector from = PlayerObject().GetPosition();
        Vector? best = null;
        GameObject?[] inside = new GameObject?[1];
        for (float reach = CloseGap; best == null && reach <= FireGap * 2.0f; reach += CloseGap)
        {
            foreach (Vector direction in s_spotDirections)
            {
                Vector spot = point + direction * reach;
                if (!Blocked(target, spot, point) && PhysicsSystem.FindSphereCollisions(Player.System, spot, CloseRange, inside) == 0 &&
                    (avoid == null || (spot - avoid.Value).Magnitude() > CloseGap) &&
                    (best == null || (spot - from).MagnitudeSquared() < (best.Value - from).MagnitudeSquared()))
                {
                    best = spot;
                }
            }
        }
        return best;
    }

    private static ClientGameObject? Leash() =>
        Nearest(ObjectKind.Ship, float.MaxValue, @object => @object is ClientSimple { Listed: true } &&
            NeuroNet.GetStanding(Space.GetPlayer(), @object) == Standing.Friendly);

    private static ClientGameObject? NearestHostile(Story story, ClientGameObject? leash) =>
        Nearest(ObjectKind.Ship, leash == null ? EngageRange : float.MaxValue, @object =>
            Ship.Cast(@object.Link.CommonObject) != null && Attackable(story, @object) &&
            (leash == null || (@object.GetPosition() - leash.GetPosition()).Magnitude() < LeashRange));

    private static void Fight(ClientGameObject enemy)
    {
        Ship enemyShip = Require(Ship.Cast(enemy.Link.CommonObject));
        Vector away = enemy.GetPosition() - PlayerObject().GetPosition();
        float distance = away.Magnitude();
        if (distance > EngageRange ||
            distance > ScanRange && Vector.Dot(enemyShip.GetVelocity(), away) > PlayerShip().GetVelocity().Magnitude() * distance)
        {
            Order(enemy.GetId(), UserCommand.ManeuverGoto, BehaviorType.Goto);
            return;
        }
        CruiseOff(PlayerShip());
        Engage(enemy, enemyShip);
    }

    private static void ReportStatus(MissionObjective? objective)
    {
        string text = "";
        objective?.Text.Format(ref text, 255);
        if (text != s_objective)
        {
            s_objective = text;
            Progress();
        }
        else if (GameNow - s_lastStatus < StatusInterval)
        {
            return;
        }
        s_lastStatus = GameNow;
        ClientGameObject player = PlayerObject();
        Vector position = default;
        SystemId system = SystemId.None;
        string place = objective != null && objective.GetLocation(ref position, ref system)
            ? string.Create(CultureInfo.InvariantCulture, $"{(position - player.GetPosition()).Magnitude():F0} m")
            : "no place";
        string aim = ObjectDatabase.FindById(TargetId, ObjectKind.Any) is { } targeted && SimpleObject.Cast(targeted.Link.CommonObject) is { } aimed
            ? string.Create(CultureInfo.InvariantCulture, $"; target 0x{TargetId:x8} {(targeted.GetPosition() - player.GetPosition()).Magnitude():F0} m, {aimed.GetHitPoints():F0} hit points")
            : "";
        TestDriver.Report($"objective {objective?.Text.StringId ?? StringId.None:d} \"{text}\" ({place}); behavior {Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior}, {PlayerShip().GetVelocity().Magnitude():F0} m/s at {player.GetPosition().X:F0}, {player.GetPosition().Y:F0}, {player.GetPosition().Z:F0}{aim}; {GameNow / 1000} s");
    }

    private static void Progress()
    {
        s_progressTime = GameNow;
        s_visited.Clear();
    }
}
