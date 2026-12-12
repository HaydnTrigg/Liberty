namespace Liberty.Physics.ConvexHulls;

internal sealed class Facet
{
	public double FurthestDistance;
	public double MaxOutside;
	public double Offset;
	public double[] Normal;
	public FacetLink Link;
	public double[] Center;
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
}
