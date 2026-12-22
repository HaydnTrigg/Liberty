use std::cell::RefCell;
use std::rc::{Rc, Weak};

use indexmap::IndexMap;
use liberty_engine::scene::{EngineInstanceRef, IEngineComponent, PartName, SceneEngine};
use liberty_files::profile::ProfileSection;
use liberty_files::utf::UtfEntry;
use liberty_graphics::RenderPipelineRef;
use liberty_platform::Log;

use super::{
    DeformPartDescription, DeformableMeshRef, DeformableObject, DeformablePartArchetype, RigidMesh,
    SkeletonInstance,
};
use crate::materials::MaterialLibrary;
use crate::meshes::{RenderManager, VMeshPart};

pub type CreateInstanceCallback = Rc<dyn Fn(&EngineInstanceRef) -> bool>;

pub struct DeformableComponent {
    meshes: RefCell<IndexMap<u32, DeformableMeshRef>>,
    deform_period: f32,
    engine: Weak<SceneEngine>,
    renderer: Rc<RenderManager>,
    pipeline: RenderPipelineRef,
    materials: Rc<MaterialLibrary>,
    create_instance_callback: RefCell<Option<CreateInstanceCallback>>,
}

impl DeformableComponent {
    pub fn new(
        section: &ProfileSection,
        engine: &Rc<SceneEngine>,
        renderer: &Rc<RenderManager>,
        pipeline: &RenderPipelineRef,
        materials: &Rc<MaterialLibrary>,
    ) -> Rc<DeformableComponent> {
        let rate = section.get_unsigned("DeformRate", 0);
        Rc::new(DeformableComponent {
            meshes: RefCell::new(IndexMap::new()),
            deform_period: if rate != 0 { 1.0 / rate as f32 } else { 0.0 },
            engine: Rc::downgrade(engine),
            renderer: renderer.clone(),
            pipeline: pipeline.clone(),
            materials: materials.clone(),
            create_instance_callback: RefCell::new(None),
        })
    }

    pub fn deform_period(&self) -> f32 {
        self.deform_period
    }

    pub(crate) fn engine(&self) -> Rc<SceneEngine> {
        self.engine
            .upgrade()
            .unwrap_or_else(|| panic!("The engine has been released."))
    }

    pub(crate) fn renderer(&self) -> &Rc<RenderManager> {
        &self.renderer
    }

    pub(crate) fn pipeline(&self) -> &RenderPipelineRef {
        &self.pipeline
    }

    pub(crate) fn materials(&self) -> &Rc<MaterialLibrary> {
        &self.materials
    }

    pub(crate) fn set_create_instance_callback(&self, value: Option<CreateInstanceCallback>) {
        *self.create_instance_callback.borrow_mut() = value;
    }

    pub fn create(
        self: &Rc<Self>,
        parts: &mut [DeformPartDescription],
    ) -> Option<Rc<DeformableObject>> {
        if parts.is_empty() {
            return None;
        }

        let engine = self.engine();
        let deformable = DeformableObject::new(self, &engine, engine.animation());
        if deformable.create(parts) {
            return Some(deformable);
        }

        deformable.destroy();
        None
    }

    pub fn destroy(&self, deformable: Option<&Rc<DeformableObject>>) {
        if let Some(deformable) = deformable {
            deformable.destroy();
        }
    }

    pub(crate) fn create_mesh(
        self: &Rc<Self>,
        skeleton: &SkeletonInstance,
        mesh: &UtfEntry,
        name: &str,
        dynamic: bool,
    ) -> Option<DeformableMeshRef> {
        let id = PartName::from_name(name).crc;
        let cached = self.meshes.borrow().get(&id).cloned();
        if let Some(cached) = cached {
            cached.add_reference();
            return Some(cached);
        }

        let mut result: Option<DeformableMeshRef> = None;

        let mut archetype = DeformablePartArchetype::new(self, name);
        if archetype.load(skeleton, mesh) {
            archetype.set_dynamic(dynamic);
            result = Some(Rc::new(archetype));
        } else {
            let loaded = self
                .engine()
                .create_archetype(&PartName::from_name(name), Some(mesh));
            if let Some(mut loaded) = loaded {
                if self
                    .renderer
                    .part(Some(loaded.archetype()))
                    .is_some_and(|part| part.is::<VMeshPart>())
                {
                    result = Some(Rc::new(RigidMesh::new(self, name, loaded)));
                } else {
                    loaded.dispose();
                }
            }
        }

        let Some(result) = result else {
            Log::warning(&format!("Deformable: Could not load mesh {}", name));
            return None;
        };

        self.meshes.borrow_mut().insert(id, result.clone());
        Some(result)
    }

    pub(crate) fn remove_mesh(&self, id: u32) {
        self.meshes.borrow_mut().shift_remove(&id);
    }
}

impl IEngineComponent for DeformableComponent {
    fn create_instance(&self, instance: &EngineInstanceRef) {
        let callback = self.create_instance_callback.borrow().clone();
        if let Some(callback) = callback {
            callback(instance);
        }
    }
}
