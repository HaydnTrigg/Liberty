using System.Collections.Generic;
using System.IO;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Docking;

public static class GateLocks
{
    public static bool IsGateLocked(ClientId client, ObjectId gate)
    {
        LockedGate? locked = FindLockedGate(gate);
        return locked != null && locked.IsLocked(client);
    }

    public static bool IsDockLocked(ObjectId ship, ObjectId objectId)
    {
        if (ship == ObjectId.None)
        {
            return false;
        }

        ContentPlayer? player = ContentPlayer.FindByShip(ship);
        if (player != null)
        {
            return IsGateLocked(player.Client, objectId);
        }

        SystemId system = SystemId.None;
        SpaceObjects.GetSystem(objectId, ref system);
        if (system.IsValid)
        {
            SystemInfo? info = SystemInfo.Get(system);
            if (info != null)
            {
                NpcDirectives? npc = info.FindShip(ship);
                if (npc == null || npc.IsSpacePop())
                {
                    return IsDockDenied(objectId);
                }
            }
        }
        return false;
    }

    public static void StopLockedFollowers(ObjectId ship, ObjectId objectId)
    {
        if (!ship.IsValid)
        {
            return;
        }

        SystemId system = SystemId.None;
        SpaceObjects.GetSystem(ship, ref system);
        SystemInfo? info = SystemInfo.Get(system);
        if (info == null)
        {
            return;
        }

        NpcDirectives? npc = info.FindShip(ship);
        if (npc == null || npc.Leader == -1)
        {
            return;
        }

        List<NpcDirectives> followers = NpcGroups.CollectFollowers(npc.Leader);
        foreach (NpcDirectives follower in followers)
        {
            ContentPlayer? player = ContentPlayer.FindByShip(follower.GetId());
            if (player != null)
            {
                LockedGate? gate = FindLockedGate(objectId);
                if (gate != null && gate.IsLocked(player.Client))
                {
                    NpcGroups.BreakFormation(follower);
                }
            }
        }
    }

    public static void LockGateForNpcs(ObjectId gate)
    {
        ContentModule.Current._npcLockedGates.AddUnique(gate);
    }

    public static void UnlockGateForNpcs(ObjectId gate)
    {
        ContentModule.Current._npcLockedGates.Remove(gate);
    }

    public static bool IsDockDenied(ObjectId objectId)
    {
        return ContentModule.Current._npcLockedGates.Contains(objectId);
    }

    public static void GetLockedGates(ClientId client, VectorSet<ObjectId> gates)
    {
        foreach (LockedGate locked in ContentModule.Current._lockedGates)
        {
            if (locked.Clients.Contains(client) || locked.Clients.Contains(ClientId.All))
            {
                gates.AddUnique(locked.Gate);
            }
        }
    }

    public static void LockGate(ClientId client, ObjectId gate)
    {
        LockedGate? locked = FindLockedGate(gate);
        if (locked != null)
        {
            locked.Clients.AddUnique(client);
        }
        else
        {
            VectorSet<ClientId> clients = new();
            clients.AddUnique(client);
            ContentModule.Current._lockedGates.Add(new LockedGate(gate, clients));
        }
    }

    public static void UnlockGate(ClientId client, ObjectId gate)
    {
        if (client == ClientId.All)
        {
            LockedGate? locked = FindLockedGate(gate);
            if (locked != null)
            {
                ContentModule.Current._lockedGates.Remove(locked);
            }
        }
        else if (gate == ObjectId.None)
        {
            for (int index = 0; index < ContentModule.Current._lockedGates.Count;)
            {
                LockedGate locked = ContentModule.Current._lockedGates[index];
                locked.Clients.Remove(client);
                if (GameApi.SinglePlayer())
                {
                    locked.Clients.Remove(ClientId.All);
                }
                if (locked.Clients.Count == 0)
                {
                    ContentModule.Current._lockedGates.RemoveAt(index);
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
                locked.Clients.Remove(client);
                if (GameApi.SinglePlayer())
                {
                    locked.Clients.Remove(ClientId.All);
                }
                if (locked.Clients.Count == 0)
                {
                    ContentModule.Current._lockedGates.Remove(locked);
                }
            }
        }
    }

    internal static LockedGate? FindLockedGate(ObjectId gate)
    {
        return ContentModule.Current._lockedGates.Find(locked => locked.Gate == gate);
    }

    public static void Save(TextWriter file)
    {
        VectorSet<ObjectId> gates = new();

        GateLocks.GetLockedGates(ClientId.All, gates);
        if (ContentModule.Current._npcLockedGates.Count != 0 || gates.Count != 0)
        {
            file.WriteLine("[locked_gates]");
        }
        foreach (ObjectId gate in ContentModule.Current._npcLockedGates)
        {
            file.WriteLine(Invariant($"npc_locked_gate = {gate}"));
        }
        foreach (ObjectId gate in gates)
        {
            file.WriteLine(Invariant($"locked_gate = {gate}"));
        }
    }

    public static void Load(IniReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("locked_gates"))
            {
                continue;
            }
            while (ini.ReadValue())
            {
                if (ini.IsValue("locked_gate"))
                {
                    ObjectId gate = new ObjectId((uint)ini.GetInt(0));

                    GateLocks.LockGate(ClientId.All, gate);
                }
                else if (ini.IsValue("npc_locked_gate"))
                {
                    ObjectId gate = new ObjectId((uint)ini.GetInt(0));

                    GateLocks.LockGateForNpcs(gate);
                }
            }
        }
    }
}
