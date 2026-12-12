namespace Liberty.Game.Common.Ai;

public class RepairManager : ReadOnlySpaceObject.CargoEnumerator
{
    public PilotState? Pilot;
    public HullHelper Hull = new();
    public ShieldHelper Shield = new();
    public float TimeSinceCargoCount;

    public override bool Cargo(ushort id, Archetype.Equipment? archetype, uint count)
    {
        Archetype.ClassType type = archetype.GetClassType();
        if (type == Archetype.ClassType.RepairKit)
        {
            Hull.CargoId = id;
            Hull.Count += (int)count;
        }
        else if (type == Archetype.ClassType.ShieldBattery)
        {
            Shield.CargoId = id;
            Shield.Count += (int)count;
        }
        return true;
    }

    public void Initialize(PilotState? pilot)
    {
        if (pilot.Ship.Get() == null)
        {
            return;
        }
        Pilot = pilot;
        TimeSinceCargoCount = 0.0f;
        Hull.Count = 0;
        Shield.Count = 0;
        Pilot.Ship.Get().EnumerateCargo(this);
    }

    public void Update(float deltaTime)
    {
        TimeSinceCargoCount += deltaTime;
        if (TimeSinceCargoCount > CargoCountInterval)
        {
            TimeSinceCargoCount = 0.0f;
            Hull.Count = 0;
            Shield.Count = 0;
            Pilot.Ship.Get().EnumerateCargo(this);
        }
        Hull.Update(deltaTime, Pilot.Ship.Get());
        Shield.Update(deltaTime, Pilot.Ship.Get());
    }

    public void SetPersonality()
    {
        if (Pilot != null)
        {
            ShipAi.Personality personality = PilotState.GetPersonalitySource(Pilot).Personality;
            Hull.PreDelay = personality.Repair.UseHullRepairPreDelay;
            Hull.PostDelay = personality.Repair.UseHullRepairPostDelay;
            Hull.AtDamagePercent = personality.Repair.UseHullRepairAtDamagePercent;
            Shield.PreDelay = personality.Repair.UseShieldRepairPreDelay;
            Shield.PostDelay = personality.Repair.UseShieldRepairPostDelay;
            Shield.AtDamagePercent = personality.Repair.UseShieldRepairAtDamagePercent;
        }
    }

    internal const float CargoCountInterval = 3.0f;
}
