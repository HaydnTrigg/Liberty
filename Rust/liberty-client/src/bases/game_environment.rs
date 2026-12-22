use crate::GameState;
use crate::ModalFuture;
use crate::bases::GameEnvironmentKind;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct GameEnvironmentBase;

impl GameEnvironmentBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait GameEnvironment: Any {
    fn game_environment_base(&self) -> &GameEnvironmentBase;
    fn game_environment_rc(&self) -> Rc<dyn GameEnvironment>;
    fn get_kind(&self) -> GameEnvironmentKind;
    fn init(&self);
    fn shutdown(&self);
    fn refresh_view(&self);
    fn enter(&self, skip_arrival: bool) -> ModalFuture<bool>;
    fn leave(&self);
    fn update(&self, delta_time: f32) -> ModalFuture<GameState>;
}
