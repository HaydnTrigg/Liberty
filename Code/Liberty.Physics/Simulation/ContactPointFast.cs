using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class ContactPointFast : ContactPointFastStatic
{
	internal FixedArray2<float> _frictionSpanCoordinates;

	internal LongTermImpactSolver? _contactInfo;

	internal float _realFrictionFactor;

	internal float _inverseTriangleDeterminant;
	internal float _oldDynamicFrictionEnergy;
	internal float _nowFrictionPressure;
	internal float _lastGapLength;

	internal float GetGapLength() { return _lastGapLength; }

	internal ContactPointBreakStatus _breakStatus;
	internal int _hasNegativePullSince;
	internal PhysicsTime _lastFrictionValuesRecalculationTime;
}
