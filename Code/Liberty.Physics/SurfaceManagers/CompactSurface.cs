using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.SurfaceManagers;

internal sealed class CompactSurface
{
	public const float DeviationStepSize = (1.0f / 250.0f);

	public FloatTriple MassCenter;
	public FloatTriple RotationInertia;
	public float UpperLimitRadius;
	public uint MaxFactorSurfaceDeviation;
	private readonly CompactLedgeTreeNode _ledgeTreeRoot;

	internal CompactSurface(CompactLedgeTreeNode ledgeTreeRoot) { _ledgeTreeRoot = ledgeTreeRoot; }

	public CompactLedgeTreeNode GetCompactLedgeTreeRoot()
	{
		return _ledgeTreeRoot;
	}
}
