#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord, Hash)]
pub enum AppearanceMaterial {
    #[default]
    Colorize,
    Wire,
    ThickWire,
    Cloak,
    EnvironmentMap,
    Backdrop,
    Starsphere,
    Shadow,
    VisibleCounter,
}
