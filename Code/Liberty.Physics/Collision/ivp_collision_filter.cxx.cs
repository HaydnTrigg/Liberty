
namespace Liberty.Physics;

public partial class IVP_Collision_Filter_Coll_Group_Ident
{
	public bool check_objects_for_collision_detection(IVP_Real_Object object0, IVP_Real_Object object1)
	{
		string id0 = object0.nocoll_group_ident;
		string id1 = object1.nocoll_group_ident;
		if (id0.Length == 0 || id1.Length == 0)
		{
			return true;
		}

		if (id0 == id1)
		{
			return (false);
		}

		return (true);
	}

	public IVP_Collision_Filter_Coll_Group_Ident()
	{
	}

	public virtual void environment_will_be_deleted()
	{
		return;
	}
}
