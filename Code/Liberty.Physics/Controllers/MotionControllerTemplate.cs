using Liberty.Physics.Utility;

namespace Liberty.Physics.Controllers;

internal class MotionControllerTemplate
{
	public float ForceFactor;
	public float DampFactor;
	public float TorqueFactor;
	public float AngularDampFactor;
	public FloatPoint MaxTranslationForce;
	public float MaxTorque;

	public MotionControllerTemplate()
	{
		MaxTranslationForce.Set(1e6f, 1e6f, 1e6f);
		MaxTorque = 1e6f;
		ForceFactor = 0.8f;
		DampFactor = 1.0f;

		TorqueFactor = 0.8f;
		AngularDampFactor = 1.0f;
	}
}
