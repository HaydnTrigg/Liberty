using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class CompactLedgeTreeNode
{
	private CompactLedgeTreeNode? _left;
	private CompactLedgeTreeNode? _right;

	public FloatTriple Center;

	public float Radius;

	public FixedArray3<byte> BoxSizes;

	internal void SetSons(CompactLedgeTreeNode leftSon, CompactLedgeTreeNode? rightSon)
	{
		_left = leftSon;
		_right = rightSon;
	}

	public CompactLedge? CompactHull { get; internal set; }
	public CompactLedge CompactLedge => CompactHull ?? throw new InvalidOperationException("The node has no ledge.");
	public CompactLedgeTreeNode LeftSon => _left ?? throw new InvalidOperationException("The node has no sons.");
	public CompactLedgeTreeNode RightSon => _right ?? throw new InvalidOperationException("The node has no sons.");

	public bool IsTerminal() => _right == null;
}
