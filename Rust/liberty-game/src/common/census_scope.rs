use crate::common::CensusWriter;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CensusScope {
    pub this: Weak<Self>,
    census: Rc<CensusWriter>,
    disposed: Cell<bool>,
}

impl CensusScope {
    pub fn new(census: Rc<CensusWriter>, name: &str) -> Rc<Self> {
        census.push(name.to_string());
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            census,
            disposed: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.census.pop();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn dispose(&self) {
        if !self.disposed.replace(true) {
            self.delete();
        }
    }
}

impl Drop for CensusScope {
    fn drop(&mut self) {
        self.dispose();
    }
}
