
namespace Liberty.Physics;

public partial class IVP_Template_Object
{
	public IVP_Template_Object()
	{
		this.name = null;
		return;
	}

	public void set_name(string s)
	{
		this.name = null;
		this.name = p_strdup(s);
		return;
	}
}

public partial class IVP_Template_Real_Object
{
	public IVP_Template_Real_Object()
	{
		this.mass = 1.0f;
		this.rot_inertia_is_factor = IVP_TRUE;
		this.rot_inertia.set(1.0f, 1.0f, 1.0f);
		this.auto_check_rot_inertia = 0.03f;
		this.speed_damp_factor = 0.01f;
		this.rot_speed_damp_factor.set(0.01f, 0.01f, 0.01f);
		this.pinned = IVP_FALSE;
		return;
	}

	public void set_nocoll_group_ident(string id)
	{
		if (id == null)
		{
			nocoll_group_ident[0] = 0;
			return;
		}
		if (id.Length > IVP_NO_COLL_GROUP_STRING_LEN)
		{
			throw ivp_fatal_error();
		}
		for (int i = 0; i < IVP_NO_COLL_GROUP_STRING_LEN; i++)
		{
			nocoll_group_ident[i] = i < id.Length ? (byte)id[i] : (byte)0;
		}
	}
}
