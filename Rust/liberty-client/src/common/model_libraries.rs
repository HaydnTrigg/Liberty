use crate::PerformanceOptions;
use crate::PerformanceOptionsEnumOptionType;
use liberty_files::utf::UtfEntry;
use liberty_graphics::textures::TextureSet;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialAnimationData;
use liberty_rendering::materials::MaterialSet;
use liberty_rendering::meshes::VMeshSet;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ModelLibraries {
    pub this: Weak<Self>,
    pub id: u32,
    pub textures: RefCell<TextureSet>,
    pub materials: RefCell<MaterialSet>,
    pub meshes: RefCell<VMeshSet>,
    pub animations: RefCell<Option<Vec<Rc<MaterialAnimationData>>>>,
    pub reference_count: Cell<i32>,
}

impl ModelLibraries {
    pub fn new(id: u32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id,
            textures: RefCell::new(TextureSet::none()),
            materials: RefCell::new(MaterialSet::none()),
            meshes: RefCell::new(VMeshSet::none()),
            animations: RefCell::new(None),
            reference_count: Cell::new(1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn activate(&self) {
        let materials = self.materials.borrow().clone();
        if materials != MaterialSet::none() {
            RenderHost::materials().verify_library(&materials);
            RenderHost::materials().update_library(&materials, 0.0);
        }
    }
    pub fn release(&self) -> i32 {
        self.reference_count.set(self.reference_count.get() - 1);
        if self.reference_count.get() <= 0 {
            self.unload();
        }
        self.reference_count.get()
    }
    pub fn unload(&self) {
        self.textures.replace(TextureSet::none()).dispose();
        self.materials.replace(MaterialSet::none()).dispose();
        let animations = self.animations.borrow_mut().take();
        if let Some(animations) = animations {
            RenderHost::animations().free_library(Some(&animations));
        }
        self.meshes.replace(VMeshSet::none()).dispose();
    }
    pub fn load_textures(&self, root: &UtfEntry, max_size: i32) -> bool {
        let mut max_size = max_size;
        let mut previous_lod_load_min = 0;
        let limited = PerformanceOptions::get_enum_option(
            PerformanceOptionsEnumOptionType::HighDetailTextures,
        ) < 1.0;
        let library = RenderHost::textures();
        if limited {
            if max_size == 0 {
                return false;
            }
            if max_size < 0 {
                max_size = 128;
            }
            previous_lod_load_min = library.borrow().lod_load_min();
            library.borrow_mut().set_lod_load_min(max_size as u32);
        }

        let textures = library.borrow_mut().load_library(Some(root));
        *self.textures.borrow_mut() = textures.clone();
        if limited {
            library.borrow_mut().set_lod_load_min(previous_lod_load_min);
        }
        textures != TextureSet::none()
    }
}
