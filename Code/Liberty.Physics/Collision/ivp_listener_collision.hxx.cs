global using static Liberty.Physics.IVP_LISTENER_COLLISION_CALLBACKS;

namespace Liberty.Physics;

public partial class IVP_Event_Collision
{
	public IVP_FLOAT d_time_since_last_collision;
	public IVP_Environment environment;
	public IVP_Contact_Situation contact_situation;
}

public partial class IVP_Event_Friction
{
	public IVP_Environment environment;
	public IVP_Contact_Situation contact_situation;
	public IVP_Contact_Point friction_handle;
}

public enum IVP_LISTENER_COLLISION_CALLBACKS
{
	IVP_LISTENER_COLLISION_CALLBACK_POST_COLLISION = 0x01,
	IVP_LISTENER_COLLISION_CALLBACK_OBJECT_DELETED = 0x02,
	IVP_LISTENER_COLLISION_CALLBACK_FRICTION = 0x04,
}

public interface IVP_Listener_Collision
{
	int get_enabled_callbacks();

	void event_post_collision(IVP_Event_Collision e) {; }

	void event_collision_object_deleted(IVP_Real_Object obj) {; }

	void event_friction_created(IVP_Event_Friction e) {; }

	void event_friction_deleted(IVP_Event_Friction e) {; }
}
