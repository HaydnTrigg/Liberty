namespace Liberty.Physics;

public partial class IVP_ov_tree_hash : IVP_VHash
{

	public void add_node(IVP_OV_Node node)
	{
		add_elem(node, node_to_index(node));
	}

	public IVP_OV_Node remove_node(IVP_OV_Node node)
	{
		return (IVP_OV_Node)remove_elem(node, (uint)node_to_index(node));
	}

	public IVP_OV_Node find_node(IVP_OV_Node node)
	{
		return (IVP_OV_Node)find_elem(node, (uint)node_to_index(node));
	}

	public IVP_ov_tree_hash(int create_size) : base(create_size) {; }
}
