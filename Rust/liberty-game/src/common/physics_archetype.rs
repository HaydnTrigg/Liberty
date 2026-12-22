use indexmap::IndexMap;
use indexmap::IndexSet;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_physics::world::PhysicsSurface;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::io::Cursor;
use std::io::Read;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static PHYSICS_ARCHETYPE_DEFAULT_PART: RefCell<Rc<PhysicsArchetypePart>> = RefCell::new(PhysicsArchetype::initial_default_part());
}

pub struct PhysicsArchetype;

impl PhysicsArchetype {
    pub const SURFACE_FILE_VERSION: f32 = 2.0;
    fn initial_default_part() -> Rc<PhysicsArchetypePart> {
        PhysicsArchetypePart::new()
    }
    pub fn with_default_part<R>(f: impl FnOnce(&RefCell<Rc<PhysicsArchetypePart>>) -> R) -> R {
        PHYSICS_ARCHETYPE_DEFAULT_PART.with(f)
    }
    pub fn load_surfaces(file: Option<&str>, parts: &mut IndexMap<u32, Rc<PhysicsArchetypePart>>) {
        let file_name = file.unwrap_or("");
        let Some(bytes) = DataFolder::read_all_bytes(file_name) else {
            return;
        };
        let mut surface_file = Cursor::new(bytes);
        let mut header = [0u8; 4];
        if Self::read_bytes(&mut surface_file, &mut header) != 4 {
            return;
        }

        let mut version: f32 = 1.0;
        if header.eq_ignore_ascii_case(b"vers")
            && !Self::read_float(&mut surface_file, &mut version)
        {
            return;
        }
        if version != Self::SURFACE_FILE_VERSION {
            Log::warning(&format!(
                "{file_name} uses old format, must be rebuilt to version {:.6}.  Non-ignorable.",
                Self::SURFACE_FILE_VERSION
            ));
            return;
        }

        let mut r#type = [0u8; 4];
        loop {
            let mut id: u32 = 0;
            if !Self::read_uint(&mut surface_file, &mut id) {
                return;
            }

            let part = match parts.get(&id) {
                None => {
                    let part = PhysicsArchetypePart::new();
                    parts.insert(id, part.clone());
                    part
                }
                Some(part) => {
                    Log::error(&format!(
                        "Error reading {file_name}. Duplicate part ids: {id}. Second used."
                    ));
                    part.clear();
                    part.clone()
                }
            };

            let mut count: i32 = 0;
            Self::read_int(&mut surface_file, &mut count);
            for _ in 0..count {
                Self::read_bytes(&mut surface_file, &mut r#type);
                if r#type.eq_ignore_ascii_case(b"surf") {
                    let mut size: i32 = 0;
                    Self::read_int(&mut surface_file, &mut size);
                    let mut data = vec![0u8; size as usize];
                    Self::read_bytes(&mut surface_file, &mut data);
                    *part.surface.borrow_mut() = Some(PhysicsSurface::from_bytes(&data));
                } else if r#type.eq_ignore_ascii_case(b"exts") {
                    let mut extents_min = part.extents_min.get();
                    Self::read_vector(&mut surface_file, &mut extents_min);
                    part.extents_min.set(extents_min);
                    let mut extents_max = part.extents_max.get();
                    Self::read_vector(&mut surface_file, &mut extents_max);
                    part.extents_max.set(extents_max);
                } else if r#type.eq_ignore_ascii_case(b"!fxd") {
                    part.fixed.set(false);
                } else if r#type.eq_ignore_ascii_case(b"hpid") {
                    let mut hardpoints: i32 = 0;
                    Self::read_int(&mut surface_file, &mut hardpoints);
                    for _ in 0..hardpoints {
                        let mut hardpoint: u32 = 0;
                        Self::read_uint(&mut surface_file, &mut hardpoint);
                        part.hardpoints.borrow_mut().insert(hardpoint);
                    }
                } else {
                    Log::error(&format!(
                        "File({file_name}) Part({id}) contains unrecognized info type. Aborting."
                    ));
                    return;
                }
            }
        }
    }
    fn read_bytes(surface_file: &mut Cursor<Vec<u8>>, buffer: &mut [u8]) -> usize {
        surface_file.read(buffer).unwrap_or(0)
    }
    fn read_uint(surface_file: &mut Cursor<Vec<u8>>, value: &mut u32) -> bool {
        let mut bytes = value.to_le_bytes();
        let read = Self::read_bytes(surface_file, &mut bytes) == 4;
        *value = u32::from_le_bytes(bytes);
        read
    }
    fn read_int(surface_file: &mut Cursor<Vec<u8>>, value: &mut i32) -> bool {
        let mut bits = *value as u32;
        let read = Self::read_uint(surface_file, &mut bits);
        *value = bits as i32;
        read
    }
    fn read_float(surface_file: &mut Cursor<Vec<u8>>, value: &mut f32) -> bool {
        let mut bits = value.to_bits();
        let read = Self::read_uint(surface_file, &mut bits);
        *value = f32::from_bits(bits);
        read
    }
    fn read_vector(surface_file: &mut Cursor<Vec<u8>>, value: &mut Vector) {
        Self::read_float(surface_file, &mut value.x);
        Self::read_float(surface_file, &mut value.y);
        Self::read_float(surface_file, &mut value.z);
    }
    fn default_part_surface() -> Vec<u8> {
        vec![
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80, 0x3E, 0x02, 0x00,
            0x80, 0x3D, 0x03, 0x00, 0x80, 0x3D, 0xC4, 0xD0, 0x90, 0x3D, 0x00, 0x00, 0x40, 0x3F,
            0xEC, 0x00, 0x00, 0x00, 0x30, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x1C, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xD7, 0xB3,
            0x5D, 0x3F, 0x91, 0x91, 0x91, 0x00, 0x70, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x06, 0x00, 0x00, 0x00, 0x00, 0x20, 0x00, 0x00, 0x00, 0x00,
            0x06, 0x00, 0x01, 0x00, 0x08, 0x00, 0x02, 0x00, 0x0C, 0x00, 0x01, 0x20, 0x00, 0x00,
            0x00, 0x00, 0x10, 0x00, 0x03, 0x00, 0x0B, 0x00, 0x01, 0x00, 0xFA, 0x7F, 0x02, 0x50,
            0x00, 0x00, 0x04, 0x00, 0x04, 0x00, 0x02, 0x00, 0xF8, 0x7F, 0x01, 0x00, 0x08, 0x00,
            0x03, 0x40, 0x00, 0x00, 0x02, 0x00, 0xFC, 0x7F, 0x04, 0x00, 0x08, 0x00, 0x00, 0x00,
            0xF4, 0x7F, 0x04, 0x30, 0x00, 0x00, 0x01, 0x00, 0xF5, 0x7F, 0x03, 0x00, 0x05, 0x00,
            0x04, 0x00, 0xF8, 0x7F, 0x05, 0x20, 0x00, 0x00, 0x03, 0x00, 0xF0, 0x7F, 0x00, 0x00,
            0xF8, 0x7F, 0x04, 0x00, 0xFB, 0x7F, 0x00, 0x00, 0x00, 0xBF, 0x00, 0x00, 0x00, 0xBF,
            0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3F, 0x00, 0x00,
            0x00, 0x3F, 0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xBF,
            0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x3F, 0x00, 0x00, 0x00, 0xBF, 0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xBF, 0x00, 0x00,
            0x00, 0x00,
        ]
    }
    pub fn get_default_part() -> Rc<PhysicsArchetypePart> {
        let part = PHYSICS_ARCHETYPE_DEFAULT_PART.with(|part| part.borrow().clone());
        if part.surface.borrow().is_none() {
            *part.surface.borrow_mut() =
                Some(PhysicsSurface::from_bytes(&Self::default_part_surface()));
            part.extents_min.set(Vector::new(-0.5, -0.5, -0.5));
            part.extents_max.set(Vector::new(0.5, 0.5, 0.5));
        }
        part
    }
}

