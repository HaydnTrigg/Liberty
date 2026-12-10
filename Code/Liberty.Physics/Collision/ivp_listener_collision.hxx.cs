namespace Liberty.Physics;

public partial class IVP_Event_Collision
{
	public IVP_FLOAT d_time_since_last_collision;
	public IVP_Contact_Situation contact_situation;
}

public interface IVP_Listener_Collision
{
	void event_post_collision(IVP_Event_Collision e);
}
