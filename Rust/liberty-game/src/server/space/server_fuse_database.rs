use crate::common::Fuse;
use crate::common::FuseDatabase;
use crate::common::FuseDatabaseBase;
use crate::server::ServerModule;
use crate::server::space::ServerFuse;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ServerFuseDatabase {
    pub this: Weak<Self>,
    pub base: FuseDatabaseBase,
    pub fuses: RefCell<BTreeMap<u32, Rc<ServerFuse>>>,
}

impl ServerFuseDatabase {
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
    pub fn get_fuses() -> BTreeMap<u32, Rc<ServerFuse>> {
        ServerModule::current().fuse_database.fuses.borrow().clone()
    }
    pub fn load() {
        let files = FuseDatabaseBase::with_fuse_ini_files(|files| files.borrow().clone());
        let database = ServerModule::current().fuse_database.clone();
        for file in &files {
            database.load_file(file);
        }
    }
    pub fn shutdown_default() {
        let database = ServerModule::current().fuse_database.clone();
        let fuses: Vec<Rc<ServerFuse>> = database.fuses.borrow().values().cloned().collect();
        for fuse in fuses {
            fuse.delete();
        }
        database.fuses.borrow_mut().clear();
    }
    pub fn load_file(&self, file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }

        ini.read_header();
        while !ini.is_end() {
            if !ini.is_header("fuse") {
                ini.read_header();
                continue;
            }

            let fuse = ServerFuse::new();
            if !fuse.read(&mut ini) {
                fuse.delete();
                continue;
            }
            let id = fuse.get_name().id;
            let added = {
                let mut fuses = self.fuses.borrow_mut();
                if let std::collections::btree_map::Entry::Vacant(e) = fuses.entry(id) {
                    e.insert(fuse.clone());
                    true
                } else {
                    false
                }
            };
            if !added {
                fuse.delete();
            }
        }
    }
}

impl FuseDatabase for ServerFuseDatabase {
    fn fuse_database_base(&self) -> &FuseDatabaseBase {
        &self.base
    }
    fn fuse_database_rc(&self) -> Rc<dyn FuseDatabase> {
        self.rc()
    }
}
