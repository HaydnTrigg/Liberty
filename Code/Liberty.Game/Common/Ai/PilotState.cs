using System;

namespace Liberty.Game.Common.Ai;

public class PilotState : SystemManager
{
    public readonly BehaviorManager Manager;
    public Watcher<SpaceObject> Ship = new();
    public bool UsesLeaderPersonality;
    public ThrustManager Thrust;
    public readonly Surroundings Surroundings;
    public readonly WeaponControl Weapons;
    public readonly Countermeasures Countermeasures;
    public readonly Formation Formation;
    public readonly TargetManager Targets;
    public readonly TractorManager Tractor;
    public readonly RepairManager Repair;
    public readonly ShipInfo OwnShip;
    public ShipAi.Personality Personality = new();

    protected virtual void Destruct()
    {
        Tractor.Delete();
        Formation.Delete();
        Weapons.Delete();
        Surroundings.Delete();
        Ship.Delete();
    }

    public void Delete() => Destruct();

    public SpaceObject RequiredShip => Ship.Get() ?? throw new InvalidOperationException("The pilot's ship is gone.");

    public PilotState(SpaceObject ship, BehaviorManager manager)
    {
        Ship.Set(ship);
        Manager = manager;
        UsesLeaderPersonality = false;
        Surroundings = new(this);
        Weapons = new(this);
        Countermeasures = new(this);
        Formation = new(this);
        Targets = new(this);
        Tractor = new(this);
        Repair = new(this);
        Thrust = new(this);
        OwnShip = new(ship, ship);
    }

    public void Initialize()
    {
        Surroundings.Initialize();
        Thrust.Initialize();
        Weapons.Initialize();
        Targets.Initialize();
        Tractor.Initialize();
        Repair.Initialize();
        Countermeasures.Initialize();
    }

    public void Update(float deltaTime)
    {
        if (Ship.Get() is SpaceObject ship)
        {
            OwnShip.Set(ship, ship);
        }
        Surroundings.Invalidate();
        Targets.Update(deltaTime);
        Weapons.Update(deltaTime);
        Countermeasures.Update(deltaTime);
        Thrust.Update();
        Surroundings.Update(deltaTime);
        Repair.Update(deltaTime);
        Formation.Update(deltaTime);

        if (UsesLeaderPersonality && !OwnShip.IsPlayer() && Personality.Formation.LeaderMakesMeTougher && Formation.GetLeader() == null)
        {
            UsesLeaderPersonality = false;
            Personality.Formation.LeaderMakesMeTougher = false;
            UpdatePersonality();
        }
    }

    public void UpdatePersonality()
    {
        Weapons.SetPersonality();
        Surroundings.SetPersonality();
        Repair.SetPersonality();
        Formation.UpdatePersonality();
    }

    public void ObjectDestroyed(ObjectId objectId)
    {
        Formation.ObjectDestroyed(objectId);
    }

    internal static PilotState GetPersonalitySource(PilotState state)
    {
        if (!state.OwnShip.IsPlayer() && state.Personality.Formation.LeaderMakesMeTougher)
        {
            if (state.Formation.GetLeader() is SpaceObject leader)
            {
                if (EquippedObject.Cast(leader.GetCommonObject()) is EquippedObject equippedObject)
                {
                    if (equippedObject.GetBehaviorInterface() is BehaviorManager manager)
                    {
                        state.UsesLeaderPersonality = true;
                        return manager.Pilot;
                    }
                }
            }
        }
        return state;
    }
}
