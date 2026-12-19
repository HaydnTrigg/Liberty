using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content;
using Liberty.Game.Server;
using Liberty.Game.Server.Space;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class MissionRunRoute
{
    public static readonly TestRoute Route = new() { Name = "mission-run", SkipsMenu = true, Start = Start, Update = Update };

    public enum Phase
    {
        Arrive,

        Accept,

        Launch,

        Mission,

        Return,
    }

    private const float EngageRange = 5000.0f;

    private const float CloseGap = 300.0f, FireGap = 500.0f, MissileGap = 1000.0f;

    private const ulong MissileInterval = 1000;

    private static ulong s_lastMissile;

    private const StringId DestroyLootText = (StringId)327754, TractorLootText = (StringId)327755, ReturnLootText = (StringId)327756;

    private const ulong StatusInterval = 10000, AnswerTime = 15000, DeathViewTime = 3000;

    private static Phase s_phase;
    private static Destination s_home;
    private static uint s_offerKey;
    private static int s_kills;
    private static ulong s_lastStatus, s_phaseStart;
    private static string s_objective = "";
    private static bool s_dying;
    private static List<ArchetypeId>? s_criticalLoot;
    private static ObjectId s_lootId;
    private static ulong s_diedAt;

    private static MissionKind? WantedKind =>
        int.TryParse(Environment.GetEnvironmentVariable("LIBERTY_TEST_MISSION_TYPE"), out int number)
            ? (MissionKind)(number - 1)
            : null;

    internal static void Start()
    {
        if (!Destination.TryRead(out s_home))
        {
            TestDriver.Finish(false, "the base is not set");
            return;
        }
        if (WantedKind is MissionKind type)
        {
            int.TryParse(Environment.GetEnvironmentVariable("LIBERTY_TEST_SEED"), out int seed);
            VendorMissions.ForceMission(type, seed);
            TestDriver.Report($"the job board offers a mission of type {type}, seed {seed}");
        }
        s_dying = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LIBERTY_TEST_DIE"));
        if (!s_dying)
        {
            ProtectFromLaunch();
        }
        Enter(Phase.Arrive);
    }

    internal static void Update()
    {
        if (s_dying && TestDriver.Died)
        {
            if (s_diedAt == 0)
            {
                s_diedAt = GameNow;
                TestDriver.Report("the ship is destroyed");
            }
            else if (GameNow - s_diedAt > DeathViewTime)
            {
                TestDriver.Finish(true, null);
            }
            return;
        }
        switch (s_phase)
        {
            case Phase.Arrive:
                if (DockingRoute.Dock(s_home))
                {
                    TestDriver.Report("docked at the base");
                    Enter(Phase.Accept);
                }
                break;

            case Phase.Accept:
                Accept();
                break;

            case Phase.Launch:
                if (TestDriver.LaunchAndFly())
                {
                    Enter(Phase.Mission);
                }
                break;

            case Phase.Mission:
                FlyMission();
                break;

            case Phase.Return:
                if (TestDriver.IdleInBase())
                {
                    TestDriver.Finish(true, null);
                }
                else if (TestDriver.InControlInSpace())
                {
                    Protect();
                    if (Stuck())
                    {
                        TestDriver.Finish(false, "the ship has stopped moving on the way back");
                        return;
                    }
                    ReportStatus(null);
                    ReturnToBase();
                }
                break;
        }
    }

    private static void Enter(Phase phase)
    {
        s_phase = phase;
        s_phaseStart = GameNow;
        Moved();
    }

    private static void Accept()
    {
        MirrorDatabase<MissionVendorProperties>? missions =
            TestDriver.IdleInBase() ? LocationController.Instance.GetMissions(Player.GetBase()) : null;
        if (s_offerKey != 0)
        {
            if (missions?.Find(s_offerKey) == null && Player.GetObjectiveCount() > 0)
            {
                TestDriver.Report($"the mission started, {Player.GetObjectiveCount()} objective(s)");
                Enter(Phase.Launch);
            }
            else if (GameNow - s_phaseStart > AnswerTime)
            {
                TestDriver.Finish(false, "the accepted mission did not start");
            }
            return;
        }

        int count = missions?.Count() ?? 0;
        if (count == 0)
        {
            if (GameNow - s_phaseStart > AnswerTime)
            {
                string? wantedType = Environment.GetEnvironmentVariable("LIBERTY_TEST_MISSION_TYPE");
                TestDriver.Finish(false, !string.IsNullOrEmpty(wantedType) ? $"no mission of type {wantedType} could be made at this base" :
                    $"the job board has no missions (reason {(int)NeuroNetMissionVendor.EmptyReason})");
            }
            return;
        }
        string offered = "";
        List<int> wanted = [];
        MissionKind? type = WantedKind;
        for (int offerIndex = 0; offerIndex < count; offerIndex++)
        {
            MissionKind offerType = Require(Require(missions).RecordAt(offerIndex)).MissionType;
            offered += $" {offerType}";
            if (type == null || offerType == type)
            {
                wanted.Add(offerIndex);
            }
        }
        TestDriver.Report($"offered mission types:{offered}");
        if (wanted.Count == 0)
        {
            TestDriver.Finish(false, $"no mission of type {type} on the job board");
            return;
        }
        if (!int.TryParse(Environment.GetEnvironmentVariable("LIBERTY_TEST_MISSION"), out int index))
        {
            index = wanted[Random.Shared.Next(wanted.Count)];
        }
        MissionVendorProperties mission = Require(Require(missions).RecordAt(index % count));
        s_offerKey = mission.GetKey();
        s_phaseStart = GameNow;
        TestDriver.Report($"{count} missions; accepting number {index % count}, offer {mission.OfferId} (type {mission.MissionType}, {mission.Reward} credits)");
        ClientMain.Server.MissionResponse(mission.OfferId, mission.ResponseType, true, Player.ClientId);
    }

    private static void FlyMission()
    {
        TestDriver.GunAim = null;
        if (TestDriver.MissionResult is MissionMessageType result && !s_dying)
        {
            bool succeeded = result is MissionMessageType.Succeeded or MissionMessageType.Success;
            TestDriver.Report($"mission {(succeeded ? "succeeded" : $"failed (message kind {(int)result})")} after {s_kills} kills; returning to the base");
            Routed = false;
            Enter(Phase.Return);
            return;
        }
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        if (!s_dying)
        {
            Protect();
        }
        else if (NearestHostile(ObjectKind.Ship) != null || NearestHostile(ObjectKind.Solar) != null)
        {
            ReportStatus(null);
            CruiseOff(PlayerShip());
            ClientGameObject enemyNear = NearestHostile(ObjectKind.Ship) ?? Require(NearestHostile(ObjectKind.Solar));
            if ((enemyNear.GetPosition() - PlayerObject().GetPosition()).Magnitude() > FireRange)
            {
                Order(enemyNear.GetId(), UserCommand.ManeuverGoto, BehaviorType.Goto);
            }
            else
            {
                PlayerControls.SetThrottle(0.0f);
            }
            return;
        }
        if (Stuck())
        {
            TestDriver.Finish(false, "the ship has stopped moving");
            return;
        }

        int objectiveIndex = ActiveObjective();
        MissionObjective? objective = objectiveIndex >= 0 ? Player.GetObjective(objectiveIndex) : null;
        ReportStatus(objective);

        if (InGate && Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior == BehaviorType.Dock)
        {
            return;
        }
        InGate = false;
        ClientGameObject? target = objective != null && !IsBase(objective) ? ObjectiveObject(objective, objectiveIndex) : null;
        if (target != null && IsGate(target))
        {
            DockAtGate(target);
            return;
        }

        ClientGameObject player = PlayerObject();
        StringId text = objective?.Text.StringId ?? StringId.None;
        if (objective != null && IsBase(objective) && (text != ReturnLootText || HoldsMissionLoot()))
        {
            ReturnToBase();
            return;
        }
        if (text == DestroyLootText)
        {
            if (MissionLoot() is { } cargo)
            {
                Destroy(cargo);
                return;
            }
        }
        if (NearestHostile(ObjectKind.Ship) is { } enemy)
        {
            Fight(enemy, Require(Ship.Cast(enemy.Link.CommonObject)));
            return;
        }
        if (NearestHostile(ObjectKind.Solar) is { } installation)
        {
            Destroy(installation);
            return;
        }
        if (text == TractorLootText || text == ReturnLootText)
        {
            if (MissionLoot() is { } loot)
            {
                Tractor(loot);
                return;
            }
        }
        if (objective == null)
        {
            return;
        }

        if (IsBase(objective))
        {
            ReturnToBase();
            return;
        }
        if (target != null && target != player)
        {
            Order(target.GetId(), UserCommand.ManeuverGoto, BehaviorType.Goto);
        }
    }

    private static ClientGameObject? ObjectiveObject(MissionObjective objective, int objectiveIndex)
    {
        if (objective.GetObject() is { } named)
        {
            return named;
        }
        HudContactList.ShowObjective(objectiveIndex);
        return HudWaypoint.Current?.GetObject();
    }

    private static void ReturnToBase()
    {
        if (FlyTo(s_home.Dock, s_home.Position, s_home.System))
        {
            DockAt(s_home.Dock, ObjectDatabase.FindById(s_home.Dock, ObjectKind.Solar));
        }
    }

    private static List<ArchetypeId> CriticalLootArchetypes =>
        s_criticalLoot ??= CriticalLoot.Census().ConvertAll(loot => loot.Archetype);

    private static bool HoldsMissionLoot()
    {
        foreach (EquipmentItem item in Player.Equipment.Equip)
        {
            if (CriticalLootArchetypes.Contains(item.GetArchetypeId()))
            {
                return true;
            }
        }
        return false;
    }

    private static ClientGameObject? MissionLoot()
    {
        ClientGameObject? nearest = Nearest(ObjectKind.Loot, float.MaxValue, @object =>
            Loot.Cast(@object.Link.CommonObject)?.ContentsArchetype() is Archetype.Equipment contents &&
            CriticalLootArchetypes.Contains(contents.GetId()));
        if (nearest != null && nearest.GetId() != s_lootId)
        {
            s_lootId = nearest.GetId();
            TestDriver.Report($"the mission's loot is {(nearest.GetPosition() - PlayerObject().GetPosition()).Magnitude():F0} m away");
        }
        return nearest;
    }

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

    private static bool IsBase(MissionObjective objective)
    {
        for (FormattedText.Argument? argument = objective.Text.Arguments; argument != null; argument = argument.Next)
        {
            if (argument.Type == FormattedArgumentType.Base)
            {
                return true;
            }
        }
        return false;
    }

    private static ClientGameObject? NearestHostile(ObjectKind kind) =>
        Nearest(kind, EngageRange, @object =>
        {
            if (NeuroNet.GetStanding(Space.GetPlayer(), @object) != Standing.Hostile)
            {
                return false;
            }
            if (kind == ObjectKind.Ship)
            {
                Ship? ship = Ship.Cast(@object.Link.CommonObject);
                return ship != null && ship.GetHitPoints() > 0.0f;
            }
            Solar? solar = Solar.Cast(@object.Link.CommonObject);
            return solar != null && solar.GetHitPoints() > 0.0f &&
                solar.GetObjectType() is ObjectType.WeaponsPlatform or ObjectType.DestroyableDepot or ObjectType.MissionSatellite;
        });

    private static void Fight(ClientGameObject enemy, Ship enemyShip)
    {
        Ship ship = PlayerShip();
        CruiseOff(ship);
        if (enemy.GetId() != TargetId)
        {
            if (TargetIsGone())
            {
                s_kills++;
                Moved();
            }
            LastOrder = 0;
        }
        Engage(enemy, enemyShip);
    }

    private static bool TargetIsGone() =>
        TargetId != ObjectId.None && ObjectDatabase.FindById(TargetId, ObjectKind.Ship) == null &&
            TargetId != s_home.Dock;

    private static void Destroy(ClientGameObject installation)
    {
        float gap = Approach(installation, CloseGap, out Vector center, out _);
        Ship ship = PlayerShip();
        if (gap < FireGap)
        {
            Shoot(ship, center, -ship.GetVelocity());
        }
        if (gap < MissileGap)
        {
            LaunchMissiles(ship, center);
        }
    }

    private static void LaunchMissiles(Ship ship, in Vector point)
    {
        if (GameNow - s_lastMissile >= MissileInterval)
        {
            s_lastMissile = GameNow;
            FireLaunchers(ship, point, false, out int ammunition);
            TestDriver.Report($"launching missiles ({ammunition} guided rounds aboard)");
        }
    }

    private static void ReportStatus(MissionObjective? objective)
    {
        string text = "";
        objective?.Text.Format(ref text, 255);
        bool changed = text != s_objective;
        if (!changed && GameNow - s_lastStatus < StatusInterval)
        {
            return;
        }
        s_objective = text;
        s_lastStatus = GameNow;
        if (Routed && Player.WaypointCount > 0)
        {
            string route = "";
            for (int waypointIndex = 0; waypointIndex < Player.WaypointCount; waypointIndex++)
            {
                if (Player.GetWaypoint(waypointIndex) is not PlayerWaypoint waypoint)
                {
                    continue;
                }
                ClientGameObject? marked = waypoint.ObjectId != ObjectId.None ? ObjectDatabase.FindById(waypoint.ObjectId, ObjectKind.Solar) : null;
                route += string.Create(CultureInfo.InvariantCulture,
                    $" {(marked != null && IsGate(marked) ? "lane" : "point")} {(waypoint.Position - PlayerObject().GetPosition()).Magnitude():F0} m;");
            }
            TestDriver.Report($"route to the base:{route}");
        }

        ClientGameObject player = PlayerObject();
        if (s_phase == Phase.Return)
        {
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
                $"the base is {(s_home.Position - player.GetPosition()).Magnitude():F0} m away{(Player.System == s_home.System ? "" : " in another system")}; {Player.WaypointCount} waypoint(s){(WindowManager.NeuroNetDialogOpen ? ", a dialog is open" : "")}"));
        }
        Vector position = default;
        SystemId system = SystemId.None;
        string distance = objective != null && objective.GetLocation(ref position, ref system)
            ? string.Create(CultureInfo.InvariantCulture, $"{(position - player.GetPosition()).Magnitude():F0} m")
            : "no place";
        ClientGameObject? enemy = NearestHostile(ObjectKind.Ship);
        if (NearestHostile(ObjectKind.Solar) is { } installation)
        {
            float gap = (Require(installation.Link.CommonObject).GetCenterOfMass() - player.GetPosition()).Magnitude() -
                Require(installation.Link.CommonObject).GetRadius();
            distance += string.Create(CultureInfo.InvariantCulture, $"; installation {gap:F0} m from its hull");
        }
        TestDriver.Report($"objective {objective?.Text.StringId ?? StringId.None:d} \"{text}\" ({distance}); {(int)Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior}" +
            (enemy == null ? "" : string.Create(CultureInfo.InvariantCulture,
                $"; hostile {(enemy.GetPosition() - player.GetPosition()).Magnitude():F0} m away")) + $"; {s_kills} kills");
    }
}
