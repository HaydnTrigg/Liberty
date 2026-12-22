#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum AttackSubtarget {
    #[default]
    Guns = 0,
    Turrets = 1,
    Launchers = 2,
    Towers = 3,
    Engines = 4,
    Hull = 5,
    Anything = 6,
    End = 7,
}
