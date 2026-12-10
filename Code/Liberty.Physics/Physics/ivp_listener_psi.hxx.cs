namespace Liberty.Physics;

public partial class IVP_Event_PSI
{
	public IVP_Environment environment;
}

public interface IVP_Listener_PSI
{
	void event_PSI(IVP_Event_PSI e);
	void environment_will_be_deleted(IVP_Environment env);
}
