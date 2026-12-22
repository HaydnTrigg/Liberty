use liberty_engine::scene::EngineInstance;
use liberty_platform::eq_ignore_case;
use std::rc::Rc;

pub struct CompoundInstances;

impl CompoundInstances {
    pub fn self_and_parts(instance: &Rc<EngineInstance>) -> Vec<Rc<EngineInstance>> {
        let mut parts = vec![instance.clone()];
        parts.extend(instance.descendants());
        parts
    }
    pub fn collect(
        instance: &Rc<EngineInstance>,
        count: &mut i32,
        list: &mut Vec<Rc<EngineInstance>>,
    ) {
        *list = Self::self_and_parts(instance);
        *count = list.len() as i32;
    }
    pub fn find_first_name(
        instance: &Rc<EngineInstance>,
        name: Option<&str>,
    ) -> Option<Rc<EngineInstance>> {
        Self::self_and_parts(instance).into_iter().find(|part| {
            name.is_some_and(|name| eq_ignore_case(part.part_name().safe_name(), name))
        })
    }
}
