use crate::common::LibraryTexture;
use crate::common::LibraryTextureBase;
use crate::common::QuadRect;
use crate::common::Shape;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_files::text::AsciiLowerCaseKey;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_graphics::textures::TextureLease;
use liberty_graphics::textures::TextureObject;
use liberty_graphics::textures::TextureSet;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SHAPE_MAP_EFFECTS: Rc<dyn ShapeMap> = ShapeMapBase::initial_effects();
}

#[derive(Default)]
pub struct ShapeMapBase {
    pub this: Weak<Self>,
    shapes: RefCell<BTreeMap<AsciiLowerCaseKey, Rc<Shape>>>,
    last_name: RefCell<Option<String>>,
    last_shape: RefCell<Option<Rc<Shape>>>,
}

impl ShapeMapBase {
    fn initial_effects() -> Rc<dyn ShapeMap> {
        ShapeMapBase::new_rc()
    }
    pub fn effects() -> Rc<dyn ShapeMap> {
        SHAPE_MAP_EFFECTS.with(Clone::clone)
    }
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            shapes: RefCell::new(BTreeMap::new()),
            last_name: RefCell::new(None),
            last_shape: RefCell::new(None),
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
    pub fn find_texture(name: &str) -> TextureObject {
        let lease = LibraryTextureBase::acquire(name);
        if lease == TextureLease::none() {
            Log::warning(&format!("''\n\nmissing texture ({name})"));
        }
        let texture = lease.texture();
        lease.dispose();
        texture
    }
    pub fn open_file(ini: &mut IniReader, file: &str) -> bool {
        ini.open(&DataFolder::path(file))
    }
}

