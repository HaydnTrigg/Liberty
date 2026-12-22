use crate::bases::CharacterScript;
use indexmap::IndexMap;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::animation::ScriptSet;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::DataFiles;
use liberty_game::common::NicknameId;
use liberty_platform::Log;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CHARACTER_SCRIPTS_INSTANCE: RefCell<Option<Rc<CharacterScripts>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct CharacterScripts {
    pub this: Weak<Self>,
    pub paths: RefCell<Vec<String>>,
    pub scripts: RefCell<IndexMap<u32, Rc<CharacterScript>>>,
    pub requests: RefCell<Vec<Rc<CharacterScript>>>,
    pub script_set: RefCell<Option<Rc<RefCell<ScriptSet>>>>,
}

impl CharacterScripts {
    pub fn with_static_instance<R>(
        f: impl FnOnce(&RefCell<Option<Rc<CharacterScripts>>>) -> R,
    ) -> R {
        CHARACTER_SCRIPTS_INSTANCE.with(f)
    }
    const MAX_REQUESTS: i32 = 256;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            paths: RefCell::new(Vec::new()),
            scripts: RefCell::new(IndexMap::new()),
            requests: RefCell::new(Vec::new()),
            script_set: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear_set(&self) {
        *self.script_set.borrow_mut() = None;
    }
    pub fn shutdown(&self) {
        self.paths.borrow_mut().clear();
        self.scripts.borrow_mut().clear();
        self.requests.borrow_mut().clear();
        *self.script_set.borrow_mut() = None;
    }
    pub fn find(&self, id: u32) -> Option<Rc<CharacterScript>> {
        self.scripts.borrow().get(&id).cloned()
    }
    fn load_subset(&self, path: &str, names: &[Option<&str>]) {
        let Some(archive) = DataFiles::open_archive(Some(path)) else {
            Log::warning(&format!("Failed to open {path}"));
            return;
        };
        let script_set = self.script_set.borrow().clone();
        if let Some(script_set) = script_set {
            script_set.borrow_mut().load_subset(&archive.root(), names);
        }
    }
    pub fn load_scripts(&self, id: u32) -> Option<Rc<RefCell<ScriptSet>>> {
        let script = self.find(id)?;
        if script.reference_count.get() == 0 {
            let name = script.name.borrow().clone();
            self.load_subset(&script.path, &[Some(&name)]);
        }
        script.reference_count.set(script.reference_count.get() + 1);
        self.script_set.borrow().clone()
    }
    pub fn release_scripts(&self, id: u32) {
        let Some(script) = self.find(id) else {
            return;
        };
        script.reference_count.set(script.reference_count.get() - 1);
        if script.reference_count.get() == 0 {
            let name = script.name.borrow().clone();
            let script_set = self.script_set.borrow().clone();
            if let Some(script_set) = script_set {
                script_set.borrow_mut().unload_subset(&[Some(&name)]);
            }
        }
    }
    pub fn load_scripts_name(&self, name: Option<&str>) -> Option<Rc<RefCell<ScriptSet>>> {
        self.load_scripts(NicknameId::create(name))
    }
    pub fn release_scripts_name(&self, name: Option<&str>) {
        self.release_scripts(NicknameId::create(name));
    }
    pub fn add_script(&self, name: String, path: String) {
        let id = NicknameId::create(Some(&name));
        self.scripts
            .borrow_mut()
            .entry(id)
            .or_insert_with(|| CharacterScript::new(name, id, path));
    }
    pub fn find_path(&self, path: Option<&str>) -> Option<String> {
        self.paths
            .borrow()
            .iter()
            .find(|entry| path == Some(entry.as_str()))
            .cloned()
    }
    pub fn init(&self, costumes: &Rc<CostumeDescriptions>) {
        let script_set = EngineHost::engine().animation().create_script_set();
        *self.script_set.borrow_mut() = Some(Rc::new(RefCell::new(script_set)));

        let directories = costumes.animations.borrow().clone();
        for path in directories {
            if self.find_path(Some(&path)).is_some() {
                continue;
            }
            self.paths.borrow_mut().push(path.clone());

            if let Some(archive) = DataFiles::open_archive(Some(&path)) {
                ScriptSet::enumerate_scripts(
                    |name| self.add_script(name.to_string(), path.clone()),
                    Some(&archive.root()),
                );
            } else {
                Log::warning(&format!("Failed to open {path}"));
            }
        }
    }
    pub fn request_scripts(&self, name: Option<&str>) {
        if let Some(script) = self.find(NicknameId::create(name)) {
            self.requests.borrow_mut().push(script);
        }
    }
    pub fn load_requested_scripts(&self) {
        loop {
            let path = match self.requests.borrow().first() {
                Some(script) => script.path.clone(),
                None => break,
            };
            let mut names: Vec<String> = Vec::new();
            let mut request_index = 0;
            while request_index < self.requests.borrow().len() {
                let script = self.requests.borrow()[request_index].clone();
                if script.path != path {
                    request_index += 1;
                    continue;
                }
                if names.len() >= Self::MAX_REQUESTS as usize {
                    break;
                }

                if script.reference_count.get() == 0 {
                    names.push(script.name.borrow().clone());
                }
                script.reference_count.set(script.reference_count.get() + 1);
                self.requests.borrow_mut().remove(request_index);
            }

            if !names.is_empty() {
                let names: Vec<Option<&str>> =
                    names.iter().map(|name| Some(name.as_str())).collect();
                self.load_subset(&path, &names);
            }
        }
    }
    pub fn get() -> Rc<CharacterScripts> {
        Self::instance()
    }
    pub fn load_script_paths() {
        Self::instance().init(&CostumeDescriptions::required());
    }
    pub fn shutdown_instance() {
        Self::instance().shutdown();
    }
    pub fn load_default_scripts() {
        let preloads = CostumeDescriptions::required().preloads.borrow().clone();
        for name in &preloads {
            Self::instance().load_scripts_name(Some(name));
        }
    }
    pub fn reset_scripts() {
        let manager = Self::instance();
        for script in manager.scripts.borrow().values() {
            script.reference_count.set(0);
        }
        let script_set = EngineHost::engine().animation().create_script_set();
        *manager.script_set.borrow_mut() = Some(Rc::new(RefCell::new(script_set)));
    }
    pub fn instance() -> Rc<CharacterScripts> {
        CHARACTER_SCRIPTS_INSTANCE.with(|instance| {
            instance
                .borrow_mut()
                .get_or_insert_with(CharacterScripts::new)
                .clone()
        })
    }
}
