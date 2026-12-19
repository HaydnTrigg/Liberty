namespace Liberty.Physics.Simulation;

internal sealed class Material(float friction, float elasticity)
{
	public static readonly Material Default = new(0.5f, 0.5f);

	public readonly float Friction = friction;
	public readonly float Elasticity = elasticity;
}
