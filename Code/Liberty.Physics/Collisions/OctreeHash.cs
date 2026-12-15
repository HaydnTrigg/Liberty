using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class OctreeHash : ValueHash
{
	public void AddNode(OctreeNode node)
	{
		AddWithHashIndex(node, NodeToIndex(node));
	}

	public OctreeNode RemoveNode(OctreeNode node)
	{
		return (OctreeNode)RemoveWithHashIndex(node, (uint)NodeToIndex(node));
	}

	public OctreeNode? FindNode(OctreeNode node)
	{
		return (OctreeNode?)FindElement(node, (uint)NodeToIndex(node));
	}

	public OctreeHash(int createSize) : base(createSize) {; }

	protected internal int NodeToIndex(OctreeNode node)
	{
		return HashIndex([node.Data.X, node.Data.Y, node.Data.Z, node.Data.RasterLevel, node.Data.SizeLevel]);
	}

	protected override bool AreEqual(object firstElement, object secondElement)
	{
		OctreeNode firstNode = (OctreeNode)firstElement;
		OctreeNode secondNode = (OctreeNode)secondElement;

		if (firstNode.Data.RasterLevel != secondNode.Data.RasterLevel) return (false);

		if (firstNode.Data.X != secondNode.Data.X) return (false);
		if (firstNode.Data.Y != secondNode.Data.Y) return (false);
		if (firstNode.Data.Z != secondNode.Data.Z) return (false);

		return (true);
	}
}
