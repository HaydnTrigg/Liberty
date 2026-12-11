
namespace Liberty.Physics;

public partial class IVP_Template_Real_Object
{
	public IVP_Template_Real_Object()
	{
		this.mass = 1.0f;
		this.rot_inertia_is_factor = true;
		this.rot_inertia.set(1.0f, 1.0f, 1.0f);
		this.auto_check_rot_inertia = 0.03f;
		this.speed_damp_factor = 0.01f;
		this.rot_speed_damp_factor.set(0.01f, 0.01f, 0.01f);
		return;
	}

	public void set_nocoll_group_ident(string id)
	{
		if (id == null)
		{
			nocoll_group_ident = "";
			return;
		}
		if (id.Length > IVP_NO_COLL_GROUP_STRING_LEN)
		{
			throw ivp_fatal_error();
		}
		int end = id.IndexOf('\0');
		nocoll_group_ident = end >= 0 ? id[..end] : id;
	}
}
