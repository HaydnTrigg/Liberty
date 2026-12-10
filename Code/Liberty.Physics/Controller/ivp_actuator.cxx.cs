namespace Liberty.Physics;

public partial class IVP_Anchor
{
	public void object_is_going_to_be_deleted_event(IVP_Real_Object obj)
	{
		l_actuator.anchor_will_be_deleted_event(this);
	}
}
