using System;

namespace Liberty.Physics.ConvexHulls;

internal sealed class Vertex
{
	public Vertex? Next;
	public Vertex? Previous;
	public double[] Point
	{
		get => _point ?? throw new InvalidOperationException("The vertex has no point.");
		set => _point = value;
	}
	public bool HasPoint => _point != null;
	private double[]? _point;
	public QhullSet? Neighbors;
	public uint VisitId;
	private uint _idBits;

	public uint Id { get => _idBits; set => _idBits = value & Qhull.MaxId; }

	public bool Seen;
	public bool InDeletedRidge;
	public bool Deleted;
	public bool OnNewList;

	public QhullSet RequiredNeighbors => Neighbors ?? throw new InvalidOperationException("The hull has no neighbors here.");


}
