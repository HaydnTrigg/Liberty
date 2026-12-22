use crate::common::ILoadingScreen;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static LOADING_PROGRESS_SCREEN: RefCell<Option<Rc<dyn ILoadingScreen>>> = RefCell::new(Default::default());
}

pub struct LoadingProgress;

impl LoadingProgress {
    pub fn with_screen<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn ILoadingScreen>>>) -> R) -> R {
        LOADING_PROGRESS_SCREEN.with(f)
    }
    pub fn register(screen: Option<Rc<dyn ILoadingScreen>>) {
        let has_screen = screen.is_some();
        LOADING_PROGRESS_SCREEN.with(|cell| *cell.borrow_mut() = screen);
        IniReader::set_opening(if has_screen {
            Some(Rc::new(LoadingProgress::refresh))
        } else {
            None
        });
    }
    pub fn refresh() {
        let screen = LOADING_PROGRESS_SCREEN.with(|cell| cell.borrow().clone());
        if let Some(screen) = screen {
            screen.refresh();
        }
    }
}
