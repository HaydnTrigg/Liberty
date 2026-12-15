using System;

namespace Liberty.Physics.ConvexHulls;

internal sealed class Facet
{
	public double FurthestDistance;
	public double MaxOutside;
	public double Offset;
	public double[] Normal
	{
		get => _normal ?? throw new InvalidOperationException("The facet has no hyperplane yet.");
		set => _normal = value;
	}
	public bool HasNormal => _normal != null;
	private double[]? _normal;
	public FacetLink Link;
	public double[] Center
	{
		get => _center ?? throw new InvalidOperationException("The facet has no centrum.");
		set => _center = value;
	}
	public bool HasCenter => _center != null;
	public void ClearCenter() => _center = null;
	private double[]? _center;
	public Facet? Previous;
	public Facet? Next;
	public QhullSet? Vertices;
	public QhullSet? Ridges;
	public QhullSet? Neighbors;
	public QhullSet? OutsideSet;
	public QhullSet? CoplanarSet;
	public uint VisitId;
	public uint Id;
	public uint MergeCount;
	public bool NewFacet;
	public bool Visible;
	public bool TopOrient;
	public bool Simplicial;
	public bool Seen;
	public bool Flipped;
	public bool UpperDelaunay;
	public bool NotFurthest;
	public bool DuplicateRidge;
	public bool MergeRidge;
	public bool NeighborMergeRidge;
	public bool Coplanar;
	public bool MergeHorizon;
	public bool CycleDone;
	public bool Tested;
	public bool KeepCentrum;
	public bool NewMerge;
	public bool Degenerate;
	public bool Redundant;

	public QhullSet RequiredNeighbors => Neighbors ?? throw new InvalidOperationException("The hull has no neighbors here.");
	public QhullSet RequiredVertices => Vertices ?? throw new InvalidOperationException("The hull has no vertices here.");
	public QhullSet RequiredRidges => Ridges ?? throw new InvalidOperationException("The hull has no ridges here.");


}
