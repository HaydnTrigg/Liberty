using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class CompactLedgeTreeNode
{
	private CompactLedgeTreeNode? _left;
	private CompactLedgeTreeNode? _right;
	private CompactLedge? _compactLedge;

	public FloatTriple Center;

	public float Radius;

	public FixedArray3<byte> BoxSizes;

	internal void SetSons(CompactLedgeTreeNode leftSon, CompactLedgeTreeNode? rightSon)
	{
		_left = leftSon;
		_right = rightSon;
	}

	internal void SetCompactLedge(CompactLedge ledge) { _compactLedge = ledge; }

	public CompactLedge GetCompactLedge()
	{
		return _compactLedge ?? throw new InvalidOperationException("The node has no ledge.");
	}

	public CompactLedgeTreeNode LeftSon()
	{
		return _left ?? throw new InvalidOperationException("The node has no sons.");
	}

	public CompactLedgeTreeNode RightSon()
	{
		return _right ?? throw new InvalidOperationException("The node has no sons.");
	}

	public bool IsTerminal()
	{
		if (_right == null) return true;
		else return false;
	}

	public CompactLedge? GetCompactHull()
	{
		return _compactLedge;
	}
}
