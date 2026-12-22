use crate::interface::IWindowSetup;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::cell::RefCell;
use std::cell::RefMut;
use std::rc::Rc;
use std::rc::Weak;

pub struct IniWindowSetup {
    pub this: Weak<Self>,
    reader: RefCell<IniReader>,
}

impl IniWindowSetup {
    pub fn new(reader: IniReader) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            reader: RefCell::new(reader),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reader(&self) -> RefMut<'_, IniReader> {
        self.reader.borrow_mut()
    }
    pub fn take_reader(&self) -> IniReader {
        self.reader.take()
    }
    pub fn from_setup(setup: Option<&Rc<dyn IWindowSetup>>) -> Option<Rc<IniWindowSetup>> {
        setup.map(|setup| {
            (setup.clone() as Rc<dyn Any>)
                .downcast::<IniWindowSetup>()
                .unwrap_or_else(|_| panic!("Unable to cast the window setup to IniWindowSetup."))
        })
    }
}

impl IWindowSetup for IniWindowSetup {}
