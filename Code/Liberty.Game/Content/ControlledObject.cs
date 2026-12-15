using System.Diagnostics.CodeAnalysis;
using System;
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
            Ship = ObjectId.None;
            Anger = 0;
            LastAttackTime = 0;
            AngerTime = 0;
            Warned = false;
            Hostile = false;
        }

        public ObjectId Ship;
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
        public ObjectId Receiver;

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

    public ObjectId GetId()
    {
        return Id;
    }

    public string GetNickname()
    {
        return Nickname;
    }

    public ObjectId Id;
    public ReputationInstance? Reputation;
    public SystemInfo? System;
    public ControlledObject.Attacker[] Attackers = Arrays.New<ControlledObject.Attacker>(8);
    public string Nickname = "";
    public List<ControlledObject.Comm> Comms = new();

    public ControlledObject(NpcObjectInfo info)
    {
        Id = ObjectId.None;
        Reputation = info.Reputation.Object;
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
                RequiredSystem.SendComm(Id, entry.Receiver, entry.Voice, 0, StringId.None, null, 0.5f);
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

    public ReputationGroupId GetAffiliation()
    {
        if (Reputation != null)
        {
            return Reputation.GetAffiliation();
        }
        return ReputationGroupId.None;
    }

    public int GetReputation()
    {
        if (Reputation != null)
        {
            return Reputation.GetReputation();
        }
        return -1;
    }

    public ReputationInstance RequiredReputation =>
        Reputation ?? throw new InvalidOperationException("The object has no reputation.");

    public void SetSystem(SystemInfo? system)
    {
        System = system;
    }

    public SystemInfo? GetSystem()
    {
        return System;
    }

    public SystemInfo RequiredSystem =>
        System ?? throw new InvalidOperationException("The object is in no system.");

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

    public bool GetAttacker(ObjectId ship, [NotNullWhen(true)] ref ControlledObject.Attacker? attacker)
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
            if (candidate.Ship == ObjectId.None)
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
