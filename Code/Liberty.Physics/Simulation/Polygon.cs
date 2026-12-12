using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class Polygon : RealObject
{
	internal Polygon(Cluster cluster, SurfaceManager surfaceManager, RealObjectTemplate realObjectTemplate, in FloatQuaternion worldFromObjectRotation, in FloatPoint position)
		: base(cluster, surfaceManager, realObjectTemplate, in worldFromObjectRotation, in position)
	{
		this.SetType(ObjectType.Polygon);
		this.ExtraRadius = realObjectTemplate.ExtraRadius;
		this.InitializeObjectCore(cluster.GetEnvironment(), realObjectTemplate);
	}
}
