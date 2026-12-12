namespace Liberty.Physics.ConvexHulls;

internal sealed class Vertex
{
	public Vertex? Next;
	public Vertex? Previous;
	public double[] Point;
	public QhullSet? Neighbors;
	public uint VisitId;
	private uint _idBits;

	public uint Id { get => _idBits; set => _idBits = value & 0xFFFFFF; }

	public bool Seen;
	public bool InDeletedRidge;
	public bool Deleted;
	public bool OnNewList;
}
