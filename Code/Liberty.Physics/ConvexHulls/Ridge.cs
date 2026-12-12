namespace Liberty.Physics.ConvexHulls;

internal sealed class Ridge
{
	public QhullSet? Vertices;
	public Facet? Top;
	public Facet? Bottom;
	private uint _idBits;

	public uint Id { get => _idBits; set => _idBits = value & 0xFFFFFF; }

	public bool Seen;
	public bool Tested;
	public bool NonConvex;
}
