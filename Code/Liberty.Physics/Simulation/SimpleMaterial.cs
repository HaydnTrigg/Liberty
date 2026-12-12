namespace Liberty.Physics.Simulation;

internal class SimpleMaterial : Material
{
	public float FrictionValue;
	public float Elasticity;

	public override float GetFrictionFactor()
	{
		return FrictionValue;
	}

	public override float GetElasticity()
	{
		return Elasticity;
	}

	public SimpleMaterial(float friction, float elasticity)
	{
		FrictionValue = friction;
		Elasticity = elasticity;
	}
}
