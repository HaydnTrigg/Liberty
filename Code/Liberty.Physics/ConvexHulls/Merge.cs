namespace Liberty.Physics.ConvexHulls;

internal sealed class Merge
{
	public double Angle;
	public readonly Facet FirstFacet;
	public readonly Facet SecondFacet;
	public readonly MergeType Type;

	public Merge(Facet firstFacet, Facet secondFacet, MergeType type)
	{
		FirstFacet = firstFacet;
		SecondFacet = secondFacet;
		Type = type;
	}
}
