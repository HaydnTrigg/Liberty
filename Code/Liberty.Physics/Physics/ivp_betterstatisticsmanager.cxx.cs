
namespace Liberty.Physics;

internal static class ivp_betterstatisticsmanager_cxx
{
	internal static IVP_DOUBLE time_of_last_update = (float)0.0;
}

public partial class IVP_BetterStatisticsmanager
{
	public void set_simulation_time(IVP_DOUBLE time)
	{
		this.simulation_time = time;

		if ((simulation_time - ivp_betterstatisticsmanager_cxx.time_of_last_update) < this.update_interval)
		{
			this.update_delayed = IVP_TRUE;
			return;
		}
		ivp_betterstatisticsmanager_cxx.time_of_last_update = this.simulation_time;
		this.update_delayed = IVP_FALSE;

		return;
	}

	public IVP_BetterStatisticsmanager()
	{
		this.enabled = IVP_TRUE;
		this.update_interval = (float)1.0;
		this.update_delayed = IVP_TRUE;

		return;
	}
}
