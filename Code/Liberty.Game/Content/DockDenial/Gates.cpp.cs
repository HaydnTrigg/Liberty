
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.Gates_cpp;

public static partial class Globals
{
    public static bool IsGateLocked(uint player, uint gate)
    {
        LockedGate? locked = FindLockedGate(gate);
        return locked != null && locked.is_locked(player);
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

        List<NpcDirectives?> followers = CollectFollowers(npc.leader);
        foreach (NpcDirectives? follower in followers)
        {
            MPlayer? player = FindPlayerByShip(follower.get_id());
            if (player != null)
            {
                LockedGate? gate = FindLockedGate(@object);
                if (gate != null && gate.is_locked(player.client))
                {
                    BreakFormation(follower);
                }
            }
        }
    }

    public static void LockGateForNpcs(uint gate)
    {
        ContentModule.Current.npc_locked_gates.AddUnique(gate);
    }

    public static void UnlockGateForNpcs(uint gate)
    {
        ContentModule.Current.npc_locked_gates.Remove(gate);
    }

    public static bool IsDockDenied(uint @object)
    {
        return ContentModule.Current.npc_locked_gates.Contains(@object);
    }

    public static void GetLockedGates(uint client, VectorSet<uint> gates)
    {
        foreach (LockedGate locked in ContentModule.Current.locked_gates)
        {
            if (locked.clients.Contains(client) || locked.clients.Contains(ALL_OBJECTS))
            {
                gates.AddUnique(locked.gate);
            }
        }
    }

    public static void LockGate(uint client, uint gate)
    {
        LockedGate? locked = FindLockedGate(gate);
        if (locked != null)
        {
            locked.clients.AddUnique(client);
        }
        else
        {
            VectorSet<uint> clients = new();
            clients.AddUnique(client);
            ContentModule.Current.locked_gates.Add(new LockedGate(gate, clients));
        }
    }

    public static void UnlockGate(uint client, uint gate)
    {
        if (client == ALL_OBJECTS)
        {
            LockedGate? locked = FindLockedGate(gate);
            if (locked != null)
            {
                ContentModule.Current.locked_gates.Remove(locked);
            }
        }
        else if (gate == 0)
        {
            for (int index = 0; index < ContentModule.Current.locked_gates.Count;)
            {
                LockedGate locked = ContentModule.Current.locked_gates[index];
                locked.clients.Remove(client);
                if (Pub.SinglePlayer())
                {
                    locked.clients.Remove(ALL_OBJECTS);
                }
                if (locked.clients.Count == 0)
                {
                    ContentModule.Current.locked_gates.RemoveAt(index);
                }
                else
                {
                    ++index;
                }
            }
        }
        else
        {
            LockedGate? locked = FindLockedGate(gate);
            if (locked != null)
            {
                locked.clients.Remove(client);
                if (Pub.SinglePlayer())
                {
                    locked.clients.Remove(ALL_OBJECTS);
                }
                if (locked.clients.Count == 0)
                {
                    ContentModule.Current.locked_gates.Remove(locked);
                }
            }
        }
    }
}

internal static partial class Gates_cpp
{
    internal static LockedGate? FindLockedGate(uint gate)
    {
        return ContentModule.Current.locked_gates.Find(locked => locked.gate == gate);
    }
}
