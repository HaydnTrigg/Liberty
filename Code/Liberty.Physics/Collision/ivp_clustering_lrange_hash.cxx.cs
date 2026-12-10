
using System;
using System.Runtime.InteropServices;

namespace Liberty.Physics;

public partial class IVP_ov_tree_hash
{
	protected internal int node_to_index(IVP_OV_Node node)
	{
		return hash_index(MemoryMarshal.AsBytes(new ReadOnlySpan<IVP_OV_Node_Data>(in node.data)));
	}

	protected override IVP_BOOL compare(object elem0, object elem1)
	{
		IVP_OV_Node node0 = (IVP_OV_Node)elem0;
		IVP_OV_Node node1 = (IVP_OV_Node)elem1;

		if (node0.data.rasterlevel != node1.data.rasterlevel) return (IVP_FALSE);

		if (node0.data.x != node1.data.x) return (IVP_FALSE);
		if (node0.data.y != node1.data.y) return (IVP_FALSE);
		if (node0.data.z != node1.data.z) return (IVP_FALSE);

		return (IVP_TRUE);
	}
}
