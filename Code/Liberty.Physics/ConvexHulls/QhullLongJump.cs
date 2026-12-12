using System;

namespace Liberty.Physics.ConvexHulls;

internal sealed class QhullLongJump : Exception
{
	public readonly JumpBuffer Target;
	public readonly int Value;

	public QhullLongJump(JumpBuffer target, int value) : base("qhull longjmp")
	{
		this.Target = target;
		this.Value = value;
	}
}
