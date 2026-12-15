using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class RealObjectFastStatic : PhysicsObject
{
	internal PhantomController? _controllerPhantom;
	internal RealSynapse? _exactSynapses;
	internal RealSynapse? _invalidSynapses;
	internal FrictionSynapse? _frictionSynapses;
	internal FloatQuaternion? _rotationCoreFromObject;
	internal FloatPoint _shiftCoreFromObject;

	protected RealObjectFastStatic(Cluster parentCluster) : base(parentCluster) { }

	public ref readonly FloatPoint GetShiftCoreFromObject() { return ref _shiftCoreFromObject; }
}
