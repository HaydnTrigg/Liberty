namespace Liberty.Physics.Utility;

internal static class PhysicsRandom
{
	private static int s_seed = 1;

	public static float NextFloat()
	{
		s_seed *= 75;
		float result = (s_seed & 0xffff) / (float)0x10000;
		return result;
	}

	public static void SetSeed(int seed)
	{
		if (seed == 0) seed = 1;
		s_seed = seed;
	}

	public static int GetSeed()
	{
		return s_seed;
	}
}
