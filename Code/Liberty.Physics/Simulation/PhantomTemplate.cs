namespace Liberty.Physics.Simulation;

internal class PhantomTemplate
{
	public bool ManageIntrudingObjects;
	public float ExitPolicyExtraRadius;
	public bool FullCollision;

	public PhantomTemplate()
	{
		ExitPolicyExtraRadius = 0.5f;
	}
}
