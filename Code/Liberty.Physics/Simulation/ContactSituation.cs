using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class ContactSituation
{
	public FloatPoint SurfaceNormal;
	public FloatPoint Speed;
	public FloatPoint ContactPointWorldSpace;
	public FixedArray2<RealObject> Objects;
	public CompactEdge[] CompactEdges = new CompactEdge[2];
	public FixedArray2<Material> Materials;

	public ContactSituation() { }
}
