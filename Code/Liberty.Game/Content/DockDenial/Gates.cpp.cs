
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Gates_cpp;

public static partial class Globals
{
    public static bool IsGateLocked(uint player, uint gate)
    {
        StdVector<LockedGate>.Iterator it = FindLockedGate(gate);
        return it != DockState.locked_gates.end() && it.Value.is_locked(player);
    }

    public static bool IsDockLocked(uint ship, uint @object)
    {
        if (ship == 0)
        {
            return false;
        }

        MPlayer? player = FindPlayerByShip(ship);
        if (player != null)
        {
            return IsGateLocked(player.client, @object);
        }

        uint system = 0;
        Pub.SpaceObj.GetSystem(@object, ref system);
        if (!IsNullID(system))
        {
            SystemInfo? info = GetSystemInfo(system);
            if (info != null)
            {
                NpcDirectives? npc = info.find_ship(ship);
                if (npc == null || npc.is_space_pop())
                {
                    return IsDockDenied(@object);
                }
            }
        }
        return false;
    }

    public static void StopLockedFollowers(uint ship, uint @object)
    {
        if (IsNullID(ship))
        {
            return;
        }

        uint system = 0;
        Pub.SpaceObj.GetSystem(ship, ref system);
        SystemInfo? info = GetSystemInfo(system);
        if (info == null)
        {
            return;
        }

        NpcDirectives? npc = info.find_ship(ship);
        if (npc == null || npc.leader == -1)
        {
            return;
        }

        StdVector<NpcDirectives?> followers = new();
        CollectFollowers(followers, npc.leader);
        foreach (NpcDirectives? follower in followers)
        {
            MPlayer? player = FindPlayerByShip(follower.get_id());
            if (player != null)
            {
                StdVector<LockedGate>.Iterator gate = FindLockedGate(@object);
                if (gate != DockState.locked_gates.end() && gate.Value.is_locked(player.client))
                {
                    BreakFormation(follower);
                }
            }
        }
    }

    public static void LockGateForNpcs(uint gate)
    {
        DockState.npc_locked_gates.insert(gate);
    }

    public static void UnlockGateForNpcs(uint gate)
    {
        DockState.npc_locked_gates.remove(gate);
    }

    public static bool IsDockDenied(uint @object)
    {
        return DockState.npc_locked_gates.contains(@object);
    }

    public static void GetLockedGates(uint client, VectorSet<uint> gates)
    {
        foreach (LockedGate locked in DockState.locked_gates)
        {
            if (locked.clients.contains(client) || locked.clients.contains(ALL_OBJECTS))
            {
                gates.insert(locked.gate);
            }
        }
    }

    public static void LockGate(uint client, uint gate)
    {
        StdVector<LockedGate>.Iterator it = FindLockedGate(gate);
        if (it != DockState.locked_gates.end())
        {
            it.Value.clients.insert(client);
        }
        else
        {
            VectorSet<uint> clients = new();
            clients.insert(client);
            DockState.locked_gates.push_back(new LockedGate(gate, clients));
        }
    }

    public static void UnlockGate(uint client, uint gate)
    {
        if (client == ALL_OBJECTS)
        {
            StdVector<LockedGate>.Iterator it = FindLockedGate(gate);
            if (it != DockState.locked_gates.end())
            {
                DockState.locked_gates.erase(it);
            }
        }
        else if (gate == 0)
        {
            StdVector<LockedGate>.Iterator it = DockState.locked_gates.begin();
            while (it != DockState.locked_gates.end())
            {
                it.Value.clients.remove(client);
                if (Pub.SinglePlayer())
                {
                    it.Value.clients.remove(ALL_OBJECTS);
                }
                if (it.Value.clients.empty())
                {
                    it = DockState.locked_gates.erase(it);
                }
                else
                {
                    ++it;
                }
            }
        }
        else
        {
            StdVector<LockedGate>.Iterator it = FindLockedGate(gate);
            if (it != DockState.locked_gates.end())
            {
                it.Value.clients.remove(client);
                if (Pub.SinglePlayer())
                {
                    it.Value.clients.remove(ALL_OBJECTS);
                }
                if (it.Value.clients.empty())
                {
                    DockState.locked_gates.erase(it);
                }
            }
        }
    }
}

internal static partial class Gates_cpp
{
    internal static StdVector<LockedGate>.Iterator FindLockedGate(uint gate)
    {
        StdVector<LockedGate>.Iterator it = DockState.locked_gates.begin();
        while (it != DockState.locked_gates.end() && it.Value.gate != gate)
        {
            ++it;
        }
        return it;
    }
}
