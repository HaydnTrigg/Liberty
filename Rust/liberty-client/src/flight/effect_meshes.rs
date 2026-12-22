use crate::common::ModelLibraryRegister;
use crate::common::ObjectHandle;
use crate::common::ObjectHandleBase;
use crate::common::object_handle_delete;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Archetype;
use liberty_graphics::CompareFunction;
use liberty_graphics::ScopedState;
use liberty_rendering::alchemy::IFxMesh;
use liberty_rendering::alchemy::IFxMeshFactory;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::meshes::RenderOptions;
use std::rc::Rc;
use std::rc::Weak;

pub struct EffectMeshes;

impl EffectMeshes {
    pub fn create_factory(factory: &mut Option<Rc<dyn IFxMeshFactory>>) -> bool {
        *factory = Some(EffectMeshesFactory::new());
        true
    }
}

#[derive(Default)]
pub struct EffectMeshesMesh {
    pub this: Weak<Self>,
    pub base: ObjectHandleBase,
}

impl EffectMeshesMesh {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectHandleBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ObjectHandle for EffectMeshesMesh {
    fn object_handle_base(&self) -> &ObjectHandleBase {
        &self.base
    }
    fn object_handle_rc(&self) -> Rc<dyn ObjectHandle> {
        self.rc()
    }
    fn delete(&self) {
        IFxMesh::destroy(self);
        object_handle_delete(self);
    }
}

impl IFxMesh for EffectMeshesMesh {
    fn transform(&self) -> Transform {
        self.get_transform()
    }
    fn set_transform(&self, value: Transform) {
        ObjectHandle::set_transform(self, value);
    }
    fn update(&self, _seconds: f32) {
        let instance = self.base.instance.borrow().clone();
        if let Some(instance) = instance {
            instance.update_joints();
        }
    }
    fn render(&self, camera: &dyn IFxCamera) {
        let pipeline = RenderHost::pipeline();
        let _depth_write = ScopedState::new(&pipeline, |states| &mut states.z_write_enable, false);
        let _depth_function = ScopedState::new(
            &pipeline,
            |states| &mut states.z_function,
            CompareFunction::LessEqual,
        );
        let camera = camera
            .as_render_camera()
            .expect("Specified cast is not valid.");
        let instance = self.base.instance.borrow().clone();
        RenderHost::renderer().render_instance(
            camera,
            instance.as_ref(),
            1.0,
            RenderOptions {
                skip_culling: true,
                ..Default::default()
            },
            None,
            None,
        );
    }
    fn destroy(&self) {
        let mut model_materials = self.base.model_materials.borrow_mut().take();
        ModelLibraryRegister::release(&mut model_materials);
        *self.base.model_materials.borrow_mut() = model_materials;
        let instance = self.base.instance.borrow().clone();
        if let Some(instance) = instance {
            instance.destroy();
            *self.base.instance.borrow_mut() = None;
        }
    }
}

#[derive(Default)]
pub struct EffectMeshesFactory {
    pub this: Weak<Self>,
}

impl EffectMeshesFactory {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self { this: this.clone() })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl IFxMeshFactory for EffectMeshesFactory {
    fn create(&self, name: Option<&str>, position: Vector) -> Option<Rc<dyn IFxMesh>> {
        let file: String = format!("fx\\misc\\{}.3db", name.unwrap_or(""))
            .chars()
            .take(31)
            .collect();

        let (loaded, archetype) = Archetype::load(Some(&file));
        if !loaded {
            return None;
        }

        let mesh = EffectMeshesMesh::new();
        mesh.load_materials(Some(&file), None);
        mesh.create(archetype.as_ref().map(|archetype| archetype.archetype()));
        mesh.set_position(position);
        if let Some(mut archetype) = archetype {
            archetype.dispose();
        }
        Some(mesh)
    }
}
