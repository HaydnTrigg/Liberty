use std::rc::Rc;

use liberty_engine::meshes::VWireData;
use liberty_engine::scene::{
    ComponentSlot, EngineArchetypeRef, EngineInstance, EngineInstanceRef, IEngineComponent,
};
use liberty_files::utf::UtfEntry;
use liberty_graphics::RenderPipelineRef;
use liberty_platform::Log;

use crate::meshes::{VMeshLibrary, VMeshWireframe};

const DIRECTORY_NAME: &str = "VMeshWire";

static WIREFRAMES: ComponentSlot<Rc<VMeshWireframe>> = ComponentSlot::new();

pub struct VMeshWire {
    pipeline: RenderPipelineRef,
    library: Rc<VMeshLibrary>,
}

impl VMeshWire {
    pub fn new(pipeline: &RenderPipelineRef, library: &Rc<VMeshLibrary>) -> Rc<VMeshWire> {
        Rc::new(VMeshWire {
            pipeline: pipeline.clone(),
            library: library.clone(),
        })
    }

    pub fn query_instance(
        &self,
        instance: Option<&EngineInstanceRef>,
    ) -> Option<Rc<VMeshWireframe>> {
        EngineInstance::live(instance)?
            .archetype()
            .try_get(&WIREFRAMES)
    }
}

impl IEngineComponent for VMeshWire {
    fn create_archetype(&self, archetype: &EngineArchetypeRef, directory: &UtfEntry) {
        let Some(wire_directory) = directory.directory(DIRECTORY_NAME) else {
            return;
        };
        let Some(data) = VWireData::read(&wire_directory) else {
            Log::error("VMeshWire.CreateArchetype: could not load the wire data; bad version?");
            return;
        };
        archetype.set(
            &WIREFRAMES,
            Rc::new(VMeshWireframe::new(&self.pipeline, &self.library, data)),
        );
    }

    fn destroy_archetype(&self, archetype: &EngineArchetypeRef) {
        archetype.clear(&WIREFRAMES);
    }
}
