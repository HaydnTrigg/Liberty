
namespace Liberty.Physics;

public partial class IVP_ov_tree_hash
{
	protected internal int node_to_index(IVP_OV_Node node)
	{
		return hash_index([node.data.x, node.data.y, node.data.z, node.data.rasterlevel, node.data.sizelevel]);
	}

	protected override bool compare(object elem0, object elem1)
	{
		IVP_OV_Node node0 = (IVP_OV_Node)elem0;
		IVP_OV_Node node1 = (IVP_OV_Node)elem1;

		if (node0.data.rasterlevel != node1.data.rasterlevel) return (false);

		if (node0.data.x != node1.data.x) return (false);
		if (node0.data.y != node1.data.y) return (false);
		if (node0.data.z != node1.data.z) return (false);

		return (true);
	}
}
