global using static Liberty.Physics.IVP_PERFORMANCE_ELEMENT;

namespace Liberty.Physics;

public enum IVP_PERFORMANCE_ELEMENT
{
	IVP_PE_PSI_START = 0,
	IVP_PE_PSI_UNIVERSE,
	IVP_PE_PSI_CONTROLLERS,
	IVP_PE_PSI_INTEGRATORS,
	IVP_PE_PSI_HULL,
	IVP_PE_PSI_SHORT_MINDISTS,
	IVP_PE_PSI_CRITICAL_MINDISTS,
	IVP_PE_PSI_END,
	IVP_PE_AT_INIT,
	IVP_PE_AT_COLLISION,
	IVP_PE_AT_INTEGRATORS,
	IVP_PE_AT_HULL,
	IVP_PE_AT_SHORT_MINDISTS,
	IVP_PE_AT_CRITICAL_MINDISTS,
	IVP_PE_AT_END,
	IVP_PE_USR1,
	IVP_PE_USR2,
	IVP_PE_MAX,
}

public interface IVP_PerformanceCounter
{
	void start_pcount();
	void pcount(IVP_PERFORMANCE_ELEMENT e);
	void stop_pcount();
	void environment_is_going_to_be_deleted(IVP_Environment env);
	void reset_and_print_performance_counters(IVP_Time current_time);
}

public partial class IVP_PerformanceCounter_Simple : IVP_PerformanceCounter
{
	public long ref_counter64;
	public IVP_PERFORMANCE_ELEMENT counting;
	public int count_PSIs;
	public int[,] counter = new int[(int)IVP_PE_MAX, 2];
	public IVP_Time time_of_last_reset;
}