#[derive(Default)]
pub struct PhysicsArchetypePart {
    pub this: Weak<Self>,
    pub fixed: Cell<bool>,
    pub surface: RefCell<Option<Rc<PhysicsSurface>>>,
    pub extents_min: Cell<Vector>,
    pub extents_max: Cell<Vector>,
    pub hardpoints: RefCell<IndexSet<u32>>,
}

impl PhysicsArchetypePart {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            fixed: Cell::new(true),
            surface: RefCell::new(None),
            extents_min: Cell::new(Vector::default()),
            extents_max: Cell::new(Vector::default()),
            hardpoints: RefCell::new(IndexSet::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<PhysicsArchetypePart> {
        let copy = PhysicsArchetypePart::new();
        copy.fixed.set(self.fixed.get());
        *copy.surface.borrow_mut() = self.surface.borrow().clone();
        copy.extents_min.set(self.extents_min.get());
        copy.extents_max.set(self.extents_max.get());
        *copy.hardpoints.borrow_mut() = self.hardpoints.borrow().clone();
        copy
    }
    pub fn clear(&self) {
        self.fixed.set(true);
        *self.surface.borrow_mut() = None;
        self.extents_min.set(Vector::new(0.0, 0.0, 0.0));
        self.extents_max.set(Vector::new(0.0, 0.0, 0.0));
        self.hardpoints.borrow_mut().clear();
    }
}
