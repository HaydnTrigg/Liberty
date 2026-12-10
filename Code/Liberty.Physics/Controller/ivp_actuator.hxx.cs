namespace Liberty.Physics;

public partial class IVP_Anchor
{
	internal IVP_Anchor anchor_next_in_object;
	internal IVP_Anchor anchor_prev_in_object;

	public IVP_Real_Object l_anchor_object;
	public IVP_U_Float_Point object_pos;
	public IVP_U_Float_Point core_pos;
	public IVP_Actuator l_actuator;

	public IVP_Anchor() { }

	public IVP_Anchor get_next_anchor() { return anchor_next_in_object; }
	public IVP_Anchor get_prev_anchor() { return anchor_prev_in_object; }

	public IVP_Real_Object anchor_get_real_object() { return l_anchor_object; }
}

public abstract partial class IVP_Actuator
{
	public abstract void anchor_will_be_deleted_event(IVP_Anchor del_anchor);
}
