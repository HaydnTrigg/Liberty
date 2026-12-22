use liberty_engine::scene::EngineInstanceRef;

#[derive(Clone, Default)]
pub struct AppearanceInstance {
    pub instance: Option<EngineInstanceRef>,
    pub floor_height: f32,
}

impl AppearanceInstance {
    pub fn new(instance: Option<EngineInstanceRef>, floor_height: f32) -> AppearanceInstance {
        AppearanceInstance {
            instance,
            floor_height,
        }
    }
}
