use liberty_engine::scene::EngineInstance;
use liberty_rendering::interop::RenderHost;
use std::rc::Rc;

pub struct InstanceAppearance;

impl InstanceAppearance {
    pub fn restore(instance: Option<&Rc<EngineInstance>>) {
        if RenderHost::started() {
            RenderHost::appearance().restore(instance);
        }
    }
}
