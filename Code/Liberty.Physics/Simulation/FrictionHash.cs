using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class FrictionHash : ValueHashStore<FrictionInfoForCore>
{
	public void AddFrictionInfo(FrictionInfoForCore frictionInfo)
	{
		Add(frictionInfo.OwnerSystem, frictionInfo);
	}

	public FrictionInfoForCore RemoveFrictionInfo(FrictionInfoForCore frictionInfo)
	{
		return Remove(frictionInfo.OwnerSystem);
	}

	public FrictionInfoForCore? FindFrictionInfo(FrictionSystem frictionSystem)
	{
		return Find(frictionSystem);
	}

	public FrictionHash(int size) : base(size) { }
}
