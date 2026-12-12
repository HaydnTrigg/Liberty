using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class CoreFastPsi : CoreFastStatic
{
	public MovementType MovementState;
	public bool TemporarilyUnmovable;
	public short ImpactsSinceLastPsi;
	public PhysicsTime TimeOfLastPsi;

	public float InverseDeltaTime;

	public FloatPoint RotationSpeedChange;
	public FloatPoint SpeedChange;
	public FloatPoint RotationSpeed;
	public FloatPoint Speed;

	public FloatPoint PositionWorldFromCoreLastPsi;
	public FloatPoint DeltaWorldFromCorePsis;
	public FloatQuaternion RotationWorldFromCoreLastPsi;
	public FloatQuaternion RotationWorldFromCoreNextPsi;
	public TransformMatrix WorldFromCoreLastPsi;
}
