using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public interface IPhysicsGolemUser
{
	void Predict(float deltaTime, out Vector position, out Vector velocity, out Quaternion orientation);
}
