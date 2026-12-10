namespace Liberty.Physics;

public partial class IVP_Event_Object
{
	public IVP_Environment environment;
	public IVP_Real_Object real_object;
}

public interface IVP_Listener_Object
{
	void event_object_deleted(IVP_Event_Object e);
	void event_object_created(IVP_Event_Object e);
	void event_object_revived(IVP_Event_Object e);
	void event_object_frozen(IVP_Event_Object e);
}
