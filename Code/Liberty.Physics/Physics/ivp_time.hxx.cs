namespace Liberty.Physics;

public partial class IVP_Time_Event_PSI : IVP_Time_Event
{
	public IVP_Time_Event_PSI() { }
}

public abstract partial class IVP_Event_Manager
{
}

public partial class IVP_Event_Manager_Standard : IVP_Event_Manager
{
}

public partial class IVP_Time_Manager
{
	public IVP_Event_Manager event_manager;
	public IVP_U_Min_List min_hash;
	public IVP_Time_Event_PSI psi_event;
	public IVP_Time base_time;
}
