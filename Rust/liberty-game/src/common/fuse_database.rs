use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static FUSE_DATABASE_FUSE_INI_FILES: RefCell<Vec<String>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct FuseDatabaseBase;

impl FuseDatabaseBase {
    pub fn with_fuse_ini_files<R>(f: impl FnOnce(&RefCell<Vec<String>>) -> R) -> R {
        FUSE_DATABASE_FUSE_INI_FILES.with(f)
    }
    pub fn new() -> Self {
        Self
    }
    pub fn add_fuse_ini_file(file: Option<&str>) {
        FUSE_DATABASE_FUSE_INI_FILES
            .with(|files| files.borrow_mut().push(file.unwrap_or("").to_string()));
    }
    pub fn shutdown() {
        FUSE_DATABASE_FUSE_INI_FILES.with(|files| files.borrow_mut().clear());
    }
}

pub trait FuseDatabase: Any {
    fn fuse_database_base(&self) -> &FuseDatabaseBase;
    fn fuse_database_rc(&self) -> Rc<dyn FuseDatabase>;
}
