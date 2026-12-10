
namespace Liberty.Physics;

internal static class ivp_collision_filter_cxx
{
	internal static int strncmp(System.ReadOnlySpan<byte> s1, System.ReadOnlySpan<byte> s2, int n)
	{
		for (int i = 0; i < n; i++)
		{
			int c1 = s1[i];
			int c2 = s2[i];
			if (c1 != c2) return c1 - c2;
			if (c1 == 0) return 0;
		}
		return 0;
	}
}

public partial class IVP_Collision_Filter_Coll_Group_Ident
{
	public IVP_BOOL check_objects_for_collision_detection(IVP_Real_Object object0, IVP_Real_Object object1)
	{
		System.ReadOnlySpan<byte> id0 = object0.nocoll_group_ident;
		System.ReadOnlySpan<byte> id1 = object1.nocoll_group_ident;
		if (id0[0] == 0 || id1[0] == 0)
		{
			return IVP_TRUE;
		}

		if (ivp_collision_filter_cxx.strncmp(id0, id1, IVP_NO_COLL_GROUP_STRING_LEN) == 0)
		{
			return (IVP_FALSE);
		}

		return (IVP_TRUE);
	}

	public IVP_Collision_Filter_Coll_Group_Ident(IVP_BOOL delete_on_env_delete_in)
	{
		this.delete_on_env_delete = delete_on_env_delete_in;
		return;
	}

	public virtual void environment_will_be_deleted(IVP_Environment environment)
	{
		if (this.delete_on_env_delete != IVP_FALSE)
		{
		}
		return;
	}
}
