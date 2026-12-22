macro_rules! functions {
    ($($name:ident),* $(,)?) => {
        #[repr(u16)]
        #[derive(Clone, Copy, Debug, PartialEq, Eq)]
        pub enum Function {
            $($name,)*
            Count,
        }

        impl Function {
            pub const ALL: &'static [Function] = &[$(Function::$name,)*];

            pub const NAMES: &'static [&'static str] = &[$(stringify!($name),)*];
        }
    };
}

functions! {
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
}

impl Function {
    pub const COUNT: u16 = Function::Count as u16;

    pub fn name(self) -> &'static str {
        Function::NAMES[self as usize]
    }
}
