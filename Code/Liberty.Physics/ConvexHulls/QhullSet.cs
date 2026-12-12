namespace Liberty.Physics.ConvexHulls;

internal sealed class QhullSet
{
	public int MaxSize;
	public SetElement[] Elements;

	public QhullSet(int maxSize)
	{
		this.MaxSize = maxSize;
		Elements = new SetElement[maxSize + 1];
	}
}
