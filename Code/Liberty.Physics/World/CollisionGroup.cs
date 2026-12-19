namespace Liberty.Physics.World;

public readonly record struct CollisionGroup(uint Value)
{
	public static CollisionGroup None => default;
}
