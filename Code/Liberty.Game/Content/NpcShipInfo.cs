using System;
using System.Collections.Generic;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Personalities;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public class NpcShipInfo : NpcDirectivesInfo
{
    public uint Loadout;

    public List<GoodCount> Cargo = new();

    public Matrix3 Orientation;

    public Vector Position;

    public int StateGraph;

    public Costume Costume = new();

    public uint Voice;

    public MetaBehaviorInfo? Behavior;

    public MetaBehaviorInfo RequiredBehavior => Behavior ?? throw new InvalidOperationException("The ship has no behavior.");

    public IdString Pilot = new();

    public float DespawnTime;

    public float DespawnTimer;

    public int DockIndex;

    public ObjectId SpawnObject;

    public List<uint> Labels = new();

    public ShipAi.Personality Personality = new();

    public NpcCreationType CreationType;

    public int Level;

    public NpcShipInfo Clone()
    {
        NpcShipInfo copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(NpcShipInfo other)
    {
        Reputation.Release();
        Reputation.CopyFrom(other.Reputation.Object);
        Base = other.Base;
        Nickname = other.Nickname;
        System = other.System;
        HitPoints = other.HitPoints;
        Formation = other.Formation;
        FormationPosition = other.FormationPosition;
        Leader = other.Leader;
        Members.Clear();
        Members.AddRange(other.Members);
        Directives.CopyFrom(other.Directives);
        Controller = other.Controller;
        Priority = other.Priority;
        ShipArchetype = other.ShipArchetype;
        Loadout = other.Loadout;
        Cargo.Clear();
        Cargo.AddRange(other.Cargo);
        Orientation = other.Orientation;
        Position = other.Position;
        StateGraph = other.StateGraph;
        Costume = other.Costume;
        Voice = other.Voice;
        Behavior = null;
        Behavior = other.Behavior;
        Pilot = other.Pilot;
        DespawnTime = other.DespawnTime;
        DespawnTimer = other.DespawnTimer;
        DockIndex = other.DockIndex;
        SpawnObject = other.SpawnObject;
        Labels.Clear();
        Labels.AddRange(other.Labels);
        Personality.CopyFrom(other.Personality);
        CreationType = other.CreationType;
        Level = other.Level;
    }

    public NpcShipInfo()
    {
        Loadout = 0;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        StateGraph = -1;
        Voice = 0;
        DespawnTime = ContentTime.NotSet;
        DespawnTimer = NpcDespawnTime.InWing;
        DockIndex = -1;
        SpawnObject = ObjectId.None;
        CreationType = NpcCreationType.Population;
        Level = 0;

        Orientation = Matrix3.Identity;
    }

    public static void ApplyArchetype(NpcShipInfo info, NpcShipArchetype? archetype, IdString? pilot, IdString? jobBlock)
    {
        if (archetype == null)
        {
            return;
        }

        info.Loadout = archetype.Loadout;
        info.ShipArchetype = archetype.ShipArchetype;
        ShipClasses.Get(info.ShipArchetype, info.Members);
        if (info.Nickname.Length == 0)
        {
            info.Nickname = archetype.Nickname.GetString();
        }
        info.StateGraph = archetype.StateGraph;
        info.Members.AddUnique(archetype.NpcClass);

        IdString job = jobBlock ?? new();

        if (!archetype.Pilot.IsEmpty())
        {
            info.Pilot = archetype.Pilot;
            Pilots.Apply(in info.Pilot, in job, info.Personality);
        }

        info.Level = archetype.Level;
        if (pilot is IdString given && !given.IsEmpty())
        {
            info.Pilot = given;
            Pilots.Apply(in given, in job, info.Personality);
        }
    }

    public static bool SetArchetype(NpcShipInfo info, uint archetype)
    {
        NpcShipArchetype? record = NpcShipArchetype.Find(archetype, ContentModule.Current._npcShipArchetypes);
        ApplyArchetype(info, record, null, null);
        return record != null;
    }

    public static void PickLooks(ReputationGroupId faction, Gender gender, NpcShipInfo info)
    {
        FactionProperties? properties = FactionProperties.Find(faction);
        if (properties == null)
        {
            return;
        }
        properties.PickCostume(gender, ref info.Costume);
        properties.PickVoice(gender != Gender.Male ? VoiceFlags.Female : VoiceFlags.Male, ref info.Voice);
    }
}
