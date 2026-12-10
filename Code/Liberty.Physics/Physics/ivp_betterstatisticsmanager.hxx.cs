namespace Liberty.Physics;

public partial class IVP_BetterStatisticsmanager_Data_Entity
{
}

public interface IVP_BetterStatisticsmanager_Callback_Interface
{
	void output_request(IVP_BetterStatisticsmanager_Data_Entity entity);
	void enable();
	void disable();
}

public partial class IVP_BetterStatisticsmanager
{
	internal IVP_BOOL enabled;
	internal IVP_U_Vector<IVP_BetterStatisticsmanager_Callback_Interface> output_callbacks = new IVP_U_Vector<IVP_BetterStatisticsmanager_Callback_Interface>();
	internal IVP_U_Vector<IVP_BetterStatisticsmanager_Data_Entity> data_entities = new IVP_U_Vector<IVP_BetterStatisticsmanager_Data_Entity>();
	internal IVP_DOUBLE simulation_time;

	public IVP_BOOL update_delayed;

	public IVP_DOUBLE update_interval;
}
