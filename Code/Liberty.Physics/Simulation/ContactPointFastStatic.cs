using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class ContactPointFastStatic
{
	internal ContactPoint? _nextInFrictionSystem;
	internal ContactPoint? _previousInFrictionSystem;

	internal FixedArray2<FrictionSynapse> _synapses;

	internal float _inverseWorstCaseVirtualMass;
}
