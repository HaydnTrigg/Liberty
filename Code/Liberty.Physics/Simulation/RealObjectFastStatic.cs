using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class RealObjectFastStatic : PhysicsObject
{
	public PhantomController? ControllerPhantom;
	public RealSynapse? ExactSynapses;
	public RealSynapse? InvalidSynapses;
	public FrictionSynapse? FrictionSynapses;
	internal FloatQuaternion? _rotationCoreFromObject;
	public FloatPoint ShiftCoreFromObject;

	protected RealObjectFastStatic(Cluster parentCluster) : base(parentCluster) { }
}
