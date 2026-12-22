use liberty_engine::scene::EngineArchetype;
use liberty_engine::scene::EngineInstance;
use liberty_rendering::interop::RenderHost;
use std::rc::Rc;

pub struct MaterialHookups;

impl MaterialHookups {
    pub fn hook_up_archetype(archetype: Option<&Rc<EngineArchetype>>) {
        match archetype {
            Some(archetype) if archetype.is_compound() => {
                let parts = archetype.parts().clone();
                for part in &parts {
                    Self::hook_up_archetype_lods(Some(part.archetype()));
                }
            }
            _ => Self::hook_up_archetype_lods(archetype),
        }
    }
    pub fn hook_up_instance(instance: Option<&Rc<EngineInstance>>) {
        Self::hook_up_instance_lods(instance);
        let Some(instance) = instance else {
            return;
        };
        for child in instance.children() {
            Self::hook_up_instance_lods(Some(&child));
        }
    }
    pub fn hook_up_archetype_lods(archetype: Option<&Rc<EngineArchetype>>) {
        let renderer = RenderHost::renderer();
        let count = renderer.lod_count(archetype);
        for level in 0..count {
            renderer.set_archetype_lod(archetype, count - level - 1);
            if let Some(part) = renderer.part(archetype) {
                part.hook_up();
            }
        }
    }
    pub fn hook_up_instance_lods(instance: Option<&Rc<EngineInstance>>) {
        let renderer = RenderHost::renderer();
        let count = renderer.lod_count_instance(instance);
        for level in 0..count {
            renderer.set_instance_lod(instance, count - level - 1);
            renderer.hook_up(instance);
        }
    }
}
