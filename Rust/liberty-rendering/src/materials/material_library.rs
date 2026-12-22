use std::cell::{Cell, RefCell};
use std::collections::BTreeMap;
use std::rc::{Rc, Weak};

use liberty_engine::meshes::TriangleMeshData;
use liberty_files::profile::ProfileFile;
use liberty_files::utf::UtfEntry;
use liberty_graphics::RenderPipelineRef;
use liberty_graphics::textures::TextureLibraryRef;
use liberty_platform::{DacomCrc, Log, eq_ignore_case};

use crate::materials::material_pattern::MaterialPattern;
use crate::materials::{
    MaterialBatcher, MaterialMapType, MaterialRef, MaterialServices, MaterialSet, MaterialTypes,
};

const TYPE_FILE_LENGTH: usize = 259;

struct Entry {
    material: Option<MaterialRef>,
    holds: i32,
}

struct MaterialMap {
    r#type: MaterialMapType,
    pattern: MaterialPattern,
    type_name: String,
}

pub struct MaterialLibrary {
    self_ref: Weak<MaterialLibrary>,
    materials: RefCell<BTreeMap<u32, Entry>>,
    libraries: RefCell<Vec<MaterialSet>>,
    material_maps: RefCell<Vec<MaterialMap>>,
    services: Rc<MaterialServices>,
    batcher: Rc<MaterialBatcher>,
    detail_texture: Cell<bool>,
    atmosphere: Cell<bool>,
    emissive_texture: Cell<bool>,
    hud_animation: Cell<bool>,
}

impl MaterialLibrary {
    pub fn new(pipeline: &RenderPipelineRef, textures: &TextureLibraryRef) -> Rc<MaterialLibrary> {
        Rc::new_cyclic(|self_ref| MaterialLibrary {
            self_ref: self_ref.clone(),
            materials: RefCell::new(BTreeMap::new()),
            libraries: RefCell::new(Vec::new()),
            material_maps: RefCell::new(Vec::new()),
            services: Rc::new(MaterialServices::new(
                pipeline.clone(),
                textures.clone(),
                self_ref.clone(),
            )),
            batcher: MaterialBatcher::new(pipeline),
            detail_texture: Cell::new(true),
            atmosphere: Cell::new(true),
            emissive_texture: Cell::new(true),
            hud_animation: Cell::new(true),
        })
    }

    pub fn services(&self) -> &Rc<MaterialServices> {
        &self.services
    }

    pub fn batcher(&self) -> &Rc<MaterialBatcher> {
        &self.batcher
    }

    pub fn detail_texture(&self) -> bool {
        self.detail_texture.get()
    }

    pub fn set_detail_texture(&self, value: bool) {
        self.detail_texture.set(value);
    }

    pub fn atmosphere(&self) -> bool {
        self.atmosphere.get()
    }

    pub fn set_atmosphere(&self, value: bool) {
        self.atmosphere.set(value);
    }

    pub fn emissive_texture(&self) -> bool {
        self.emissive_texture.get()
    }

    pub fn set_emissive_texture(&self, value: bool) {
        self.emissive_texture.set(value);
    }

    pub fn hud_animation(&self) -> bool {
        self.hud_animation.get()
    }

    pub fn set_hud_animation(&self, value: bool) {
        self.hud_animation.set(value);
    }

    pub fn initialize(&self) {
        let dacom = ProfileFile::dacom();
        for line in dacom.section("MaterialMap").lines() {
            let Some(last) = line.rfind('=') else {
                continue;
            };
            let first = line.find('=').expect("the line has an equals sign");
            let mut map_type = MaterialMapType::Type;
            let mut pattern_start = 0;
            if first != last {
                let keyword = Self::trim_end(&Self::skip_blanks(&line[..first + 1]), "=; \t");
                map_type = if eq_ignore_case(&keyword, "name") {
                    MaterialMapType::Name
                } else {
                    MaterialMapType::Type
                };
                pattern_start = first + 1;
            }
            let pattern =
                Self::trim_end(&Self::skip_blanks(&line[pattern_start..last + 1]), "=; \t");
            let type_name = Self::trim_end(&Self::skip_blanks(&line[last + 1..]), "; \t");
            self.add_material_map(map_type, &pattern, &type_name);
        }
        self.batcher.initialize();
    }

