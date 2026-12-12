using System.Collections.Generic;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public class ControlledObject
{
    public class Attacker
    {
        public void Clear()
        {
            Ship = 0;
            Anger = 0;
            LastAttackTime = 0;
            AngerTime = 0;
            Warned = false;
            Hostile = false;
        }

        public uint Ship;
        public float Anger;
        public float LastAttackTime;
        public float AngerTime;
        public bool Warned;
        public bool Hostile;
    }

    public class Comm
    {
        public uint Id;
        public uint Voice;
        public uint Receiver;

        public Comm Clone()
        {
            Comm copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Comm other)
        {
            Id = other.Id;
            Voice = other.Voice;
            Receiver = other.Receiver;
        }
    }

    public uint GetId()
    {
        return Id;
    }

    public string GetNickname()
    {
        return Nickname;
    }

    public uint Id;
    public ReputationInstance? Reputation;
    public SystemInfo? System;
    public ControlledObject.Attacker[] Attackers = Arrays.New<ControlledObject.Attacker>(8);
    public string Nickname = "";
    public List<ControlledObject.Comm> Comms = new();

    public ControlledObject(NpcObjectInfo? info)
    {
        Id = 0;
        Reputation = info!.Reputation.Object;
        System = info.System;
        Nickname = info.Nickname;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void CancelComm(uint commId)
    {
        for (int index = 0; index < Comms.Count; index++)
        {
            ControlledObject.Comm entry = Comms[index];
            if (entry.Id == commId)
            {
                System!.SendComm(Id, entry.Receiver, entry.Voice, 0, 0, null, 0.5f);
                Comms.RemoveAt(index);
                return;
            }
        }
    }

    public void SetComms(List<ControlledObject.Comm> list)
    {
        Comms.Clear();
        foreach (ControlledObject.Comm entry in list)
        {
            Comms.Add(entry.Clone());
        }
    }

    public uint GetAffiliation()
    {
        if (Reputation != null)
        {
            return Reputation.GetAffiliation();
        }
        return unchecked((uint)-1);
    }

    public int GetReputation()
    {
        if (Reputation != null)
        {
            return Reputation.GetReputation();
        }
        return -1;
    }

    public void SetSystem(SystemInfo? system)
    {
        System = system;
    }

    public SystemInfo? GetSystem()
    {
        return System;
    }

    public Transform GetTransform()
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();
        SpaceObjects.GetLocation(Id, ref position, ref orientation);
        return new Transform(orientation, position);
    }

    public Vector GetPosition()
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();
        SpaceObjects.GetLocation(Id, ref position, ref orientation);
        return position;
    }

    public Matrix3 GetOrientation()
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();
        SpaceObjects.GetLocation(Id, ref position, ref orientation);
        return orientation;
    }

    public void GetMotion(ref Vector velocity, ref Vector angularVelocity)
    {
        SpaceObjects.GetMotion(Id, ref velocity, ref angularVelocity);
    }

    public bool GetAttacker(uint ship, ref ControlledObject.Attacker? attacker)
    {
        float oldestTime = float.MaxValue;
        int oldestIndex = -1;
        int freeIndex = -1;

        for (int attackerIndex = 0; attackerIndex < 8; attackerIndex++)
        {
            ControlledObject.Attacker candidate = Attackers[attackerIndex];
            if (candidate.Ship == ship)
            {
                attacker = candidate;
                return true;
            }
            if (candidate.Ship == 0)
            {
                freeIndex = attackerIndex;
            }
            if (oldestTime > candidate.LastAttackTime)
            {
                oldestIndex = attackerIndex;
                oldestTime = candidate.LastAttackTime;
            }
        }

        attacker = Attackers[freeIndex != -1 ? freeIndex : oldestIndex];
        attacker.Clear();
        return true;
    }
}
