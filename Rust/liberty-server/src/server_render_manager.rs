use liberty_engine::meshes::MeshBoundsComponent;
use liberty_engine::scene::{EngineArchetypeRef, EngineInstanceRef, IEngineComponent};
use liberty_files::utf::UtfEntry;

#[derive(Default)]
pub struct ServerRenderManager {
    bounds: MeshBoundsComponent,
}

impl ServerRenderManager {
    pub fn new() -> ServerRenderManager {
        ServerRenderManager {
            bounds: MeshBoundsComponent::new(),
        }
    }
}

impl IEngineComponent for ServerRenderManager {
    fn create_archetype(&self, archetype: &EngineArchetypeRef, root: &UtfEntry) {
        self.bounds.create_archetype(archetype, root);
    }

    fn destroy_archetype(&self, archetype: &EngineArchetypeRef) {
        self.bounds.destroy_archetype(archetype);
    }

    fn create_instance(&self, instance: &EngineInstanceRef) {
        self.bounds.create_instance(instance);
    }
}
