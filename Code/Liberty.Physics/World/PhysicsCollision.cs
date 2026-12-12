using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public struct PhysicsCollision
{
	public object? FirstUser;
	public object? SecondUser;
	public uint FirstPart;
	public uint SecondPart;
	public Vector Position;
	public Vector Normal;
	public Vector Speed;
}
