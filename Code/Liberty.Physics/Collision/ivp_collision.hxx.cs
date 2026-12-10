using System;

namespace Liberty.Physics;

public interface IVP_Collision_Delegator
{
	void collision_is_going_to_be_deleted_event(IVP_Collision t);

	void change_spawned_mindist_count(int change) {; }
	int get_spawned_mindist_count() { return -1; }
}

public interface IVP_Collision_Delegator_Root : IVP_Collision_Delegator
{
	void object_is_removed_from_collision_detection(IVP_Real_Object obj);

	IVP_Collision delegate_collisions_for_object(IVP_Real_Object base_object, IVP_Real_Object colliding_element);

	void environment_is_going_to_be_deleted_event(IVP_Environment env);
}

public abstract unsafe partial class IVP_Collision : IVP_Time_Event, IVP_U_FVector_Elem
{
	public IVP_Collision_Delegator delegator;
	public IVP_Array2<int> fvector_index;

	public int get_fvector_index(int i) { return fvector_index[i]; }

	public void set_fvector_index(int old, int i)
	{
		if (fvector_index[0] == old)
		{
			fvector_index[0] = i;
		}
		else
		{
			fvector_index[1] = i;
		}
	}

	public abstract void get_objects(Span<IVP_Real_Object> objects_out);
	public abstract void get_ledges(IVP_Compact_Ledge** ledges_out);

	public virtual void delegator_is_going_to_be_deleted_event(IVP_Collision_Delegator del)
	{
		Delete();
	}

	public void Delete() => Destruct();

	public IVP_Collision(IVP_Collision_Delegator d) { delegator = d; fvector_index[0] = fvector_index[1] = -1; }
}
