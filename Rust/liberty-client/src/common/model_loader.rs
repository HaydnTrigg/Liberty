use crate::common::ArchetypeClientMaterialLibraryFile;
use crate::common::ModelLibraries;
use crate::common::ModelLibraryRegister;
use crate::flight::ModelAnimations;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::EngineArchetype;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::PartName;
use liberty_game::common::Archetype;
use liberty_game::common::DataFiles;
use liberty_graphics::textures::TextureSet;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialSet;
use std::cell::RefCell;
use std::rc::Rc;

pub struct ModelLoader;

impl ModelLoader {
    pub fn load_instance(
        file: Option<&str>,
        animations: Option<&Rc<ModelAnimations>>,
        libraries: Option<&[Rc<ArchetypeClientMaterialLibraryFile>]>,
        loaded: Option<&mut Vec<Option<Rc<ModelLibraries>>>>,
    ) -> Option<Rc<EngineInstance>> {
        Self::load_instance_archetype(file, animations, libraries, loaded).0
    }
    pub fn load_instance_archetype(
        file: Option<&str>,
        animations: Option<&Rc<ModelAnimations>>,
        libraries: Option<&[Rc<ArchetypeClientMaterialLibraryFile>]>,
        loaded: Option<&mut Vec<Option<Rc<ModelLibraries>>>>,
    ) -> (Option<Rc<EngineInstance>>, Option<Rc<EngineArchetype>>) {
        let engine = EngineHost::engine();
        if let Some(mut existing) = engine.find_archetype(&PartName::from_optional_name(file)) {
            let archetype = existing.archetype().clone();

            let instance = engine.create_instance(Some(&archetype), None);
            existing.dispose();
            if let Some(animations) = animations {
                let scripts = DataFiles::open_archive(file)
                    .unwrap_or_else(|| panic!("There is no UtfArchive where one is needed."));
                animations.set_scripts(
                    engine
                        .animation()
                        .load_script_set(Some(&scripts.root()))
                        .map(|scripts| Rc::new(RefCell::new(scripts))),
                );
            }

            return (instance, Some(archetype));
        }

        let Some(archive) = DataFiles::open_archive(file) else {
            Log::warning(&format!("file ({}) does not exist.", file.unwrap_or("")));
            return (None, None);
        };
        let root = archive.root();

        let mut file_libraries = ModelLibraryRegister::load_from(&root, file, true, -1);
        let mut list_libraries: [Option<Rc<ModelLibraries>>; 5] = Default::default();
        let count = ModelLibraryRegister::load_list(libraries, &mut list_libraries, 5) as usize;

        let mut instance = None;
        let mut archetype = None;
        let (archetype_loaded, loaded_archetype) = Archetype::load_root(file, &root);
        if !archetype_loaded {
            Log::warning(&format!(
                "couldnt load archetype ({}) .",
                file.unwrap_or("")
            ));
        } else {
            archetype = loaded_archetype
                .as_ref()
                .map(|lease| lease.archetype().clone());

            instance = engine.create_instance(archetype.as_ref(), None);
            if let Some(mut lease) = loaded_archetype {
                lease.dispose();
            }
            if let Some(animations) = animations {
                animations.set_scripts(
                    engine
                        .animation()
                        .load_script_set(Some(&root))
                        .map(|scripts| Rc::new(RefCell::new(scripts))),
                );
            }
        }

        match loaded {
            Some(loaded) if archetype_loaded => {
                loaded.push(file_libraries);
                loaded.extend(list_libraries.into_iter().take(count));
            }
            _ => {
                ModelLibraryRegister::release(&mut file_libraries);
                for library in list_libraries.iter_mut().take(count) {
                    ModelLibraryRegister::release(library);
                }
            }
        }

        (instance, archetype)
    }
    pub fn load_texture_library(file: Option<&str>) -> TextureSet {
        let archive = DataFiles::open_archive(file);
        RenderHost::textures()
            .borrow_mut()
            .load_library(archive.map(|archive| archive.root()).as_ref())
    }
    pub fn load_material_library(file: Option<&str>) -> MaterialSet {
        let archive = DataFiles::open_archive(file);
        let library =
            RenderHost::materials().load_library(archive.map(|archive| archive.root()).as_ref());
        RenderHost::materials().verify_library(&library);
        RenderHost::materials().update_library(&library, 0.0);
        library
    }
}
