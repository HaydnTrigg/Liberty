use indexmap::IndexMap;
use liberty_files::ini::IniReader;
use liberty_platform::IgnoreCase;
use std::cell::RefCell;
use std::marker::PhantomData;
use std::rc::Rc;
use std::rc::Weak;

pub type IniFieldReader<T> = Rc<dyn Fn(&T, &mut IniReader)>;

#[derive(Default)]
pub struct IniFields<T> {
    pub this: Weak<Self>,
    pub base: RefCell<IndexMap<IgnoreCase, IniFieldReader<T>>>,
    pub phantom_t: PhantomData<T>,
}

impl<T: 'static> IniFields<T> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RefCell::new(IndexMap::new()),
            phantom_t: PhantomData,
        })
    }
    pub fn new_inherited(inherited: &Rc<IniFields<T>>) -> Rc<Self> {
        let base = inherited.base.borrow().clone();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RefCell::new(base),
            phantom_t: PhantomData,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn insert(&self, name: &str, read: impl Fn(&T, &mut IniReader) + 'static) {
        self.base
            .borrow_mut()
            .insert(IgnoreCase::new(name), Rc::new(read));
    }
    pub fn with(
        self: Rc<Self>,
        name: &str,
        read: impl Fn(&T, &mut IniReader) + 'static,
    ) -> Rc<Self> {
        self.insert(name, read);
        self
    }
    pub fn read(&self, ini: &mut IniReader, target: &T) -> bool {
        let read = self
            .base
            .borrow()
            .get(&IgnoreCase::new(ini.name()))
            .cloned();
        match read {
            Some(read) => {
                read(target, ini);
                true
            }
            None => false,
        }
    }
}
