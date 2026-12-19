using Liberty.Physics.Collisions;

namespace Liberty.Physics.Simulation;

internal static class FrictionManager
{
	public static ContactPoint? GetAssociatedContactPoint(MinDistance minDistance)
	{
		FrictionSynapse? synapse;
		RealObject firstObject = minDistance.GetSynapse(0).LinkedObject;
		RealObject secondObject = minDistance.GetSynapse(1).LinkedObject;
		for (synapse = firstObject.FrictionSynapses; synapse != null; synapse = synapse.Next)
		{
			ContactPoint contactPoint = synapse.ContactPoint;
			if (contactPoint.GetSynapse(0).OwnerObject == secondObject || contactPoint.GetSynapse(1).OwnerObject == secondObject)
			{
				if (contactPoint.IsSameAs(minDistance))
				{
					return contactPoint;
				}
			}
		}
		return null;
	}

	public static ContactPoint? GenerateContactPoint(MinDistance minDistance, ref bool wasGenerated)
	{
		if (minDistance.Status != MinDistanceStatus.Exact)
		{
			wasGenerated = false;
			return null;
		}

		ContactPoint? existingContactPoint = GetAssociatedContactPoint(minDistance);
		if (existingContactPoint != null)
		{
			wasGenerated = false;
			return existingContactPoint;
		}

		ContactPoint contactPoint = new ContactPoint(minDistance);

		wasGenerated = true;
		return contactPoint;
	}
}
