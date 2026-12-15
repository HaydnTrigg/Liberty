using System.IO;
using static System.FormattableString;

namespace Liberty.Game.Content;

public class SpaceAttackParameters : RandomEncounterParameters
{
    public const string Name = "SPParams";
    public AttackActivation Activation;
    public Vector Location;
    public int LocationRadiusSquared;
    public float TimeMax;
    public float TimeMin;
    public float Time;
    public SystemZone? Zone;
    public SystemZone RequiredZone => Zone ?? throw new System.InvalidOperationException("The attack has no zone.");

    public SpaceAttackParameters()
    {
        Activation = AttackActivation.None;
        Location = new Vector(0.0f, 0.0f, 0.0f);
        LocationRadiusSquared = 2500 * 2500;
        TimeMax = 300.0f;
        TimeMin = 180.0f;
        Time = 0.0f;
        Zone = null;
    }

    public override void Dump(TextWriter file)
    {
        file.WriteLine("encounter_type = SP_Attack");

        if (Activation == AttackActivation.Time)
        {
            file.WriteLine(Invariant($"activation_type = time, {TimeMin:F6}, {TimeMax:F6}"));
        }
        else if (Activation == AttackActivation.Location)
        {
            file.WriteLine(Invariant($"activation_type = location, {Location.X:F6}, {Location.Y:F6}, {Location.Z:F6}, {LocationRadiusSquared}"));
        }
        else
        {
            file.WriteLine(Invariant($"activation_type = time_cumulative, {Time:F6}"));
        }

        if (TargetName.Length != 0)
        {
            file.WriteLine(Invariant($"target_ship_name = {TargetName}"));
        }

        foreach ((RandomEncounterParameters.ShipGroup group, float _) in Groups)
        {
            file.Write(Invariant($"formation = {group.Name.GetString()}, {group.Weight:F6}, {group.MinShips}, {group.MaxShips}"));
            foreach ((VectorSet<uint> classes, float weight) in group.Choices)
            {
                IdString shipClass = new();
                ShipClasses.Pick(ref shipClass, classes);
                file.Write(Invariant($", {shipClass.Id}, {weight:F6}"));
            }
            file.WriteLine();
        }

        if (MinEncounters != 0)
        {
            if (MaxEncounters == 0)
            {
                MaxEncounters = Groups.Count;
            }
            file.WriteLine(Invariant($"num_forms = {MinEncounters}, {MaxEncounters}"));
        }

        foreach ((Vector spawn, float _) in Spawns)
        {
            file.WriteLine(Invariant($"formation_position = {spawn.X:F6}, {spawn.Y:F6}, {spawn.Z:F6}"));
        }

        if (Faction != ReputationGroupId.None)
        {
            file.WriteLine(Invariant($"attacker_rep = {Faction}"));
        }

        if (Pilot.Id != 0)
        {
            file.WriteLine(Invariant($"pilot_id = {Pilot.Id}"));
        }
    }
}
