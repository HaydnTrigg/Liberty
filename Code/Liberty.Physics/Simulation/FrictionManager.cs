using Liberty.Physics.Collisions;

namespace Liberty.Physics.Simulation;

internal class FrictionManager
{
	public static ContactPoint? GetAssociatedContactPoint(MinDistance minDistance)
	{
		{
			FrictionSynapse? synapse;
			RealObject firstObject = minDistance.GetSynapse(0).GetObject();
			RealObject secondObject = minDistance.GetSynapse(1).GetObject();
			for (synapse = firstObject.GetFirstFrictionSynapse(); synapse != null; synapse = synapse.GetNext())
			{
				ContactPoint contactPoint = synapse.GetContactPoint();
				if (contactPoint.GetSynapse(0).GetObject() == secondObject || contactPoint.GetSynapse(1).GetObject() == secondObject)
				{
					if (contactPoint.IsSameAs(minDistance))
					{
						return contactPoint;
					}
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
