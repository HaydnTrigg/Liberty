using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class OctreeNode
{
	public OctreeNodeData Data;

	public OctreeNode? Parent;

	public VectorList<OctreeNode> Children = new VectorList<OctreeNode>();

	public VectorList<OctreeElement> Elements = new VectorList<OctreeElement>();

	internal void Delete() => Destruct();

	public OctreeNode()
	{
		this.Parent = null;
		return;
	}

	protected virtual void Destruct()
	{
		if (Parent != null)
		{
			Parent.Children.Remove(this);
		}
		while (Children.Count() != 0)
		{
			Children.ElementAt(0).Delete();
		}
		return;
	}
}
