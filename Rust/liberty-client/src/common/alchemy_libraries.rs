use indexmap::IndexMap;
use liberty_files::DataFolder;
use liberty_game::common::UniqueCacheString;
use liberty_platform::IgnoreCase;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ALCHEMY_LIBRARIES_LIBRARIES: RefCell<IndexMap<IgnoreCase, Rc<AlchemyLibrariesLoadedLibrary>>> = RefCell::new(Default::default());
    static ALCHEMY_LIBRARIES_NEXT_ID: Cell<i32> = const { Cell::new(1) };
}

pub struct AlchemyLibraries;

impl AlchemyLibraries {
    pub fn with_libraries<R>(
        f: impl FnOnce(&RefCell<IndexMap<IgnoreCase, Rc<AlchemyLibrariesLoadedLibrary>>>) -> R,
    ) -> R {
        ALCHEMY_LIBRARIES_LIBRARIES.with(f)
    }
    pub fn next_id() -> i32 {
        ALCHEMY_LIBRARIES_NEXT_ID.with(Cell::get)
    }
    pub fn set_next_id(value: i32) {
        ALCHEMY_LIBRARIES_NEXT_ID.with(|cell| cell.set(value));
    }
    pub fn load(file: &UniqueCacheString) -> i32 {
        if file.value.is_empty() {
            return -1;
        }

        let key = IgnoreCase::new(&file.value);
        if let Some(loaded) =
            Self::with_libraries(|libraries| libraries.borrow().get(&key).cloned())
        {
            loaded.reference_count.set(loaded.reference_count.get() + 1);
            return loaded.id;
        }

        if !RenderHost::started() {
            return -1;
        }

        let Some(archive) = DataFolder::open_archive(&file.value) else {
            Log::error(&format!("Failed to load {}.", file.value));
            return -1;
        };

        let root = archive.root();
        RenderHost::alchemy().nodes().read(Some(&root));
        RenderHost::alchemy()
            .runtime()
            .effect_library()
            .read(Some(&root));

        let id = Self::next_id();
        Self::set_next_id(id + 1);
        Self::with_libraries(|libraries| {
            libraries
                .borrow_mut()
                .insert(key, AlchemyLibrariesLoadedLibrary::new(id))
        });
        id
    }
    pub fn release(id: i32) {
        if id == -1 {
            return;
        }

        Self::with_libraries(|libraries| {
            if let Some((name, entry)) = libraries.borrow().iter().find(|(_, entry)| entry.id == id)
            {
                entry.reference_count.set(entry.reference_count.get() - 1);
                if entry.reference_count.get() < 0 {
                    Log::error(&format!("{} ref count < 0!", name.0));
                }
            }
        });
    }
    pub fn shutdown() {
        let libraries = Self::with_libraries(|libraries| libraries.take());
        for (name, entry) in &libraries {
            if entry.reference_count.get() > 0 {
                Log::warning(&format!(
                    "AlchemyLibraries.Shutdown: {} has {} dangling references.",
                    name.0,
                    entry.reference_count.get()
                ));
            }
        }
    }
}

#[derive(Default)]
pub struct AlchemyLibrariesLoadedLibrary {
    pub this: Weak<Self>,
    pub reference_count: Cell<i32>,
    pub id: i32,
}

impl AlchemyLibrariesLoadedLibrary {
    pub fn new(id: i32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            reference_count: Cell::new(1),
            id,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
