use std::cell::RefCell;
use std::rc::Rc;

use liberty_engine::scene::SceneEngine;
use liberty_files::profile::ProfileFile;
use liberty_graphics::RenderPipelineRef;
use liberty_graphics::textures::TextureLibraryRef;

use crate::alchemy::{AlchemyOptions, AlchemyRenderer};
use crate::characters::DeformableComponent;
use crate::materials::appearance::AppearanceRenderer;
use crate::materials::{MaterialAnimation, MaterialBatcher, MaterialLibrary};
use crate::meshes::{
    MeshLoader, MeshPartRef, RenderManager, SphereMeshArchetype, TriangleMeshArchetype,
    VMeshLibrary, VMeshPart, VMeshWire,
};

#[derive(Clone)]
struct Services {
    pipeline: RenderPipelineRef,
    textures: TextureLibraryRef,
    meshes: Rc<VMeshLibrary>,
    animations: Rc<MaterialAnimation>,
    materials: Rc<MaterialLibrary>,
    renderer: Rc<RenderManager>,
    wires: Rc<VMeshWire>,
    appearance: Rc<AppearanceRenderer>,
    alchemy: Rc<AlchemyRenderer>,
}

thread_local! {
    static SERVICES: RefCell<Option<Services>> = const { RefCell::new(None) };
    static DEFORMABLES: RefCell<Option<Rc<DeformableComponent>>> = const { RefCell::new(None) };
}

pub struct RenderHost;

impl RenderHost {
    pub fn start(pipeline: &RenderPipelineRef, textures: &TextureLibraryRef) {
        let meshes = VMeshLibrary::new(pipeline);
        let animations = MaterialAnimation::new();
        let materials = MaterialLibrary::new(pipeline, textures);
        materials.initialize();
        materials
            .services()
            .set_animations(Some(animations.clone()));
        let vmesh_meshes = meshes.clone();
        let vmesh_materials = materials.clone();
        let triangle_materials = materials.clone();
        let sphere_materials = materials.clone();
        let loaders: Vec<MeshLoader> = vec![
            Box::new(move |directory| {
                VMeshPart::load(directory, &vmesh_meshes, Some(&vmesh_materials))
                    .map(|part| part as MeshPartRef)
            }),
            Box::new(move |directory| {
                TriangleMeshArchetype::load(directory, &triangle_materials)
                    .map(|part| part as MeshPartRef)
            }),
            Box::new(move |directory| {
                SphereMeshArchetype::load(directory, &sphere_materials)
                    .map(|part| part as MeshPartRef)
            }),
        ];
        let renderer = RenderManager::new(pipeline, loaders);
        let wires = VMeshWire::new(pipeline, &meshes);
        let appearance = AppearanceRenderer::new(materials.services(), &renderer, Some(&wires));
        appearance.initialize();
        let alchemy = AlchemyRenderer::new(
            &AlchemyOptions::read(ProfileFile::dacom().section("Alchemy")),
            pipeline,
            textures,
        );
        let services = Services {
            pipeline: pipeline.clone(),
            textures: textures.clone(),
            meshes,
            animations,
            materials,
            renderer,
            wires,
            appearance,
            alchemy,
        };
        SERVICES.with(|slot| *slot.borrow_mut() = Some(services));
    }

    pub fn stop() {
        let services = SERVICES.with(|slot| slot.borrow_mut().take());
        let deformables = DEFORMABLES.with(|slot| slot.borrow_mut().take());
        drop(services);
        drop(deformables);
    }

    pub fn started() -> bool {
        SERVICES.with(|slot| slot.borrow().is_some())
    }

    fn current() -> Services {
        SERVICES
            .with(|slot| slot.borrow().clone())
            .unwrap_or_else(|| panic!("The render host has not started."))
    }

    pub fn pipeline() -> RenderPipelineRef {
        Self::current().pipeline
    }

    pub fn textures() -> TextureLibraryRef {
        Self::current().textures
    }

    pub fn meshes() -> Rc<VMeshLibrary> {
        Self::current().meshes
    }

    pub fn animations() -> Rc<MaterialAnimation> {
        Self::current().animations
    }

    pub fn materials() -> Rc<MaterialLibrary> {
        Self::current().materials
    }

    pub fn batcher() -> Rc<MaterialBatcher> {
        Self::current().materials.batcher().clone()
    }

    pub fn renderer() -> Rc<RenderManager> {
        Self::current().renderer
    }

    pub fn wires() -> Rc<VMeshWire> {
        Self::current().wires
    }

    pub fn appearance() -> Rc<AppearanceRenderer> {
        Self::current().appearance
    }

    pub fn alchemy() -> Rc<AlchemyRenderer> {
        Self::current().alchemy
    }

    pub fn deformables() -> Rc<DeformableComponent> {
        DEFORMABLES
            .with(|slot| slot.borrow().clone())
            .unwrap_or_else(|| panic!("The deformables have not been made."))
    }

    pub fn create_deformables(engine: &Rc<SceneEngine>) -> Rc<DeformableComponent> {
        let dacom = ProfileFile::dacom();
        let deformables = DeformableComponent::new(
            dacom.section("Deformable"),
            engine,
            &Self::renderer(),
            &Self::pipeline(),
            &Self::materials(),
        );
        DEFORMABLES.with(|slot| *slot.borrow_mut() = Some(deformables.clone()));
        deformables
    }
}
