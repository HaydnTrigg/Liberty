namespace Liberty.Physics;

public struct IVP_Sphere_Solver_Template
{
	public IVP_U_Point center;
	public IVP_DOUBLE radius;
	public int max_traversal_depth;
}

public partial class IVP_Vector_of_Objects_128 : IVP_U_Vector<IVP_Real_Object>
{
	private readonly IVP_Real_Object[] elem_buffer;

	public IVP_Vector_of_Objects_128() : base(128, true) { elem_buffer = elems; }

	public void reset()
	{
		elems = elem_buffer;
		memsize = 128;
		elems_preallocated = true;
	}
}

public partial class IVP_Sphere_Solver
{
	public IVP_Sphere_Solver() {; }

	public IVP_Vector_of_Objects_128 m_intruding_objects = new IVP_Vector_of_Objects_128();
	public IVP_U_Point m_center;
	public IVP_DOUBLE m_radius;
	public int m_max_traversal_depth;

	private IVP_OV_Tree_Manager m_tree_manager;
}
