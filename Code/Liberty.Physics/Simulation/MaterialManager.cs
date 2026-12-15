namespace Liberty.Physics.Simulation;

internal class MaterialManager
{
	public virtual void EnvironmentWillBeDeleted()
	{
	}

	internal static SimpleMaterial? s_simpleMaterial;

	public virtual float GetFrictionFactor(ContactSituation situation)
	{
		return situation.Materials[0].GetFrictionFactor() *
			situation.Materials[1].GetFrictionFactor();
	}

	public virtual float GetElasticity(ContactSituation situation)
	{
		return situation.Materials[0].GetElasticity() *
			situation.Materials[1].GetElasticity();
	}

	public MaterialManager()
	{
	}

	public virtual Material GetIndexedMaterial()
	{
		s_simpleMaterial ??= new SimpleMaterial(0.5f, 0.5f);
		return s_simpleMaterial;
	}
}
