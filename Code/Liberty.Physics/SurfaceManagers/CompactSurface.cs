using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.SurfaceManagers;

internal sealed class CompactSurface(CompactLedgeTreeNode ledgeTreeRoot)
{
	public const float DeviationStepSize = (1.0f / 250.0f);

	public FloatTriple MassCenter;
	public FloatTriple RotationInertia;
	public float UpperLimitRadius;
	public uint MaxFactorSurfaceDeviation;
	public readonly CompactLedgeTreeNode LedgeTreeRoot = ledgeTreeRoot;
}
