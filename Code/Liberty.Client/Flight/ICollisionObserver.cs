namespace Liberty.Client.Flight;

public interface ICollisionObserver
{
    void Begin();

    void Observe(PhysicsSystem.CollisionEvent collision);
}
