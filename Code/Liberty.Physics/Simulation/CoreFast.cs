using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class CoreFast : CoreFastPsi
{
	public FloatPoint RotationAxisWorldSpace;
	public float CurrentSpeed;
	public float AbsoluteOmega;
	public float MaxSurfaceRotationSpeed;
}
