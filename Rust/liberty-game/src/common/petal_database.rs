use crate::common::PetalInterfaceDatabase;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static PETAL_DATABASE_DATABASE: RefCell<Rc<PetalInterfaceDatabase>> = RefCell::new(PetalDatabase::initial_database());
}

pub struct PetalDatabase;

impl PetalDatabase {
    fn initial_database() -> Rc<PetalInterfaceDatabase> {
        PetalInterfaceDatabase::new()
    }
    pub fn with_database<R>(f: impl FnOnce(&RefCell<Rc<PetalInterfaceDatabase>>) -> R) -> R {
        PETAL_DATABASE_DATABASE.with(f)
    }
    pub fn load(file_name: Option<&str>) {
        Self::get().load_from_ini(file_name);
    }
    pub fn destroy() {
        Self::get().destroy();
    }
    pub fn get() -> Rc<PetalInterfaceDatabase> {
        PETAL_DATABASE_DATABASE.with(|database| database.borrow().clone())
    }
}
