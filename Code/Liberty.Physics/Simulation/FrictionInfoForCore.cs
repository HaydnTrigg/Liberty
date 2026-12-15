using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class FrictionInfoForCore
{
	public VectorList<ContactPoint> FrictionSprings = new VectorList<ContactPoint>();
	public required FrictionSystem OwnerSystem;

	public void AddContactPoint(ContactPoint contactPoint)
	{
		FrictionSprings.Add(contactPoint);
	}

	public void RemoveContactPoint(ContactPoint contactPoint)
	{
		FrictionSprings.Remove(contactPoint);
	}

	public int GetContactPointCount()
	{
		return FrictionSprings.Count();
	}
}
