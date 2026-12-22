use crate::common::ArchetypeClientMaterialLibraryFile;
use crate::common::ModelLibraries;
use liberty_files::DataFolder;
use liberty_files::utf::UtfEntry;
use liberty_platform::DacomCrc;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialSet;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;

thread_local! {
    static MODEL_LIBRARY_REGISTER_ENTRIES: RefCell<BTreeMap<u32, Rc<ModelLibraries>>> = RefCell::new(Default::default());
}

pub struct ModelLibraryRegister;

impl ModelLibraryRegister {
    pub fn with_entries<R>(f: impl FnOnce(&RefCell<BTreeMap<u32, Rc<ModelLibraries>>>) -> R) -> R {
        MODEL_LIBRARY_REGISTER_ENTRIES.with(f)
    }
    pub fn load(
        file: Option<&str>,
        activate: bool,
        max_texture_size: i32,
    ) -> Option<Rc<ModelLibraries>> {
        let file = file.filter(|file| !file.is_empty())?;

        let (added, entry) = Self::add(Some(file));
        if added {
            let Some(archive) = DataFolder::open_archive(file) else {
                Log::error(&format!(
                    "DATA: ModelLibraryRegister.Load could not load {file}."
                ));
                Self::remove(&entry);
                return None;
            };
            if !Self::load_libraries(&entry, &archive.root(), max_texture_size) {
                Self::remove(&entry);
                return None;
            }
        }

        if activate {
            entry.activate();
        }
        Some(entry)
    }
    pub fn load_from(
        root: &UtfEntry,
        file: Option<&str>,
        activate: bool,
        max_texture_size: i32,
    ) -> Option<Rc<ModelLibraries>> {
        let (added, entry) = Self::add(file);
        if added && !Self::load_libraries(&entry, root, max_texture_size) {
            Self::remove(&entry);
            return None;
        }

        if activate {
            entry.activate();
        }
        Some(entry)
    }
    pub fn load_list(
        libraries: Option<&[Rc<ArchetypeClientMaterialLibraryFile>]>,
        loaded: &mut [Option<Rc<ModelLibraries>>],
        max_count: u32,
    ) -> i32 {
        let Some(libraries) = libraries else {
            return 0;
        };
        if libraries.len() as u32 > max_count {
            Log::error("too many material files passed to the material loader");
        }

        let mut count = 0;
        for library in libraries {
            if count >= max_count as i32 {
                break;
            }
            loaded[count as usize] = Self::load(Some(&library.file.value), true, library.id);
            count += 1;
        }
        count
    }
    pub fn activate(library: Option<&Rc<ModelLibraries>>) {
        if let Some(library) = library {
            library.activate();
        }
    }
    pub fn release(library: &mut Option<Rc<ModelLibraries>>) {
        if let Some(entry) = library.take()
            && entry.release() <= 0
        {
            Self::remove(&entry);
        }
    }
    pub fn release_all() {
        let entries = Self::with_entries(|entries| entries.take());
        for entry in entries.values() {
            entry.unload();
        }
    }
    pub fn update(seconds: f32) {
        RenderHost::textures().borrow_mut().update(seconds);
        RenderHost::animations().update(seconds);
    }
    pub fn add(file: Option<&str>) -> (bool, Rc<ModelLibraries>) {
        let file = file.unwrap_or_else(|| panic!("Value cannot be null. (Parameter 'file')"));
        let id = DacomCrc::compute_str(file);
        if let Some(existing) = Self::with_entries(|entries| entries.borrow().get(&id).cloned()) {
            existing
                .reference_count
                .set(existing.reference_count.get() + 1);
            return (false, existing);
        }
        let entry = ModelLibraries::new(id);
        Self::with_entries(|entries| entries.borrow_mut().insert(id, entry.clone()));
        (true, entry)
    }
    pub fn remove(entry: &Rc<ModelLibraries>) {
        Self::with_entries(|entries| entries.borrow_mut().remove(&entry.id));
    }
    pub fn load_libraries(
        entry: &Rc<ModelLibraries>,
        root: &UtfEntry,
        max_texture_size: i32,
    ) -> bool {
        let textures = entry.load_textures(root, max_texture_size);
        let mut materials = false;
        if RenderHost::started() {
            let library = RenderHost::materials().load_library(Some(root));
            materials = library != MaterialSet::none();
            *entry.materials.borrow_mut() = library;
            let animations = RenderHost::animations().load_library(Some(root));
            *entry.animations.borrow_mut() = animations;
            let meshes = RenderHost::meshes().load_library(Some(root));
            *entry.meshes.borrow_mut() = meshes;
        }
        textures
            || materials
            || !entry.meshes.borrow().is_empty()
            || entry.animations.borrow().is_some()
    }
}
