using System.Collections.Generic;
using System.IO;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.Docking;

public static class GateLocks
{
    public static bool IsGateLocked(uint client, uint gate)
    {
        LockedGate? locked = FindLockedGate(gate);
        return locked != null && locked.IsLocked(client);
    }

    public static bool IsDockLocked(uint ship, uint objectId)
    {
        if (ship == 0)
        {
            return false;
        }

        ContentPlayer? player = ContentPlayer.FindByShip(ship);
        if (player != null)
        {
            return IsGateLocked(player.Client, objectId);
        }

        uint system = 0;
        SpaceObjects.GetSystem(objectId, ref system);
        if (!NicknameId.IsNull(system))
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

    public static void StopLockedFollowers(uint ship, uint objectId)
    {
        if (NicknameId.IsNull(ship))
        {
            return;
        }

        uint system = 0;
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

        List<NpcDirectives?> followers = NpcGroups.CollectFollowers(npc.Leader);
        foreach (NpcDirectives? follower in followers)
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

    public static void LockGateForNpcs(uint gate)
    {
        ContentModule.Current._npcLockedGates.AddUnique(gate);
    }

    public static void UnlockGateForNpcs(uint gate)
    {
        ContentModule.Current._npcLockedGates.Remove(gate);
    }

    public static bool IsDockDenied(uint objectId)
    {
        return ContentModule.Current._npcLockedGates.Contains(objectId);
    }

    public static void GetLockedGates(uint client, VectorSet<uint> gates)
    {
        foreach (LockedGate locked in ContentModule.Current._lockedGates)
        {
            if (locked.Clients.Contains(client) || locked.Clients.Contains(ObjectIds.All))
            {
                gates.AddUnique(locked.Gate);
            }
        }
    }

    public static void LockGate(uint client, uint gate)
    {
        LockedGate? locked = FindLockedGate(gate);
        if (locked != null)
        {
            locked.Clients.AddUnique(client);
        }
        else
        {
            VectorSet<uint> clients = new();
            clients.AddUnique(client);
            ContentModule.Current._lockedGates.Add(new LockedGate(gate, clients));
        }
    }

    public static void UnlockGate(uint client, uint gate)
    {
        if (client == ObjectIds.All)
        {
            LockedGate? locked = FindLockedGate(gate);
            if (locked != null)
            {
                ContentModule.Current._lockedGates.Remove(locked);
            }
        }
        else if (gate == 0)
        {
            for (int index = 0; index < ContentModule.Current._lockedGates.Count;)
            {
                LockedGate locked = ContentModule.Current._lockedGates[index];
                locked.Clients.Remove(client);
                if (GameApi.SinglePlayer())
                {
                    locked.Clients.Remove(ObjectIds.All);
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
                    locked.Clients.Remove(ObjectIds.All);
                }
                if (locked.Clients.Count == 0)
                {
                    ContentModule.Current._lockedGates.Remove(locked);
                }
            }
        }
    }

    internal static LockedGate? FindLockedGate(uint gate)
    {
        return ContentModule.Current._lockedGates.Find(locked => locked.Gate == gate);
    }

    public static void Save(TextWriter? file)
    {
        VectorSet<uint> gates = new();

        GateLocks.GetLockedGates(ObjectIds.All, gates);
        if (ContentModule.Current._npcLockedGates.Count != 0 || gates.Count != 0)
        {
            file!.WriteLine("[locked_gates]");
        }
        foreach (uint gate in ContentModule.Current._npcLockedGates)
        {
            file!.WriteLine(Invariant($"npc_locked_gate = {gate}"));
        }
        foreach (uint gate in gates)
        {
            file!.WriteLine(Invariant($"locked_gate = {gate}"));
        }
    }

    public static void Load(IniFileReader ini)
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
                    uint gate = (uint)ini.GetValueInt(0);

                    GateLocks.LockGate(ObjectIds.All, gate);
                }
                else if (ini.IsValue("npc_locked_gate"))
                {
                    uint gate = (uint)ini.GetValueInt(0);

                    GateLocks.LockGateForNpcs(gate);
                }
            }
        }
    }
}
