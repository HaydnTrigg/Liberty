namespace Liberty.Physics;

public partial class IVP_Cache_Ball
{
	public IVP_Cache_Object cache_object;
	public IVP_Ball @object;

	public struct tmp_union
	{
		public IVP_Synapse_Real synapse;
	}

	public tmp_union tmp;
}

public unsafe partial class IVP_Cache_Ledge_Point
{
	internal IVP_Compact_Poly_Point* compact_poly_points;
	internal IVP_Compact_Ledge* compact_ledge;

	public IVP_Cache_Object clp_cache_object;
	public IVP_Real_Object clp_object;

	public struct tmp_union
	{
		private object elem;
		public IVP_Synapse_Real synapse
		{
			readonly get => (IVP_Synapse_Real)elem;
			set => elem = value;
		}
		public IVP_Synapse_Friction synapse_friction
		{
			readonly get => (IVP_Synapse_Friction)elem;
			set => elem = value;
		}
	}

	public tmp_union tmp;

	public IVP_Compact_Ledge* get_compact_ledge() { return this.compact_ledge; }
	public IVP_Cache_Object get_object_cache() { return this.clp_cache_object; }
	public IVP_Core get_core() { return this.clp_object.get_core(); }

	public void init_cache_ledge_point(IVP_Real_Object obj, IVP_Compact_Ledge* ledge)
	{
		compact_ledge = ledge;
		clp_cache_object = obj.get_cache_object();
		clp_object = obj;
		compact_poly_points = ledge->get_point_array();
	}

	public void remove_reference()
	{
		clp_cache_object.remove_reference();
	}

	public IVP_Cache_Ledge_Point(IVP_Real_Object obj, IVP_Compact_Ledge* ledge)
	{
		this.init_cache_ledge_point(obj, ledge);
	}

	public IVP_Cache_Ledge_Point() { }
}
