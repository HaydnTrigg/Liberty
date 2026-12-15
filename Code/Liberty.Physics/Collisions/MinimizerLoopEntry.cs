namespace Liberty.Physics.Collisions;

internal struct MinimizerLoopEntry
{
	public CompactEdge? FirstEdge;
	public SynapsePolygonStatus FirstStatus;
	public CompactEdge? SecondEdge;
	public SynapsePolygonStatus SecondStatus;
}
