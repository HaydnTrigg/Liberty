namespace Liberty.Game.Common.Ai;

public class PilotState : SystemManager
{
    public BehaviorManager? Manager;
    public Watcher<SpaceObject> Ship = new();
    public SpaceObjectDatabase? Database;
    public bool UsesLeaderPersonality;
    public ThrustManager Thrust = new();
    public Surroundings Surroundings = new();
    public WeaponControl Weapons = new();
    public Countermeasures Countermeasures = new();
    public Formation Formation = new();
    public TargetManager Targets = new();
    public TractorManager Tractor = new();
    public RepairManager Repair = new();
    public ShipInfo OwnShip = new();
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

    public PilotState()
    {
        Ship.Set(null);
        Manager = null;
        Database = null;
        UsesLeaderPersonality = false;
    }

    public void Initialize(SpaceObject? ship, BehaviorManager? manager)
    {
        Ship.Set(ship);
        Manager = manager;
        Surroundings.Initialize(this);
        if (Ship.Get() != null)
        {
            OwnShip.Set(Ship.Get(), Ship.Get());
        }
        Thrust.Initialize(this);
        Weapons.Initialize(this);
        Formation.Initialize(this);
        Targets.Initialize(this);
        Tractor.Initialize(this);
        Repair.Initialize(this);
        Countermeasures.Initialize(this);
    }

    public void Update(float deltaTime)
    {
        if (Ship.Get() != null)
        {
            OwnShip.Set(Ship.Get(), Ship.Get());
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

    public void SetDatabase(SpaceObjectDatabase? database)
    {
        Database = database;
        Surroundings.SetDatabase(database);
    }

    public void UpdatePersonality()
    {
        Weapons.SetPersonality();
        Surroundings.SetPersonality();
        Repair.SetPersonality();
        Formation.UpdatePersonality();
    }

    public void ObjectDestroyed(uint objectId)
    {
        Formation.ObjectDestroyed(objectId);
    }

    internal static PilotState? GetPersonalitySource(PilotState? state)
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
                        return BehaviorManager.GetPilotState(manager);
                    }
                }
            }
        }
        return state;
    }
}
