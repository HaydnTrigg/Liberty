namespace Liberty.Physics.ConvexHulls;

internal sealed class QhullMemory
{
	public int BufferSize;
	public int InitialBufferSize;
	public int SizeCount;
	public int MaxSizeCount;
	public int LargestSize;
	public int AlignmentMask;
	public int[] SizeTable = [];
	public int[] IndexTable = [];
	public QhullSet? TemporaryStack;
}
