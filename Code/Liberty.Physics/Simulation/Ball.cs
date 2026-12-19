using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class Ball : RealObject
{
	internal static readonly BallSurfaceManager s_ballSurfaceManager = new BallSurfaceManager();

	internal Ball(Cluster parentCluster, float radius, RealObjectTemplate realObjectTemplate, in FloatQuaternion rotation, in FloatPoint position)
		: base(parentCluster, s_ballSurfaceManager, realObjectTemplate, in rotation, in position)
	{
		this.Type = ObjectType.Ball;
		this.ExtraRadius = radius + realObjectTemplate.ExtraRadius;
		this.InitializeObjectCore(parentCluster.Environment, realObjectTemplate);
	}
}
