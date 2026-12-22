#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord, Hash)]
pub enum ControllerPriority {
    #[default]
    StaticFriction = 0,
    Motion = 1,
    DynamicFriction = 2,
    Gravity = 3,
    Actuator = 4,
    EnergyFriction = 5,
}
