using System;

namespace Liberty.Physics.ConvexHulls;

internal sealed class Ridge
{
	public QhullSet? Vertices;
	public Facet Top;
	public Facet Bottom;
	private uint _idBits;

	public uint Id { get => _idBits; set => _idBits = value & Qhull.MaxId; }

	public bool Seen;
	public bool Tested;
	public bool NonConvex;

	public Ridge(uint id, Facet top, Facet bottom)
	{
		Id = id;
		Top = top;
		Bottom = bottom;
	}

	public QhullSet RequiredVertices => Vertices ?? throw new InvalidOperationException("The hull has no vertices here.");
}
