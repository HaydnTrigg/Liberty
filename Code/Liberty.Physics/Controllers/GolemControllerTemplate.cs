using Liberty.Engine.Mathematics;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Controllers;

internal class GolemControllerTemplate : MotionControllerTemplate
{
	public float MaxDeltaPosition;
	public float MaxDeltaOrientation;

	public GolemControllerTemplate()
	{
		MaxDeltaPosition = 10.0f;
		MaxDeltaOrientation = (float)(0.5f * MathConstants.Pi);
	}
}
