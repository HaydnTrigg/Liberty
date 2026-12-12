namespace Liberty.Physics.ConvexHulls;

internal struct FacetLink
{
	private Facet? _facet;

	public Facet? Replacement { readonly get => _facet; set => _facet = value; }

	public Facet? SameCycle { readonly get => _facet; set => _facet = value; }

	public Facet? NewCycle { readonly get => _facet; set => _facet = value; }
}
