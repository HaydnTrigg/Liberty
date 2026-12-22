use crate::ModalFuture;
use liberty_video::MoviePlayer;

#[derive(Clone, Copy)]
pub struct TestRoute {
    pub name: &'static str,
    pub run: fn() -> ModalFuture<()>,
    pub skips_menu: bool,
    pub prepare: Option<fn()>,
    pub movie: Option<fn(&MoviePlayer)>,
}

impl TestRoute {
    pub const fn new(name: &'static str, run: fn() -> ModalFuture<()>) -> Self {
        Self {
            name,
            run,
            skips_menu: false,
            prepare: None,
            movie: None,
        }
    }
}
