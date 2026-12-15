namespace Liberty.Physics.World;

public interface IPhysicsPhantomUser
{
	void ObjectEntered(IPhysicsObjectUser user);

	void ObjectLeft(IPhysicsObjectUser user);
}
