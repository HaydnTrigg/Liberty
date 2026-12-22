use crate::flight::ClientFuse;
use indexmap::IndexMap;
use liberty_files::ini::IniReader;
use liberty_game::common::Fuse;
use liberty_game::common::FuseDatabase;
use liberty_game::common::FuseDatabaseBase;
use liberty_game::common::IdString;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_FUSE_DATABASE_INSTANCE: Rc<ClientFuseDatabase> = ClientFuseDatabase::initial_instance();
}

#[derive(Default)]
pub struct ClientFuseDatabase {
    pub this: Weak<Self>,
    pub base: FuseDatabaseBase,
    pub fuses: RefCell<IndexMap<u32, Rc<ClientFuse>>>,
}

impl ClientFuseDatabase {
    fn initial_instance() -> Rc<ClientFuseDatabase> {
        Self::new()
    }
    pub fn instance() -> Rc<ClientFuseDatabase> {
        CLIENT_FUSE_DATABASE_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: FuseDatabaseBase::new(),
            fuses: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_fuses() -> IndexMap<u32, Rc<ClientFuse>> {
        Self::instance().fuses.borrow().clone()
    }
    pub fn shutdown_default() {
        let instance = Self::instance();
        for fuse in Self::get_fuses().values() {
            fuse.delete();
        }
        instance.fuses.borrow_mut().clear();
    }
    pub fn load() {
        let files = FuseDatabaseBase::with_fuse_ini_files(|files| files.borrow().clone());
        for file in &files {
            Self::instance().load_file(file);
        }
    }
    pub fn load_file(&self, file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }

        ini.read_header();
        while !ini.is_end() {
            if ini.is_header("fuse") {
                let fuse = ClientFuse::new();
                if fuse.read(&mut ini) && !self.fuses.borrow().contains_key(&fuse.get_name().id) {
                    self.fuses.borrow_mut().insert(fuse.get_name().id, fuse);
                } else {
                    fuse.delete();
                }
            } else {
                ini.read_header();
            }
        }
    }
    pub fn find(name: IdString) -> Option<Rc<ClientFuse>> {
        Self::instance().fuses.borrow().get(&name.id).cloned()
    }
}

impl FuseDatabase for ClientFuseDatabase {
    fn fuse_database_base(&self) -> &FuseDatabaseBase {
        &self.base
    }
    fn fuse_database_rc(&self) -> Rc<dyn FuseDatabase> {
        self.rc()
    }
}
