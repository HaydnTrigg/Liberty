use std::rc::Rc;

use super::{EngineArchetypeRef, SceneEngine};

pub struct ArchetypeLease {
    engine: Option<Rc<SceneEngine>>,
    archetype: EngineArchetypeRef,
}

impl ArchetypeLease {
    pub(crate) fn new(engine: Rc<SceneEngine>, archetype: EngineArchetypeRef) -> ArchetypeLease {
        ArchetypeLease {
            engine: Some(engine),
            archetype,
        }
    }

    pub fn archetype(&self) -> &EngineArchetypeRef {
        &self.archetype
    }

    pub fn dispose(&mut self) {
        if let Some(engine) = &self.engine {
            engine.release_archetype(&self.archetype);
        }
        self.engine = None;
    }
}
