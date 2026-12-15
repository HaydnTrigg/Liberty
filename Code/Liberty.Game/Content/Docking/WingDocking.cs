using System.Collections.Generic;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Docking;

public static class WingDocking
{
    public static void DockFollowers(SystemId system, ObjectId ship, bool dockPlayerShips, bool releasePlayerShips)
    {
        SystemInfo info = SystemInfo.Require(system);
        NpcDirectives? leader = info.FindShip(ship);
        if (leader == null || NpcDirectives.IsFollower(leader))
        {
            return;
        }

        List<NpcDirectives> wing = NpcGroups.CollectFollowers(leader.Leader);
        if (wing.Count <= 1)
        {
            return;
        }

        List<NpcShip> npcShips = new();
        List<NpcDirectives> playerShips = new();
        for (int index = 1; index < wing.Count; index++)
        {
            NpcShip? npc = info.FindNpcShip(wing[index].GetId());
            if (npc != null)
            {
                npcShips.Add(npc);
            }
            else
            {
                ContentPlayer? player = ContentPlayer.FindByShip(wing[index].GetId());
                if (player != null && player.GetShip() != null)
                {
                    playerShips.Add(player.RequiredShip);
                }
            }
        }

        foreach (NpcShip npc in npcShips)
        {
            NpcGroups.BreakFormation(npc);
            npc.CopyDirectives(leader);

            MetaBehavior? behavior = leader.IsNpcShip() ? ((NpcShip)leader).GetBehavior() : null;
            if (behavior != null)
            {
                npc.SetBehavior(behavior.CloneBehavior(), true, false);
                ((IReferenceCounted)npc.Behavior.Required).Release();
            }
        }

        if (!releasePlayerShips && !dockPlayerShips)
        {
            return;
        }

        foreach (NpcDirectives playerShip in playerShips)
        {
            NpcGroups.BreakFormation(playerShip);
        }

        if (!dockPlayerShips)
        {
            return;
        }

        foreach (NpcDirectives playerShip in playerShips)
        {
            DirectiveList directives = leader.GetDirectives();
            ObjectId target = ObjectId.None;
            uint index = 0;
            if (directives.Count != 0)
            {
                NpcDirective first = directives[0];
                if (first.GetDirectiveType() == NpcDirectiveType.Dock && first is NpcDockDirective dockDirective)
                {
                    ShipAi.DockDirective dock = dockDirective.Operation.Clone();
                    if (DockRequests.FindDockReservation(playerShip.GetId(), ref dock.Target, ref index))
                    {
                        dock.UseIndex = true;
                        dock.Index = (int)index;
                    }
                    ShipAi.SubmitDirective(playerShip.GetId(), dock);
                }
            }
            else if (DockRequests.FindDockReservation(playerShip.GetId(), ref target, ref index))
            {
                ShipAi.DockDirective dock = new();
                dock.Target = target;
                dock.FireWeapons = ShipAi.DirectivePriority.MayFight;
                dock.UseIndex = true;
                dock.Index = (int)index;
                ShipAi.SubmitDirective(playerShip.GetId(), dock);
            }
        }
    }

    public static void DockFollowersAtOnce(SystemId system, ObjectId ship, ObjectId target, int index)
    {
        NpcDirectives? npc = SystemInfo.Require(system).FindShip(ship);
        if (npc == null)
        {
            return;
        }

        List<NpcDirectives> wing = NpcGroups.CollectFollowers(npc.Leader);
        if (wing.Count == 0)
        {
            return;
        }

        for (int memberIndex = 1; memberIndex < wing.Count; memberIndex++)
        {
            DockReservation reservation = new();
            reservation.System = system;
            reservation.Scripted = false;
            reservation.Ship = wing[memberIndex].GetId();
            reservation.DockPointIndex = index;
            reservation.Target = target;
            reservation.AtPoint = false;
            ContentModule.Current._dockRequests.AddLast(reservation);

            SpaceObjects.Dock(wing[memberIndex].GetId(), target, index, DockHostResponse.ProceedDock);
        }
    }

    public static bool HasPlayerInGroup(SystemInfo system, ObjectId ship)
    {
        if (ContentPlayer.FindByShip(ship) != null)
        {
            return true;
        }

        NpcDirectives? npc = system.FindShip(ship);
        if (npc == null)
        {
            return false;
        }

        List<NpcDirectives> wing = NpcGroups.CollectFollowers(npc.Leader);
        foreach (NpcDirectives member in wing)
        {
            if (ContentPlayer.FindByShip(member.GetId()) != null)
            {
                return true;
            }
        }
        return false;
    }

    public static void SetShipLights(ObjectId ship, bool lightsOn)
    {
        SpaceObjects.ActivateEquipment(ship, ShipLights(lightsOn));
    }

    public static void SetWingLights(ObjectId ship, bool lightsOn, SystemInfo system)
    {
        SpaceObjects.EquipmentInfo info = ShipLights(lightsOn);
        NpcDirectives? npc = system.FindShip(ship);
        if (npc == null)
        {
            return;
        }

        List<NpcDirectives> wing = NpcGroups.CollectFollowers(npc.Leader);
        if (wing.Count == 0)
        {
            wing.Add(npc);
        }
        foreach (NpcDirectives member in wing)
        {
            SpaceObjects.ActivateEquipment(member.GetId(), info);
        }
    }

    private static SpaceObjects.EquipmentInfo ShipLights(bool lightsOn)
    {
        SpaceObjects.EquipmentInfo info = new();
        info.Type = EquipmentRequest.EquipmentLights;
        info.Activate = lightsOn;
        return info;
    }

    public static void FollowLeaderDock(NpcDirectives ship)
    {
        if (!NpcDirectives.IsFollower(ship))
        {
            return;
        }

        NpcDirectives? groupLeader = NpcGroups.FindGroupLeader(ship.Leader);
        if (groupLeader == null)
        {
            return;
        }

        ObjectId leaderId = groupLeader.GetId();
        ObjectId target = ObjectId.None;
        uint index = 0;
        TerminalType terminalType = TerminalType.None;
        if (DockRequests.FindDockReservation(leaderId, ref target, ref index, ref terminalType) && (terminalType == TerminalType.Jump || terminalType == TerminalType.Airlock))
        {
            ContentModule.Current._dockRequests.AddLast(new DockReservation(ship, target, (int)index));
            SpaceObjects.Dock(ship.GetId(), target, (int)index, DockHostResponse.ProceedDock);
        }
    }

    public static void CancelLeaderDock(NpcDirectives ship, int leader)
    {
        NpcDirectives? groupLeader = NpcGroups.FindGroupLeader(leader);
        if (groupLeader == null)
        {
            return;
        }

        ObjectId leaderId = groupLeader.GetId();
        foreach (DockReservation reservation in ContentModule.Current._dockRequests)
        {
            if (reservation.Ship == leaderId)
            {
                SpaceObjects.TerminalInfo terminal = new();
                SpaceObjects.GetTerminalInfo(reservation.Target, reservation.DockPointIndex, terminal);
                if (terminal.Type == TerminalType.Jump || terminal.Type == TerminalType.Airlock)
                {
                    DockRequests.CancelDock(ship.GetId(), false);
                }
                return;
            }
        }
    }
}
