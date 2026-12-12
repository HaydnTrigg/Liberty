using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class CoreFastStatic
{
	public bool FastPilingAllowedFlag;
	public bool PhysicallyUnmovable;
	public bool IsInReviveList;
	public bool RotationInertiasAreEqual;
	public float UpperLimitRadius;
	public float MaxSurfaceDeviation;
	public PhysicsEnvironment Environment;

	internal FloatPoint _rotationInertia;

	public FloatPoint RotationSpeedDampFactor;

	internal FloatPoint _inverseRotationInertia;

	public float SpeedDampFactor;
	public float InverseObjectDiameter;

	public ObjectList Objects = new ObjectList();

	public CoreFrictionInfo FrictionInfo;

	public ref readonly FloatPoint GetInverseMasses() { return ref _inverseRotationInertia; }
	public float GetMass() { return _rotationInertia.HesseValue; }
	public ref readonly FloatPoint GetRotationInertia() { return ref _rotationInertia; }
	public ref readonly FloatPoint GetInverseRotationInertia() { return ref _inverseRotationInertia; }
	public float GetInverseMass() { return _inverseRotationInertia.HesseValue; }
}
