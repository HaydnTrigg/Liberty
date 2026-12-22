use liberty_engine::scene::EngineInstance;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::meshes::RenderManager;
use std::rc::Rc;

pub struct InstanceLods;

impl InstanceLods {
    pub fn force(
        instance: Option<&Rc<EngineInstance>>,
        lod: i32,
        mut saved: Option<&mut Vec<(Rc<EngineInstance>, i32)>>,
    ) {
        let Some(instance) = instance else {
            return;
        };
        Self::force_one(instance, lod, 0, saved.as_deref_mut());
        for child in instance.descendants() {
            Self::force_one(&child, lod, 1, saved.as_deref_mut());
        }
    }
    pub fn restore(saved: &[(Rc<EngineInstance>, i32)]) {
        for (part, level) in saved {
            let last = Self::last_lod(part);
            RenderHost::renderer()
                .set_instance_lod(Some(part), if *level > last { last } else { *level });
        }
    }
    fn force_one(
        instance: &Rc<EngineInstance>,
        lod: i32,
        extra_levels: i32,
        saved: Option<&mut Vec<(Rc<EngineInstance>, i32)>>,
    ) {
        if let Some(saved) = saved {
            let current = RenderHost::renderer().instance_lod(Some(instance));
            if current != RenderManager::NO_LEVEL {
                saved.push((instance.clone(), current));
            }
        }
        let last = Self::last_lod(instance);
        RenderHost::renderer().set_instance_lod(
            Some(instance),
            if lod > last + extra_levels {
                last + extra_levels
            } else {
                lod
            },
        );
    }
    fn last_lod(instance: &Rc<EngineInstance>) -> i32 {
        (RenderHost::renderer().lod_count_instance(Some(instance)) - 1).max(0)
    }
}
