using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class Ball : RealObject
{
	public float GetRadius()
	{
		return GetExtraRadius();
	}

	internal static readonly BallSurfaceManager s_ballSurfaceManager = new BallSurfaceManager();

	internal Ball(Cluster parentCluster, BallTemplate ballTemplate, RealObjectTemplate realObjectTemplate, in FloatQuaternion rotation, in FloatPoint position)
		: base(parentCluster, null, realObjectTemplate, in rotation, in position)
	{
		this.SetType(ObjectType.Ball);
		this.ExtraRadius = (float)ballTemplate.Radius + realObjectTemplate.ExtraRadius;
		_surfaceManager = s_ballSurfaceManager;
		this.InitializeObjectCore(parentCluster.GetEnvironment(), realObjectTemplate);
	}
}
