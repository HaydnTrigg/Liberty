using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Collisions;

internal class OctreeNode
{
	public OctreeNodeData Data;

	public OctreeNode? Parent;

	public List<OctreeNode> Children = new List<OctreeNode>();

	public List<OctreeElement> Elements = new List<OctreeElement>();

	public OctreeNode()
	{
		this.Parent = null;
		return;
	}

	internal void Delete()
	{
		if (Parent != null)
		{
			Parent.Children.RemoveLast(this);
		}
		while (Children.Count != 0)
		{
			Children[0].Delete();
		}
		return;
	}
}
