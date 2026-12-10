namespace Liberty.Physics;

public static partial class ivu_types
{
	private static int IVP_RAND_SEED = 1;

	public static IVP_FLOAT ivp_rand()
	{
		IVP_RAND_SEED *= 75;
		IVP_FLOAT res = (IVP_RAND_SEED & 0xffff) / (float)0x10000;
		return res;
	}

	public static void ivp_srand(int seed)
	{
		if (seed == 0) seed = 1;
		IVP_RAND_SEED = seed;
	}

	public static int ivp_srand_read()
	{
		return IVP_RAND_SEED;
	}
}
