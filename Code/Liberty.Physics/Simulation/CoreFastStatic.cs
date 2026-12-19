using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class CoreFastStatic
{
	public bool FastPilingAllowed;
	public bool PhysicallyUnmovable;
	public bool IsInReviveList;
	public bool RotationInertiasAreEqual;
	public float UpperLimitRadius;
	public float MaxSurfaceDeviation;
	public FloatPoint RotationInertia;

	public FloatPoint RotationSpeedDampFactor;

	public FloatPoint InverseRotationInertia;

	public float SpeedDampFactor;
	public float InverseObjectDiameter;

	public List<RealObject> Objects = new(1);

	public CoreFrictionInfo FrictionInfo;

	public float Mass => RotationInertia.HesseValue;
	public float InverseMass => InverseRotationInertia.HesseValue;
}
