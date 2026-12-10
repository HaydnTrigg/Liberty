
using System;
using System.Diagnostics;

namespace Liberty.Physics;

public partial class IVP_PerformanceCounter_Simple
{
	public void reset_and_print_performance_counters(IVP_Time current_time)
	{
		IVP_DOUBLE diff = count_PSIs;
		if (diff == 0.0f) return;

		IVP_DOUBLE collision = counter[(int)IVP_PE_PSI_UNIVERSE, 0] + counter[(int)IVP_PE_PSI_SHORT_MINDISTS, 0] +
			counter[(int)IVP_PE_PSI_CRITICAL_MINDISTS, 0] + counter[(int)IVP_PE_PSI_HULL, 0] +
			counter[(int)IVP_PE_AT_INIT, 0];
		IVP_DOUBLE dynamics = counter[(int)IVP_PE_PSI_CONTROLLERS, 0] + counter[(int)IVP_PE_PSI_INTEGRATORS, 0];
		IVP_DOUBLE sum = collision + dynamics;

		IVP_DOUBLE factor = .001f / diff;

		ivp_message(string.Format(
			"TOT {0,2:F1}% {1,2:F2} COLL {2,2:F2}  DYN {3,2:F2}     det:  UNIV: {4,2:F2} CONTR: {5,2:F2} INTEGR: {6,2:F2} " +
			"HULL: {7,2:F2} SHORT: {8,2:F2} CRITIC: {9,2:F2} AT {10,2:F2}\n",
			sum * factor * 66.0f * (100.0 * 0.001),
			(double)(sum * factor), (double)(collision * factor), (double)(dynamics * factor),
			(double)(counter[(int)IVP_PE_PSI_UNIVERSE, 0] * factor),
			(double)(counter[(int)IVP_PE_PSI_CONTROLLERS, 0] * factor),
			(double)(counter[(int)IVP_PE_PSI_INTEGRATORS, 0] * factor),
			(double)(counter[(int)IVP_PE_PSI_HULL, 0] * factor),
			(double)(counter[(int)IVP_PE_PSI_SHORT_MINDISTS, 0] * factor),
			(double)(counter[(int)IVP_PE_PSI_CRITICAL_MINDISTS, 0] * factor),
			(double)(counter[(int)IVP_PE_AT_INIT, 0] * factor)));

		ref_counter64 = 0;
		counting = 0;
		count_PSIs = 0;
		Array.Clear(counter);
		time_of_last_reset = default;
		time_of_last_reset = current_time;
	}

	public virtual void environment_is_going_to_be_deleted(IVP_Environment env)
	{
	}

	public IVP_PerformanceCounter_Simple()
	{
	}

	public virtual void pcount(IVP_PERFORMANCE_ELEMENT el)
	{
		long Profile_Counter;
		long Profile_Freq;

		if (el == IVP_PE_PSI_UNIVERSE)
		{
			count_PSIs++;
		}

		Profile_Counter = Stopwatch.GetTimestamp();
		Profile_Freq = Stopwatch.Frequency;

		int diff0 = (int)(Profile_Counter - ref_counter64);
		ref_counter64 = Profile_Counter;

		counter[(int)counting, 0] = ToInt(counter[(int)counting, 0] + 1e6 * (double)(diff0) / (double)(Profile_Freq));
		counting = el;
	}

	public virtual void start_pcount()
	{
		counting = IVP_PE_PSI_START;
	}

	public virtual void stop_pcount() {; }
}
