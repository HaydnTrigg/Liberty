namespace Liberty.Physics.World;

public sealed class PhysicsWorldParameters
{
	public float SimulationRate;
	public int MaxSpawnedMinDistances;
	public float MaxVelocity;
	public float MaxAngularVelocityPerPsi;
	public double Friction;
	public double Elasticity;
	public double MinTimeBetweenCollisions;
	public readonly float[] LookAheadWorld = new float[5];
	public readonly float[] LookAheadIntra = new float[5];
}
