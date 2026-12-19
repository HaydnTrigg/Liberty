using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class FrictionInfoForCore
{
	public List<ContactPoint> FrictionSprings = new List<ContactPoint>();
	public required FrictionSystem OwnerSystem;

	public void AddContactPoint(ContactPoint contactPoint) => FrictionSprings.Add(contactPoint);

	public void RemoveContactPoint(ContactPoint contactPoint) => FrictionSprings.RemoveLast(contactPoint);

	public int ContactPointCount => FrictionSprings.Count;
}
