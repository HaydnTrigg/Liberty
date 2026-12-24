use crate::common::ModelLibraries;
use crate::common::ModelLibraryRegister;
use glam::{Affine3, Mat3, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::EngineArchetype;
use liberty_engine::scene::EngineInstance;
use liberty_files::DataFolder;
use liberty_game::common::Archetype;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::meshes::RenderOptions;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ObjectHandleBase {
    pub this: Weak<Self>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub model_materials: RefCell<Option<Rc<ModelLibraries>>>,
    pub extra_materials: RefCell<Option<Rc<ModelLibraries>>>,
}

impl ObjectHandleBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            instance: RefCell::new(Default::default()),
            model_materials: RefCell::new(Default::default()),
            extra_materials: RefCell::new(Default::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait ObjectHandle: Any {
    fn object_handle_base(&self) -> &ObjectHandleBase;
    fn object_handle_rc(&self) -> Rc<dyn ObjectHandle>;
    fn delete(&self) {
        object_handle_delete(self)
    }
    fn is_valid(&self) -> bool {
        self.object_handle_base().instance.borrow().is_some()
    }
    fn create(&self, archetype: Option<&Rc<EngineArchetype>>) -> bool {
        if self.is_valid() {
            self.unload();
        }

        let instance = EngineHost::engine().create_instance(archetype, None);
        *self.object_handle_base().instance.borrow_mut() = instance;
        self.is_valid()
    }
    fn load_model(&self, file: Option<&str>, materials: Option<&str>) -> bool {
        let Some(archive) = DataFolder::open_archive(file.unwrap_or("")) else {
            return false;
        };

        self.load_materials(file, materials);

        let (result, mut archetype) = Archetype::load_root(file, &archive.root());
        if result {
            self.create(archetype.as_ref().map(|archetype| archetype.archetype()));
            if let Some(archetype) = &mut archetype {
                archetype.dispose();
            }
        }
        result
    }
    fn load_materials(&self, file: Option<&str>, materials: Option<&str>) {
        if let Some(file) = file {
            let libraries = ModelLibraryRegister::load(Some(file), true, -1);
            *self.object_handle_base().model_materials.borrow_mut() = libraries;
        }

        if let Some(materials) = materials {
            let libraries = ModelLibraryRegister::load(Some(materials), true, -1);
            *self.object_handle_base().extra_materials.borrow_mut() = libraries;
        }
    }
    fn unload(&self) {
        let base = self.object_handle_base();
        let instance = base.instance.borrow().clone();
        if let Some(instance) = &instance {
            instance.destroy();
        }

        *base.instance.borrow_mut() = None;

        let mut model_materials = base.model_materials.borrow_mut().take();
        ModelLibraryRegister::release(&mut model_materials);
        *base.model_materials.borrow_mut() = model_materials;
        let mut extra_materials = base.extra_materials.borrow_mut().take();
        ModelLibraryRegister::release(&mut extra_materials);
        *base.extra_materials.borrow_mut() = extra_materials;
    }
    fn get_position(&self) -> Vec3 {
        live_instance(self.object_handle_base())
            .map_or(Vec3::default(), |instance| instance.position())
    }
    fn set_position(&self, position: Vec3) {
        if let Some(instance) = live_instance(self.object_handle_base()) {
            instance.set_position(position);
        }
    }
    fn get_orientation(&self) -> Mat3 {
        live_instance(self.object_handle_base())
            .map_or(Mat3::IDENTITY, |instance| instance.orientation())
    }
    fn set_orientation(&self, orientation: Mat3) {
        if let Some(instance) = live_instance(self.object_handle_base()) {
            instance.set_orientation(orientation);
        }
    }
    fn get_transform(&self) -> Affine3 {
        live_instance(self.object_handle_base())
            .map_or(Affine3::IDENTITY, |instance| instance.transform())
    }
    fn set_transform(&self, transform: Affine3) {
        if let Some(instance) = live_instance(self.object_handle_base()) {
            instance.set_transform(transform);
        }
    }
    fn update_instance(&self) {
        let instance = self.object_handle_base().instance.borrow().clone();
        if let Some(instance) = instance {
            instance.update_joints();
        }
    }
    fn get_bounding_sphere(&self, center: &mut Vec3) -> f32 {
        let mut radius = -1.0f32;
        *center = Vec3::default();
        let instance = live_instance(self.object_handle_base());
        if let Some(instance) = &instance {
            (radius, *center) = instance.get_bounding_sphere(true);
        }
        *center = instance
            .as_ref()
            .map_or(Affine3::IDENTITY, |instance| instance.transform())
            .transform_point3(*center);
        radius
    }
    fn draw_instance(&self, camera: &Rc<dyn IRenderCamera>, skip_culling: bool) {
        let instance = self.object_handle_base().instance.borrow().clone();
        RenderHost::renderer().render_instance(
            &**camera,
            instance.as_ref(),
            1.0,
            RenderOptions {
                skip_culling,
                ..Default::default()
            },
            None,
            None,
        );
    }
}

fn live_instance(base: &ObjectHandleBase) -> Option<Rc<EngineInstance>> {
    EngineInstance::live(base.instance.borrow().as_ref())
}

pub fn object_handle_delete<This: ObjectHandle + ?Sized>(_this: &This) {}

impl ObjectHandle for ObjectHandleBase {
    fn object_handle_base(&self) -> &ObjectHandleBase {
        self
    }
    fn object_handle_rc(&self) -> Rc<dyn ObjectHandle> {
        self.rc()
    }
}
