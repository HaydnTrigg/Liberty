use liberty_files::utf::UtfEntry;

use super::{EngineArchetypeRef, EngineInstanceRef};

pub trait IEngineComponent {
    fn create_archetype(&self, _archetype: &EngineArchetypeRef, _root: &UtfEntry) {}

    fn destroy_archetype(&self, _archetype: &EngineArchetypeRef) {}

    fn create_instance(&self, _instance: &EngineInstanceRef) {}

    fn destroy_instance(&self, _instance: &EngineInstanceRef) {}

    fn update_instance(&self, _instance: &EngineInstanceRef, _seconds: f32) {}
}
