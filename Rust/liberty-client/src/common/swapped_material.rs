use liberty_game::common::DataFiles;
use liberty_graphics::textures::TextureLease;
use liberty_graphics::textures::TextureSet;
use liberty_platform::DacomCrc;
use liberty_platform::Log;
use liberty_platform::starts_with_ignore_case;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialBase;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SwappedMaterial {
    pub this: Weak<Self>,
    pub material: RefCell<Option<String>>,
    own_texture_name: RefCell<Option<String>>,
    own_texture: RefCell<TextureLease>,
    swapped_texture: RefCell<TextureLease>,
    swapped: Cell<bool>,
}

impl SwappedMaterial {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            material: RefCell::new(None),
            own_texture_name: RefCell::new(None),
            own_texture: RefCell::new(TextureLease::none()),
            swapped_texture: RefCell::new(TextureLease::none()),
            swapped: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_material(&self) -> String {
        self.material()
            .unwrap_or_else(|| panic!("There is no String where one is needed."))
    }
    fn release_textures(&self) {
        self.own_texture.replace(TextureLease::none()).dispose();
        self.swapped_texture.replace(TextureLease::none()).dispose();
    }
    fn restore(&self) {
        if self.swapped.get() {
            let name = self.own_texture_name.borrow().clone();
            self.set_texture(name);
            self.release_textures();
            self.swapped.set(false);
        }
    }
    pub fn material(&self) -> Option<String> {
        self.material.borrow().clone()
    }
    pub fn set_material(&self, value: Option<String>) {
        *self.material.borrow_mut() = value;
    }
    pub fn reset(&self) {
        *self.material.borrow_mut() = None;
        *self.own_texture_name.borrow_mut() = None;
        *self.own_texture.borrow_mut() = TextureLease::none();
        *self.swapped_texture.borrow_mut() = TextureLease::none();
        self.swapped.set(false);
    }
    pub fn delete(&self) {
        self.release();
    }
    pub fn release(&self) {
        self.restore();
        *self.material.borrow_mut() = None;
        *self.own_texture_name.borrow_mut() = None;
        self.release_textures();
        self.reset();
    }
    fn load(&self) -> bool {
        let name = self.required_material();
        let Some(material) = Self::find_material(&name) else {
            return false;
        };

        if let Some(texture) = material.diffuse_texture() {
            let texture_name = texture.name();
            *self.own_texture_name.borrow_mut() = texture_name.clone();
            let texture_name =
                texture_name.unwrap_or_else(|| panic!("There is no String where one is needed."));
            let found = RenderHost::textures()
                .borrow_mut()
                .acquire_crc(DacomCrc::compute_str(&texture_name));
            if found != TextureLease::none() {
                *self.own_texture.borrow_mut() = found;
            }
        } else {
            Log::error(&format!("Cannot find Dt_name parameter in material {name}"));
        }

        true
    }
    fn set_texture(&self, name: Option<String>) {
        let material_name = self.required_material();
        let Some(material) = Self::find_material(&material_name) else {
            Log::error(&format!("cannot find material name {material_name}"));
            return;
        };

        if let Some(texture) = material.diffuse_texture() {
            texture.set_name(name);
        } else {
            Log::error(&format!(
                "Cannot find Dt_name parameter in material {material_name}"
            ));
        }

        material.verify();
    }
    pub fn set_material_str(&self, name: String) -> bool {
        *self.material.borrow_mut() = Some(name);
        let result = self.load();
        self.swapped.set(false);
        result
    }
    pub fn swap(&self, name: Option<&str>, file: Option<&str>) {
        self.restore();

        let archive = DataFiles::open_archive(file);
        let name = name.unwrap_or_else(|| panic!("Value cannot be null. (Parameter 'name')"));
        let id = DacomCrc::compute_str(name);
        let root = archive.map(|archive| archive.root());
        let mut library = TextureSet::none();
        let textures = RenderHost::textures();
        let loaded = textures
            .borrow_mut()
            .load_texture(root.as_ref(), Some(name));
        if !loaded {
            library = textures.borrow_mut().load_library(root.as_ref());
        }
        let found = textures.borrow_mut().acquire_crc(id);
        if found != TextureLease::none() {
            *self.swapped_texture.borrow_mut() = found;
        }
        library.dispose();

        self.set_texture(Some(name.to_string()));
        self.swapped.set(true);
    }
    pub fn find_material(name: &str) -> Option<Rc<dyn MaterialBase>> {
        let count = RenderHost::materials().material_count();
        (0..count)
            .map(Self::listed_material)
            .find(|material| starts_with_ignore_case(&material.name(), name))
    }
    fn listed_material(index: i32) -> Rc<dyn MaterialBase> {
        RenderHost::materials()
            .get_material(index)
            .unwrap_or_else(|| panic!("The batcher has no material {index}."))
    }
}