    pub(crate) fn skip_blanks(text: &str) -> String {
        text.trim_start_matches([' ', '\t']).to_string()
    }

    pub(crate) fn trim_end(text: &str, trim: &str) -> String {
        text.trim_end_matches(|character| trim.contains(character))
            .to_string()
    }

    pub(crate) fn lower_name(name: &str) -> String {
        let units: Vec<u16> = name.encode_utf16().collect();
        let length = units
            .len()
            .min((TriangleMeshData::MATERIAL_NAME_LENGTH - 1) as usize);
        let lowered: Vec<u16> = units[..length]
            .iter()
            .map(|&unit| {
                if (b'A' as u16..=b'Z' as u16).contains(&unit) {
                    unit + (b'a' - b'A') as u16
                } else {
                    unit
                }
            })
            .collect();
        String::from_utf16_lossy(&lowered)
    }

    pub(crate) fn cut_name(name: &str) -> String {
        let units: Vec<u16> = name.encode_utf16().collect();
        if units.len() < TriangleMeshData::MATERIAL_NAME_LENGTH as usize {
            name.to_string()
        } else {
            String::from_utf16_lossy(
                &units[..(TriangleMeshData::MATERIAL_NAME_LENGTH - 1) as usize],
            )
        }
    }

    fn create_material_entry(&self, material_name: &str, type_name: &str) -> Option<MaterialRef> {
        let name = Self::lower_name(material_name);
        let r#type = Self::cut_name(type_name);
        let resolved = self
            .match_material_map(&name, &r#type)
            .unwrap_or_else(|| r#type.clone());
        let batched = self.batcher.is_batched(&name, &resolved);
        let Some(material) = MaterialTypes::create(&resolved) else {
            if batched {
                Log::notice(&format!(
                    "Batched material references invalid super type ({resolved})\n"
                ));
            } else {
                Log::warning(&format!(
                    "Unable to create material '{name}' ('{}', '{resolved}')\n",
                    r#type
                ));
            }
            return None;
        };
        if batched {
            self.batcher.batch(&material);
        }
        material.initialize(&self.services);
        material.set_name(&name);
        self.materials.borrow_mut().insert(
            DacomCrc::compute_str(material_name),
            Entry {
                material: Some(material.clone()),
                holds: 1,
            },
        );
        Some(material)
    }

    pub fn add_material_map(&self, map_type: MaterialMapType, pattern: &str, type_name: &str) {
        Log::notice(&format!(
            "Adding material map: {}:{pattern}:{type_name}",
            if map_type == MaterialMapType::Type {
                "Type"
            } else {
                "Name"
            }
        ));
        self.material_maps.borrow_mut().insert(
            0,
            MaterialMap {
                r#type: map_type,
                pattern: MaterialPattern::new(pattern),
                type_name: Self::cut_name(type_name),
            },
        );
    }

    pub fn match_material_map(&self, material_name: &str, material_type: &str) -> Option<String> {
        for map in self.material_maps.borrow().iter() {
            let matched = if map.r#type == MaterialMapType::Name {
                map.pattern.is_match(Some(material_name))
            } else {
                map.r#type == MaterialMapType::Type && map.pattern.is_match(Some(material_type))
            };
            if matched {
                return Some(map.type_name.clone());
            }
        }
        None
    }

    pub fn load_library(&self, directory: Option<&UtfEntry>) -> MaterialSet {
        let Some(library) = directory.and_then(|directory| directory.directory("Material library"))
        else {
            return MaterialSet::none();
        };

        let mut contents = Vec::new();
        for child in library.children() {
            let child_name = child.name();
            if child_name.starts_with('.') || !child.is_directory() {
                continue;
            }
            let crc = DacomCrc::compute_str(&child_name);
            if let Some(entry) = self.materials.borrow_mut().get_mut(&crc) {
                entry.holds += 1;
                contents.push(crc);
                continue;
            }
            let Some(r#type) = Self::read_type(&child) else {
                continue;
            };
            let Some(material) = self.create_material_entry(&child_name, &r#type) else {
                continue;
            };
            material.load(&child);
            material.set_name(&child_name);
            if let Some(entry) = self.materials.borrow_mut().get_mut(&crc) {
                entry.holds += 1;
            }
            contents.push(crc);
        }
        let loaded = MaterialSet::new(Some(self.self_ref.clone()), contents);
        self.libraries.borrow_mut().push(loaded.clone());
        loaded
    }

    fn read_type(directory: &UtfEntry) -> Option<String> {
        let bytes = directory.read_all("Type")?;
        let length = bytes.len().min(TYPE_FILE_LENGTH);
        let end = bytes[..length]
            .iter()
            .position(|&byte| byte == 0)
            .unwrap_or(length);
        Some(bytes[..end].iter().map(|&byte| byte as char).collect())
    }

    pub(crate) fn release(&self, library: &MaterialSet) {
        {
            let mut libraries = self.libraries.borrow_mut();
            let Some(position) = libraries.iter().position(|item| item == library) else {
                return;
            };
            libraries.remove(position);
        }
        for crc in library.materials() {
            let mut materials = self.materials.borrow_mut();
            let Some(entry) = materials.get_mut(crc) else {
                continue;
            };
            if entry.holds > 1 {
                entry.holds -= 1;
            }
            if entry.holds <= 1 {
                let removed = materials.remove(crc);
                drop(materials);
                drop(removed);
            }
        }
    }

    fn materials_of(&self, library: &MaterialSet) -> Vec<Option<MaterialRef>> {
        if !self.libraries.borrow().iter().any(|item| item == library) {
            return Vec::new();
        }
        let materials = self.materials.borrow();
        library
            .materials()
            .iter()
            .filter_map(|crc| materials.get(crc).map(|entry| entry.material.clone()))
            .collect()
    }

    pub fn verify_library(&self, library: &MaterialSet) {
        for material in self.materials_of(library).into_iter().flatten() {
            material.verify();
        }
    }

    pub fn update_library(&self, library: &MaterialSet, seconds: f32) {
        for material in self.materials_of(library).into_iter().flatten() {
            material.update(seconds);
        }
    }

    pub fn update_materials(&self, seconds: f32) {
        let materials: Vec<MaterialRef> = self
            .materials
            .borrow()
            .values()
            .filter_map(|entry| entry.material.clone())
            .collect();
        for material in materials {
            material.update(seconds);
        }
    }

    pub fn create_material(&self, material_name: &str, type_name: &str) -> Option<MaterialRef> {
        if let Some(entry) = self
            .materials
            .borrow()
            .get(&DacomCrc::compute_str(material_name))
        {
            return entry.material.clone();
        }
        self.create_material_entry(material_name, type_name)
    }

    pub fn find_material(&self, crc: u32) -> Option<MaterialRef> {
        self.materials
            .borrow()
            .get(&crc)
            .and_then(|entry| entry.material.clone())
    }

    pub fn remove_material(&self, crc: u32) {
        let mut materials = self.materials.borrow_mut();
        let Some(entry) = materials.get_mut(&crc) else {
            return;
        };
        entry.holds -= 1;
        let material = entry.material.take();
        if entry.holds <= 1 {
            let removed = materials.remove(&crc);
            drop(materials);
            drop(removed);
        } else {
            drop(materials);
        }
        drop(material);
    }

    pub fn material_count(&self) -> i32 {
        self.materials.borrow().len() as i32
    }

    pub fn get_material(&self, number: i32) -> Option<MaterialRef> {
        let materials = self.materials.borrow();
        if number as u32 >= materials.len() as u32 {
            return None;
        }
        materials
            .values()
            .nth(number as usize)
            .and_then(|entry| entry.material.clone())
    }
}
