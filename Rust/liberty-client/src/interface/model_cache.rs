use crate::common::ModelLibraryRegister;
use crate::interface::ModelCacheEntry;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::ArchetypeLease;
use liberty_engine::scene::PartName;
use liberty_files::DataFolder;
use liberty_game::common::Archetype;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static MODEL_CACHE_INSTANCE: Rc<ModelCache> = ModelCache::initial_instance();
}

#[derive(Default)]
pub struct ModelCache {
    pub this: Weak<Self>,
    pub entries: RefCell<Vec<Rc<ModelCacheEntry>>>,
}

impl ModelCache {
    fn initial_instance() -> Rc<ModelCache> {
        Self::new()
    }
    pub fn instance() -> Rc<ModelCache> {
        MODEL_CACHE_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            entries: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, archetype: Option<ArchetypeLease>) {
        let added = archetype.as_ref().map(ArchetypeLease::archetype);
        if self.entries.borrow().iter().any(|entry| entry.equal(added)) {
            return;
        }
        self.entries
            .borrow_mut()
            .push(ModelCacheEntry::new(archetype));
    }
    pub fn release(&self) {
        for entry in self.entries.take() {
            if let Some(mut archetype) = entry.archetype.take() {
                archetype.dispose();
            }
            ModelLibraryRegister::release(&mut entry.model_materials.borrow_mut());
        }
    }
    pub fn load(&self, file: Option<&str>) {
        if let Some(mut archetype) =
            EngineHost::engine().find_archetype(&PartName::from_optional_name(file))
        {
            if self
                .entries
                .borrow()
                .iter()
                .any(|entry| entry.equal(Some(archetype.archetype())))
            {
                archetype.dispose();
                return;
            }
            self.entries
                .borrow_mut()
                .push(ModelCacheEntry::new(Some(archetype)));
            return;
        }

        let Some(archive) = DataFolder::open_archive(file.unwrap_or_default()) else {
            return;
        };

        let model_materials = ModelLibraryRegister::load_from(&archive.root(), file, true, -1);
        let mut scripts = None;
        let (result, lease) = Archetype::load_root_script(file, &archive.root(), &mut scripts);
        if !result {
            return;
        }

        let archetype = lease.as_ref().map(|lease| lease.archetype().clone());
        self.add(lease);
        for entry in self.entries.borrow().iter() {
            if entry.equal(archetype.as_ref()) {
                *entry.model_materials.borrow_mut() = model_materials.clone();
            }
        }
    }
}
