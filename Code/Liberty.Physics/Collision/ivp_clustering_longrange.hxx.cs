global using IVP_OV_TIME_STAMP = int;

namespace Liberty.Physics;

public partial class IVP_OV_Element : IVP_Listener_Hull
{

	public IVP_OV_Node node;
	public IVP_Hull_Manager hull_manager;
	public IVP_U_Float_Point center;
	public IVP_FLOAT radius;
	public IVP_Real_Object real_object;
	public IVP_U_FVector<IVP_Collision> collision_fvector;

	public void Delete() => Destruct();

}

public struct IVP_OV_Node_Data
{
	public int x;
	public int y;
	public int z;
	public int rasterlevel;
	public int sizelevel;
}

public partial class IVP_OV_Node
{
	public IVP_OV_Node_Data data;
	public IVP_OV_Node parent;
	public IVP_U_Vector<IVP_OV_Node> children = new IVP_U_Vector<IVP_OV_Node>();
	public IVP_U_Vector<IVP_OV_Element> elements = new IVP_U_Vector<IVP_OV_Element>();

	internal void Delete() => Destruct();

}

public partial class IVP_OV_Tree_Manager
{
	internal IVP_DOUBLE[] powerlist = new IVP_DOUBLE[81];
	internal IVP_OV_Node search_node = new IVP_OV_Node();
	internal IVP_U_Vector<IVP_OV_Element> collision_partners;
	internal IVP_ov_tree_hash hash_table;
	internal IVP_Environment environment;
	internal IVP_OV_Node root;

	internal IVP_DOUBLE power2(int x)
	{
		return this.powerlist[x + 40];
	}

}