pub trait ShapeMap: Any {
    fn shape_map_base(&self) -> &ShapeMapBase;
    fn shape_map_rc(&self) -> Rc<dyn ShapeMap>;
    fn count(&self) -> i32 {
        self.shape_map_base().shapes.borrow().len() as i32
    }
    fn get(&self, name: &str) -> Rc<Shape> {
        let base = self.shape_map_base();
        let key = AsciiLowerCaseKey::new(name);
        let found = base.shapes.borrow().get(&key).cloned();
        match found {
            Some(shape) => shape,
            None => {
                let shape = Shape::new();
                base.shapes.borrow_mut().insert(key, shape.clone());
                shape
            }
        }
    }
    fn lookup(&self, name: Option<String>) -> Option<Rc<Shape>> {
        let base = self.shape_map_base();
        let same = base
            .last_name
            .borrow()
            .as_deref()
            .zip(name.as_deref())
            .is_some_and(|(last, name)| eq_ignore_case(last, name))
            || (base.last_name.borrow().is_none() && name.is_none());
        if base.last_shape.borrow().is_none() || !same {
            let shape = base
                .shapes
                .borrow()
                .get(&AsciiLowerCaseKey::new(name.as_deref().unwrap_or("")))
                .cloned();
            *base.last_name.borrow_mut() = name;
            *base.last_shape.borrow_mut() = shape;
        }
        base.last_shape.borrow().clone()
    }
    fn find_shape(&self, name: Option<&str>) -> Option<Rc<Shape>> {
        let shape = self.lookup(name.map(str::to_string));
        if shape.is_none() {
            Log::warning(&format!(
                "ShapeMap: unable to find shape '{}'",
                name.unwrap_or("")
            ));
        }
        shape
    }
    fn clear(&self) {
        let base = self.shape_map_base();
        let shapes: Vec<Rc<Shape>> = base.shapes.borrow().values().cloned().collect();
        for shape in shapes.iter().rev() {
            shape.delete();
        }
        base.shapes.borrow_mut().clear();
        *base.last_shape.borrow_mut() = None;
    }
    fn get_enumerator(&self) -> Box<dyn Iterator<Item = (String, Rc<Shape>)>> {
        let entries: Vec<(String, Rc<Shape>)> = self
            .shape_map_base()
            .shapes
            .borrow()
            .iter()
            .map(|(name, shape)| (name.0.clone(), shape.clone()))
            .collect();
        Box::new(entries.into_iter())
    }
    fn unload(&self) {
        let shapes: Vec<Rc<Shape>> = self
            .shape_map_base()
            .shapes
            .borrow()
            .values()
            .cloned()
            .collect();
        for shape in &shapes {
            shape.release();
        }
        self.clear();
    }
    fn load(&self, file: &str) {
        let mut ini = IniReader::new();
        let mut libraries: Vec<TextureSet> = Vec::new();

        let textures = RenderHost::textures();
        let old_lod_min = textures.borrow().lod_load_min();
        textures.borrow_mut().set_lod_load_min(0);

        if ShapeMapBase::open_file(&mut ini, file) {
            let mut last_texture_file = String::new();
            let mut texture = TextureObject::none();
            let mut texture_has_shapes = true;

            while ini.read_header() {
                let mut dim_shape: Option<Rc<Shape>> = None;

                if ini.is_header("Texture") {
                    while ini.read_value() {
                        if ini.is_value("file") {
                            texture = TextureObject::none();
                            texture_has_shapes = true;
                            dim_shape = None;

                            let name = ini.get_string(0);
                            if !name.is_empty() && !eq_ignore_case(&last_texture_file, &name) {
                                last_texture_file = name;

                                let texture_file = DataFolder::open_archive(&last_texture_file);
                                if let Some(texture_file) = texture_file {
                                    let root = texture_file.root();
                                    let library = textures.borrow_mut().load_library(Some(&root));
                                    libraries.push(library);
                                } else {
                                    Log::error(&format!("\nfile not found ({last_texture_file})"));
                                }
                            }
                        } else if ini.is_value("name") || ini.is_value("texture_name") {
                            if !texture_has_shapes {
                                Log::error("\nshape definition never followed texture");
                            }

                            dim_shape = None;
                            texture_has_shapes = false;
                            let name = ini.get_string(0);
                            texture = ShapeMapBase::find_texture(&name);
                        } else if ini.is_value("shape_name") {
                            texture_has_shapes = true;
                            if texture == TextureObject::none() {
                                Log::error(
                                    "\n'shape_name' field must be preceeded by valid 'texture_name' field",
                                );
                                continue;
                            }

                            let name = ini.get_string(0);
                            let found = self.get(&name);
                            if found.texture() == TextureObject::none() {
                                found.set_texture(&texture);
                                dim_shape = Some(found);
                            } else {
                                dim_shape = None;
                                Log::error(&format!("\nshape name ({name}) already found"));
                            }
                        } else if ini.is_value("tex_shape") {
                            dim_shape = None;
                            texture = TextureObject::none();
                            if !texture_has_shapes {
                                Log::error("\nshape definition never followed texture");
                            }

                            let name = ini.get_string(0);
                            let loaded = ShapeMapBase::find_texture(&name);
                            if loaded != TextureObject::none() {
                                let found = self.get(&name);
                                if found.texture() == TextureObject::none() {
                                    found.set_texture(&loaded);
                                } else {
                                    Log::error(&format!("\nshape name ({name}) already found"));
                                }
                            }
                        } else if ini.is_value("dim") {
                            if texture == TextureObject::none() {
                                Log::error(
                                    "\n'dim' field must be preceeded by 'texture_name' field",
                                );
                            } else if let Some(shape) = dim_shape.take() {
                                let value = |value_index: u32| {
                                    (if !ini.is_empty(value_index) {
                                        ini.get_number(value_index)
                                    } else {
                                        -1.0
                                    }) as f32
                                };
                                let lower_right_y = value(7);
                                let lower_right_x = value(6);
                                let upper_left_y = value(5);
                                let upper_left_x = value(4);
                                let height = ini.get_number(3) as f32;
                                let width = ini.get_number(2) as f32;
                                let y = ini.get_number(1) as f32;
                                let x = ini.get_number(0) as f32;
                                shape.set_rect(
                                    x,
                                    y,
                                    width,
                                    height,
                                    QuadRect {
                                        x0: upper_left_x,
                                        y0: upper_left_y,
                                        x1: lower_right_x,
                                        y1: lower_right_y,
                                    },
                                );
                            } else {
                                Log::error("\n'dim' field must be preceeded by 'shape_name' field");
                            }
                        } else {
                            let text = format!("unknown [Shape] parameter {}", ini.name());
                            Log::warning(&text);
                        }
                    }
                } else if ini.is_header("Shape") {
                    texture_has_shapes = true;
                    let mut name = String::new();
                    let mut x = 0.0f32;
                    let mut y = 0.0f32;
                    let mut width = 0.0f32;
                    let mut height = 0.0f32;
                    let mut upper_left_x = -1.0f32;
                    let mut upper_left_y = -1.0f32;
                    let mut lower_right_x = -1.0f32;
                    let mut lower_right_y = -1.0f32;

                    while ini.read_value() {
                        if ini.is_value("name") || ini.is_value("shape_name") {
                            name = ini.get_string(0);
                        } else if ini.is_value("x") {
                            x = ini.get_number(0) as f32;
                        } else if ini.is_value("y") {
                            y = ini.get_number(0) as f32;
                        } else if ini.is_value("w") {
                            width = ini.get_number(0) as f32;
                        } else if ini.is_value("h") {
                            height = ini.get_number(0) as f32;
                        } else if ini.is_value("upper_left") {
                            upper_left_x = ini.get_number(0) as f32;
                            upper_left_y = ini.get_number(1) as f32;
                        } else if ini.is_value("lower_right") {
                            lower_right_x = (ini.get_number(0) + 1.0) as f32;
                            lower_right_y = (ini.get_number(1) + 1.0) as f32;
                        } else if ini.is_value("dim") {
                            x = ini.get_number(0) as f32;
                            y = ini.get_number(1) as f32;
                            width = ini.get_number(2) as f32;
                            height = ini.get_number(3) as f32;
                            upper_left_x = ini.get_number(4) as f32;
                            upper_left_y = ini.get_number(5) as f32;
                            lower_right_x = ini.get_number(6) as f32;
                            lower_right_y = ini.get_number(7) as f32;
                        } else {
                            Log::warning("\nunknown shape parameter");
                        }
                    }

                    if name.is_empty() {
                        Log::error("\nno shape name was specified");
                    } else if texture == TextureObject::none() {
                        Log::error("bad texture id");
                    } else {
                        let found = self.get(&name);
                        if found.texture() != TextureObject::none() {
                            Log::error(&format!("\nshape name ({name}) already found"));
                        } else {
                            found.set_texture(&texture);
                            found.set_rect(
                                x,
                                y,
                                width,
                                height,
                                QuadRect {
                                    x0: upper_left_x,
                                    y0: upper_left_y,
                                    x1: lower_right_x,
                                    y1: lower_right_y,
                                },
                            );
                        }
                    }
                }
            }
        } else {
            Log::error(&format!("unable to load shape file '{file}'"));
        }

        for library in &libraries {
            library.dispose();
        }
        textures.borrow_mut().set_lod_load_min(old_lod_min);
    }
}

impl ShapeMap for ShapeMapBase {
    fn shape_map_base(&self) -> &ShapeMapBase {
        self
    }
    fn shape_map_rc(&self) -> Rc<dyn ShapeMap> {
        self.rc()
    }
}
