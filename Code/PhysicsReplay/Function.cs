namespace Liberty.Physics.Replay;

internal enum Function : ushort
{
	SetCallbacks, GetRandomSeed, SetRandomSeed,
	WorldCreate, WorldDestroy, WorldSimulate, WorldTime, WorldRayHits, WorldBeamHit, WorldGetObjectsInSphere,
	SurfaceFromBytes, SurfaceFromConvexPoints, SurfaceAddReference, SurfaceRelease, ShapeCreate, ShapeDestroy,
	BodyCreatePolygon, BodyCreateBall, BodyDestroy, BodyGetTransform, BodyBeam, BodyGetMass, BodySetMass, BodyGetInertia,
	BodySetInertia, BodyGetDamping, BodySetDamping, BodyGetGroup, BodySetGroup, BodyGeometryRadius, BodyOwnRadius, BodyRayHits,
	BodyCenterOfMass, BodyGetVelocity, BodyGetRotationSpeedCoreSpace, BodyAddCoreVelocity, BodyAddVelocity, BodyAddRotationSpeedCoreSpace,
	BodyPushAtPoint, BodyCenterPush, BodyRotationPush, BodyEnsureInSimulation, BodyDisableSimulation, BodyAttach, BodyDetach,
	BodyRepositionAttached, BodyDebugState,
	CollisionStateCreate, CollisionStateDestroy, CollisionStateEnable, CollisionStateIsDesired, CollisionStateIsActual,
	CollisionStateUpdate, CollisionStateGetIntruderUsers,
	PhantomCreateBox, PhantomCreateBall, PhantomCreateShape, PhantomDestroy, PhantomAttach, PhantomDetach, PhantomGetPosition,
	PhantomSetPosition, PhantomGetCollision, PhantomSetCollision, PhantomGetIntruders,
	ControllerCreate, ControllerDestroy, ControllerRegister, ControllerUnregister, ControllerWakeup, ControllerPush,
	ControllerRotate,
	GolemCreate, GolemDestroy, GolemSetTarget, GolemWake,
	Count,
}
