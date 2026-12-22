use liberty_engine::scene::EngineInstance;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialBase;
use liberty_rendering::materials::appearance::AppearanceMaterial;
use liberty_rendering::materials::appearance::AppearanceValue;
use std::rc::Rc;

pub struct EngineAppearance;

impl EngineAppearance {
    pub fn set_value(instance: Option<&Rc<EngineInstance>>, value: &AppearanceValue) {
        if RenderHost::started() {
            RenderHost::appearance().set_value(instance, value.clone());
        }
    }
    pub fn get_material(
        r#type: AppearanceMaterial,
        material: &mut Option<Rc<dyn MaterialBase>>,
    ) -> bool {
        if RenderHost::started() {
            *material = RenderHost::appearance().get_material(r#type);
            return material.is_some();
        }
        false
    }
}
