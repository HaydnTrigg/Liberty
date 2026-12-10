global using static Liberty.Physics.IVP_SYNAPSE_POLYGON_STATUS;
global using static Liberty.Physics.IVP_MINIMAL_DIST_STATUS;
global using static Liberty.Physics.IVP_MINIMAL_DIST_RECALC_RESULT;
global using static Liberty.Physics.IVP_COLL_TYPE;
global using static Liberty.Physics.IVP_MINDIST_FUNCTION;

using System;

namespace Liberty.Physics;

public enum IVP_SYNAPSE_POLYGON_STATUS
{
	IVP_ST_POINT = 0,
	IVP_ST_EDGE = 1,
	IVP_ST_TRIANGLE = 2,
	IVP_ST_BALL = 3,
	IVP_ST_MAX_LEGAL = 4,
	IVP_ST_BACKSIDE = 5,
}

public unsafe partial class IVP_Synapse : IVP_Listener_Hull
{
	public IVP_Synapse next, prev;
	public IVP_Real_Object l_obj;
	public IVP_Compact_Edge* edge;

	protected internal IVP_Mindist_Base mindist;
	protected internal short status;

	public override IVP_HULL_ELEM_TYPE get_type() { return IVP_HULL_ELEM_POLYGON; }

	public IVP_Real_Object get_object() { return l_obj; }
	public IVP_SYNAPSE_POLYGON_STATUS get_status() { return (IVP_SYNAPSE_POLYGON_STATUS)status; }
	public IVP_Compact_Edge* get_edge() { return edge; }
	public IVP_Mindist_Base get_synapse_mindist() { return mindist; }
	public void set_synapse_mindist(IVP_Mindist_Base md) { mindist = md; }

	public void init_synapse_real(IVP_Mindist_Base min, IVP_Real_Object object_to_link)
	{
		set_synapse_mindist(min);
		l_obj = object_to_link;
	}
}

public enum IVP_MINIMAL_DIST_STATUS
{
	IVP_MD_UNINITIALIZED = 0,
	IVP_MD_INVALID = 2,
	IVP_MD_EXACT = 3,
	IVP_MD_HULL_RECURSIVE = 4,
	IVP_MD_HULL = 5,
}

public enum IVP_MINIMAL_DIST_RECALC_RESULT
{
	IVP_MDRR_OK = 0,
	IVP_MDRR_INTRUSION = 1,
}

public enum IVP_COLL_TYPE
{
	IVP_COLL_NONE = 0x00,
	IVP_COLL_PP_COLL = 0x10,
	IVP_COLL_PP_PK = 0x11,
	IVP_COLL_PF_COLL = 0x20,
	IVP_COLL_PF_NPF = 0x21,
	IVP_COLL_PK_COLL = 0x30,
	IVP_COLL_PK_PF = 0x31,
	IVP_COLL_PK_KK = 0x32,
	IVP_COLL_PK_NOT_MORE_PARALLEL = 0x33,
	IVP_COLL_KK_COLL = 0x40,
	IVP_COLL_KK_PARALLEL = 0x41,
	IVP_COLL_KK_PF = 0x42,
}

public enum IVP_MINDIST_FUNCTION
{
	IVP_MF_COLLISION = 0,
	IVP_MF_PHANTOM = 1,
}

public unsafe partial class IVP_Mindist_Base : IVP_Collision, IVP_Serial
{
	protected internal IVP_COLL_TYPE coll_type;
	private uint synapse_sort_flag_bits;
	protected internal uint synapse_sort_flag
	{
		get => synapse_sort_flag_bits;
		set => synapse_sort_flag_bits = value & 0x3;
	}

	public IVP_BOOL is_in_phantom_set;
	public IVP_MINDIST_FUNCTION mindist_function;
	public IVP_MINIMAL_DIST_RECALC_RESULT recalc_result;
	public IVP_BOOL disable_halfspace_optimization;
	public IVP_MINIMAL_DIST_STATUS mindist_status;
	private uint coll_dist_selector_bits;
	public uint coll_dist_selector
	{
		get => coll_dist_selector_bits;
		set => coll_dist_selector_bits = value & 0xff;
	}

	public int ivp_serial;
	int IVP_Serial.ivp_serial => ivp_serial;

	public readonly IVP_Synapse[] synapse = { new IVP_Synapse_Real(), new IVP_Synapse_Real() };
	public IVP_FLOAT sum_extra_radius;

	public IVP_FLOAT len_numerator;
	public IVP_FLOAT contact_dot_diff_center;
	public IVP_DOUBLE sum_angular_hull_time;

	public IVP_U_Float_Point contact_plane;

	public IVP_Synapse get_mindist_synapse(int i) { return synapse[i]; }

	public IVP_FLOAT get_length() { return len_numerator; }

}
