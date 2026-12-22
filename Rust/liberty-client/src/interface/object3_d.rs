use crate::common::ObjectHandle;
use crate::common::ObjectHandleBase;
use crate::common::Rgba;
use crate::interface::ModelCache;
use crate::interface::ObjectColor;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Transform;
use liberty_engine::scene::EngineArchetype;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::PartName;
use liberty_engine::scene::animation::ScriptSet;
use liberty_files::DataFolder;
use liberty_game::common::Archetype;
use liberty_game::common::CompoundInstances;
use liberty_graphics::CompareFunction;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::AppearanceColorSlot;
use liberty_rendering::meshes::RenderOptions;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Object3D {
    pub this: Weak<Self>,
    pub base: ObjectHandleBase,
    pub animation_scripts: RefCell<Option<Rc<RefCell<ScriptSet>>>>,
    pub color: Rc<ObjectColor>,
}

impl Object3D {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectHandleBase::new(),
            animation_scripts: RefCell::new(None),
            color: ObjectColor::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn instance(&self) -> Option<Rc<EngineInstance>> {
        self.base.instance.borrow().clone()
    }
    pub fn create_colored(&self, archetype: Option<&Rc<EngineArchetype>>) {
        if !self.create(archetype) {
            return;
        }
        let Some(root) = self.instance() else {
            return;
        };
        for part in CompoundInstances::self_and_parts(&root) {
            part.set_color_source(Some(self.color.clone()));
        }
    }
    pub fn set_color(&self, color: Rgba) {
        self.color.r.set(color.r as f32 * (1.0 / 255.0));
        self.color.g.set(color.g as f32 * (1.0 / 255.0));
        self.color.b.set(color.b as f32 * (1.0 / 255.0));
        self.color.alpha.set(color.a as f32 * (1.0 / 255.0));
    }
    pub fn load(&self, file: Option<&str>, materials: Option<&str>, cache: bool) -> bool {
        if let Some(mut existing) =
            EngineHost::engine().find_archetype(&PartName::from_optional_name(file))
        {
            self.create_colored(Some(existing.archetype()));
            existing.dispose();
            return self.is_valid();
        }

        if let Some(archive) = DataFolder::open_archive(file.unwrap_or_default()) {
            self.load_materials(file, materials);
            let mut scripts = self.animation_scripts.borrow().clone();
            let (result, loaded) = Archetype::load_root_script(file, &archive.root(), &mut scripts);
            *self.animation_scripts.borrow_mut() = scripts;
            if result {
                let archetype = loaded.as_ref().map(|loaded| loaded.archetype().clone());
                if cache {
                    ModelCache::instance().add(loaded);
                    self.create_colored(archetype.as_ref());
                } else {
                    self.create_colored(archetype.as_ref());
                    if let Some(mut loaded) = loaded {
                        loaded.dispose();
                    }
                }
            }
        }

        self.is_valid()
    }
    pub fn release(&self) {
        *self.animation_scripts.borrow_mut() = None;
        if self.is_valid() {
            self.unload();
        }
    }
    pub fn draw(&self, camera: &Rc<dyn IRenderCamera>, z_test: bool, scale: f32) {
        {
            let pipeline = RenderHost::pipeline();
            let mut pipeline = pipeline.borrow_mut();
            let states = pipeline.states();
            states.z_function = if z_test {
                CompareFunction::LessEqual
            } else {
                CompareFunction::Always
            };
            states.z_write_enable = !z_test;
        }

        let instance = self.instance();
        if scale != 1.0 {
            let mut modifier = Transform::identity();
            modifier.orientation.scale(scale);
            RenderHost::renderer().render_instance(
                camera.as_ref(),
                instance.as_ref(),
                1.0,
                RenderOptions {
                    local_scale: true,
                    ..Default::default()
                },
                Some(modifier),
                None,
            );
        } else {
            RenderHost::renderer().render_instance(
                camera.as_ref(),
                instance.as_ref(),
                1.0,
                RenderOptions::default(),
                None,
                None,
            );
        }
    }
    pub fn get_bounding_box(&self, r#box: &mut [f32]) -> bool {
        let Some(instance) = self.instance() else {
            return false;
        };

        RenderHost::renderer().get_bounding_box(Some(instance.archetype()), 1.0, r#box);
        true
    }
}

impl ObjectHandle for Object3D {
    fn object_handle_base(&self) -> &ObjectHandleBase {
        &self.base
    }
    fn object_handle_rc(&self) -> Rc<dyn ObjectHandle> {
        self.rc()
    }
    fn delete(&self) {
        self.release();
        crate::common::object_handle_delete(self);
    }
}
