use std::cell::RefCell;
use std::rc::Rc;

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::{Transform, Vector};
use liberty_engine::meshes::SphereMeshData;
use liberty_engine::scene::{ComponentSlot, EngineInstance, EngineInstanceRef};
use liberty_files::utf::UtfEntry;
use liberty_graphics::RenderPipelineRef;

use crate::materials::shading::AtmosphereMaterial;
use crate::materials::{MaterialLibrary, MaterialRef};
use crate::meshes::{MeshPart, RenderOptions, SphereMeshInstance};

const ATMOSPHERE_SIDE: usize = 6;

static INSTANCES: ComponentSlot<Rc<SphereMeshInstance>> = ComponentSlot::new();

pub struct SphereMeshArchetype {
    data: SphereMeshData,
    library: Option<Rc<MaterialLibrary>>,
    materials: RefCell<Vec<Option<MaterialRef>>>,
}

impl SphereMeshArchetype {
    fn new(data: SphereMeshData, library: &Rc<MaterialLibrary>) -> SphereMeshArchetype {
        let count = data.side_material_ids().len();
        let mut archetype = SphereMeshArchetype {
            data,
            library: None,
            materials: RefCell::new(vec![None; count]),
        };
        if count == 0 {
            return archetype;
        }
        archetype.library = Some(library.clone());
        archetype.hook_up();
        let atmosphere = archetype
            .materials
            .borrow()
            .get(ATMOSPHERE_SIDE)
            .cloned()
            .flatten();
        if count > ATMOSPHERE_SIDE
            && let Some(atmosphere) = atmosphere
                .as_ref()
                .and_then(|material| material.downcast_ref::<AtmosphereMaterial>())
        {
            archetype.data.set_atmosphere_scale(atmosphere.scale());
        }
        archetype
    }

    pub(crate) fn load(
        directory: &UtfEntry,
        library: &Rc<MaterialLibrary>,
    ) -> Option<Rc<SphereMeshArchetype>> {
        let data = SphereMeshData::load(directory)?;
        Some(Rc::new(SphereMeshArchetype::new(data, library)))
    }

    pub fn instance(instance: Option<&EngineInstanceRef>) -> Option<Rc<SphereMeshInstance>> {
        EngineInstance::live(instance)?.try_get(&INSTANCES)
    }

    pub fn data(&self) -> &SphereMeshData {
        &self.data
    }

    pub(crate) fn materials(&self) -> Vec<Option<MaterialRef>> {
        self.materials.borrow().clone()
    }
}

impl MeshPart for SphereMeshArchetype {
    fn centroid(&self) -> Vector {
        Vector::default()
    }

    fn get_bounding_box(&self, r#box: &mut [f32]) {
        self.data.get_bounding_box(r#box);
    }

    fn hook_up(&self) {
        let Some(library) = &self.library else {
            return;
        };
        let ids = self.data.side_material_ids();
        let found: Vec<Option<MaterialRef>> =
            ids.iter().map(|&id| library.find_material(id)).collect();
        let mut materials = self.materials.borrow_mut();
        for (side, material) in found.into_iter().enumerate() {
            materials[side] = material;
        }
    }

    fn create_instance(self: Rc<Self>, instance: &EngineInstanceRef) {
        let created = Rc::new(SphereMeshInstance::new(self.clone(), instance));
        let (center, radius) = self.data.get_bounding_sphere();
        instance.set_bounding_sphere(radius, center, false);
        if instance.try_get(&INSTANCES).is_none() {
            instance.set(&INSTANCES, created);
        }
    }

    fn destroy_instance(&self, instance: &EngineInstanceRef) {
        instance.clear(&INSTANCES);
    }

    fn select(self: Rc<Self>, _instance: &EngineInstanceRef) -> bool {
        false
    }

    fn hook_up_instance(&self, instance: &EngineInstanceRef) {
        if let Some(sphere) = instance.try_get(&INSTANCES) {
            sphere.hook_up();
        }
    }

    fn render(
        &self,
        pipeline: &RenderPipelineRef,
        camera: &dyn IRenderCamera,
        instance: &EngineInstanceRef,
        _options: RenderOptions,
        _modifier: Option<Transform>,
        material: Option<&MaterialRef>,
    ) {
        if let Some(sphere) = instance.try_get(&INSTANCES) {
            sphere.render(pipeline, camera, material);
        }
    }
}
