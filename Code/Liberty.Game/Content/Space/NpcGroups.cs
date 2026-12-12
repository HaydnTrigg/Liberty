using System.Collections.Generic;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public static class NpcGroups
{
    public static List<NpcDirectives?> CollectFollowers(int leader)
    {
        List<NpcDirectives?> followers = new();
        if (leader == -1)
        {
            return followers;
        }

        foreach (SystemInfo system in SystemInfo.GetAll().Values)
        {
            foreach (NpcShip? ship in system.Ships)
            {
                if (ship!.Leader == leader)
                {
                    followers.Add(ship);
                }
            }
        }
        foreach (KeyValuePair<uint, ContentPlayer?> player in ContentModule.Current._players)
        {
            NpcDirectives? ship = player.Value!.Ship;

            if (ship != null && ship.Leader == leader)
            {
                followers.Add(ship);
            }
        }

        return SortByFormationPosition(followers);
    }

    public static List<NpcDirectives?> CollectWing(int leader)
    {
        List<NpcDirectives?> wing = new();
        if (leader == -1)
        {
            return wing;
        }

        foreach (SystemInfo system in SystemInfo.GetAll().Values)
        {
            foreach (NpcShip? ship in system.Ships)
            {
                if (ship!.Leader == leader)
                {
                    wing.Add(ship);
                }
            }
        }

        return SortByFormationPosition(wing);
    }

    public static int JoinFormation(uint shipId, uint leaderId, SystemInfo? system)
    {
        NpcDirectives? leader = system!.FindShip(leaderId);

        if (leader == null)
        {
            return -4;
        }

        NpcDirectives? ship = system.FindShip(shipId);

        if (ship == null)
        {
            return -3;
        }

        int shipGroup = ship.Leader;
        int group = leader.Leader;
        NpcDirectives? shipLead = ship.GetLeader();
        NpcDirectives? leaderLead = leader.GetLeader();
        ContentPlayer? player = ContentPlayer.FindByShip(shipId);
        ContentPlayer? leaderPlayer = ContentPlayer.FindByShip(leaderId);
        bool multiplayer = !GameApi.SinglePlayer() && (player != null || leaderPlayer != null);
        Formation? multiplayerFormation = Formation.Find(NicknameId.Create("multiplayer_freighter"));
        Formation? formation = Formation.Find(NicknameId.Create("freighter_basic"));

        if (multiplayerFormation == null || formation == null)
        {
            return -8;
        }

        if (!multiplayer)
        {
            if (group == -1)
            {
                group = (int)GameSupport.NextSerialNumber();
                leader.SetLeader(group, 0, formation);
                UpdateFormation(leader);
            }
            if (shipGroup == group)
            {
                return -1;
            }

            List<NpcDirectives?> members = CollectFollowers(group);

            NpcDirectives? first = members[0];

            if (NpcDirectives.IsFollower(first))
            {
                return -8;
            }

            uint target = 0;
            uint dockIndex = 0;

            DockRequests.FindDockReservation(first!.GetId(), ref target, ref dockIndex);
            if (!NicknameId.IsNull(target))
            {
                ObjectType type = ObjectType.None;

                SpaceObjects.GetType(target, ref type);
                if (player != null &&
                    (GateLocks.IsGateLocked(player.GetClient(), target) || (type & (ObjectType.Station | ObjectType.DockingRing)) != 0))
                {
                    return -9;
                }
            }

            Formation? groupFormation = first.Formation;
            int count = groupFormation!.Positions.Count;

            for (int position = 0; position < count; position++)
            {
                if (!IsPositionTaken(members, position) && groupFormation.IsPlayerPosition((uint)position) == (player != null))
                {
                    ship.SetLeader(first.GetLeaderId(), (uint)position, groupFormation);
                    return 0;
                }
            }
            return -5;
        }

        if (player != null && leaderPlayer != null && !player.IsGroupMember(leaderPlayer.GetClient()))
        {
            return -8;
        }
        if (shipLead != null && shipLead == leaderLead)
        {
            return -1;
        }

        if (group == -1)
        {
            group = (int)GameSupport.NextSerialNumber();
            leader.SetLeader(group, 0, multiplayerFormation);
            UpdateFormation(leader);
        }

        List<NpcDirectives?> joining;

        if (shipLead == ship && shipGroup != -1)
        {
            joining = CollectFollowers(shipGroup);
            foreach (NpcDirectives? member in joining)
            {
                LeaveGroup(member);
            }
        }
        else
        {
            joining = [ship];
        }

        List<NpcDirectives?> groupMembers = CollectFollowers(group);

        int positionCount = multiplayerFormation.Positions.Count;

        foreach (NpcDirectives? member in joining)
        {
            int position = 0;

            while (position < positionCount && IsPositionTaken(groupMembers, position))
            {
                position++;
            }
            if (position == positionCount)
            {
                return -5;
            }

            member!.SetLeader(group, (uint)position, multiplayerFormation);
            UpdateFormation(member);
            groupMembers.Add(member);
        }
        return 0;
    }

    public static void FormUpShips(List<NpcShipInfo> ships, Formation? formation, in Transform spawn)
    {
        int leader = (int)GameSupport.NextSerialNumber();
        int index = 0;

        foreach (NpcShipInfo ship in ships)
        {
            if (!IsPlayerPosition(formation, index))
            {
                ship.FormationPosition = (uint)index;
                ship.Formation = formation;
                ship.Leader = leader;
            }
            index++;
        }

        Vector position = new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 orientation = new Matrix3();

        orientation = Matrix3.Identity;
        foreach (NpcShipInfo ship in ships)
        {
            formation!.GetPlacement(ship.FormationPosition, ref position, ref orientation);
            ship.Position = spawn * position;
            ship.Orientation = spawn.Orientation * orientation;
        }
    }

    public static void AddGroupPlayers(NpcDirectives? npc, List<NpcDirectives?> ships)
    {
        List<NpcDirectives?> group = CollectFollowers(npc!.Leader);
        foreach (NpcDirectives? member in group)
        {
            if (member!.GetId() == npc.GetId())
            {
                continue;
            }

            ContentPlayer? player = ContentPlayer.FindByShip(member.GetId());

            if (player != null && player.Ship != null)
            {
                ships.Add(player.Ship);
            }
            BreakFormation(member);
        }
    }

    public static void FormShips(List<NpcDirectives?> ships, Formation? formation, bool join)
    {
        if (ships.Count == 0)
        {
            return;
        }

        NpcDirectives? first = ships[0];

        if (first!.Leader != -1 && first.IsNpcShip())
        {
            AddGroupPlayers(first, ships);
        }

        int leader = (int)GameSupport.NextSerialNumber();
        int count = formation!.Positions.Count;
        int index = 0;

        for (int shipIndex = 0; shipIndex < ships.Count; shipIndex++)
        {
            NpcDirectives? ship = ships[shipIndex];

            if (ContentPlayer.FindByShip(ship!.GetId()) == null && !IsPlayerPosition(formation, index))
            {
                if (join && ship.FormationPosition == 0)
                {
                    AddGroupPlayers(ship, ships);
                }
                ship.SetLeader(leader, (uint)index, formation);
                index++;
                UpdateFormation(ship);
            }
        }

        foreach (NpcDirectives? ship in ships)
        {
            if (ContentPlayer.FindByShip(ship!.GetId()) == null)
            {
                continue;
            }
            while (index < count && !formation.IsPlayerPosition((uint)index))
            {
                index++;
            }
            if (index < count)
            {
                ship.SetLeader(leader, (uint)index, formation);
                UpdateFormation(ship);
            }
        }
    }

    public static void BreakFormation(NpcDirectives? npc)
    {
        int leader = npc!.Leader;

        if (FindGroupLeader(leader) == npc)
        {
            List<NpcDirectives?> group = CollectFollowers(leader);
            foreach (NpcDirectives? member in group)
            {
                LeaveGroup(member);
                UpdateFormation(member);
            }
        }
        else if (leader != -1)
        {
            npc.SetLeader(-1, unchecked((uint)(-1)), null);
            UpdateFormation(npc);
        }
    }

    public static void UpdateFormation(NpcDirectives? npc)
    {
        Formation? formation = npc!.Formation;
        int leader = npc.Leader;
        Vector offset = new Vector(0.0f, 0.0f, 0.0f);

        if (formation != null)
        {
            offset = formation.GetPosition((uint)npc.GetFormationPosition());
        }

        ShipAi.SetPersonalityParameters parameters = new();

        if (NpcDirectives.IsFollower(npc))
        {
            NpcDirectives? lead = FindGroupLeader(leader);

            if (lead != null)
            {
                parameters.StateGraph = StateGraphs.GetStateGraph(ShipAi.GetStateGraphId(npc.GetId()),
                    (StateGraphs.GraphType)1);
                ShipAi.SubmitState(npc.GetId(), parameters);
                ShipAi.UpdateFormationState(npc.GetId(), lead.GetId(), offset);
            }
        }
        else
        {
            parameters.StateGraph = StateGraphs.GetStateGraph(ShipAi.GetStateGraphId(npc.GetId()),
                (StateGraphs.GraphType)0);
            ShipAi.SubmitState(npc.GetId(), parameters);
            ShipAi.UpdateFormationState(npc.GetId(), leader == -1 ? 0 : npc.GetId(), offset);
        }
    }

    public static NpcDirectives? FindGroupLeader(int leader)
    {
        foreach (SystemInfo system in SystemInfo.GetAll().Values)
        {
            foreach (NpcShip? ship in system.Ships)
            {
                if (ship!.GetLeaderId() == leader && !NpcDirectives.IsFollower(ship))
                {
                    return ship;
                }
            }
        }

        foreach (KeyValuePair<uint, ContentPlayer?> player in ContentModule.Current._players)
        {
            if (player.Value!.HasShip())
            {
                NpcDirectives? ship = player.Value.GetShip();

                if (ship!.GetLeaderId() == leader && !NpcDirectives.IsFollower(ship))
                {
                    return ship;
                }
            }
        }
        return null;
    }

    public static void RelocateShip(uint ship, uint system, in Vector position, in Matrix3 orientation)
    {
        SpaceObjects.Relocate(ship, system, position, orientation);
        if (system == 0)
        {
            DockRequests.CancelDock(ship, false);
        }
        DockRequests.UpdateDockReservations();
    }

    public static bool IsInView(in Vector position, in Transform view, float range, float angle)
    {
        return IsInViewCone(position, view, range, angle);
    }

    public static int CountShipsInView(SystemInfo? system, in Transform view, float nearRange, float range, global::System.ReadOnlySpan<uint> shipClass)
    {
        float nearSquared = nearRange * nearRange;
        int count = 0;

        foreach (NpcShip? ship in system!.Ships)
        {
            Vector position = ship.GetPosition();

            if (((view.Translation - position).MagnitudeSquared() <= nearSquared ||
                    (range > 0.0f && IsInViewCone(position, view, range, 70.0f))) &&
                (shipClass.IsEmpty || ship.IsMember(shipClass[0])))
            {
                count++;
            }
        }
        return count;
    }

    internal static List<NpcDirectives?> SortByFormationPosition(List<NpcDirectives?> group)
    {
        group.SortAsVisualCpp((first, second) => (int)first!.FormationPosition < (int)second!.FormationPosition);
        return group;
    }

    internal static bool IsPlayerPosition(Formation? formation, int index)
    {
        return index < formation!.Positions.Count && formation.IsPlayerPosition((uint)index);
    }

    internal static bool IsPositionTaken(List<NpcDirectives?> members, int index)
    {
        foreach (NpcDirectives? member in members)
        {
            if (member!.GetFormationPosition() == index)
            {
                return true;
            }
        }
        return false;
    }

    internal static void LeaveGroup(NpcDirectives? npc)
    {
        SpaceSupport.LeaveLeader(npc!.GetSystem()!.FindShip(npc.GetId()));
    }

    internal static bool IsInViewCone(in Vector position, in Transform view, float range, float angle)
    {
        Vector offset = position - view.Translation;

        if (offset.Magnitude() > range)
        {
            return false;
        }

        Vector forward = -view.Orientation.GetK();
        float cosine = Vector.Dot(forward, offset) / (forward.Magnitude() * offset.Magnitude());

        return cosine >= global::System.Math.Cos((double)(angle * 0.5f * MathConstants.DegreesToRadians));
    }
}
