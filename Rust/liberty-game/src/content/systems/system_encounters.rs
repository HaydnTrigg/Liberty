use crate::content::encounters::Encounter;
use indexmap::IndexMap;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SystemEncounters {
    pub this: Weak<Self>,
    pub encounters: RefCell<IndexMap<u32, Rc<Encounter>>>,
}

impl SystemEncounters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            encounters: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let encounters: Vec<Rc<Encounter>> = self.encounters.borrow().values().cloned().collect();
        for encounter in encounters {
            encounter.delete();
        }
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn get(&self, id: u32) -> Rc<Encounter> {
        let encounter = self
            .encounters
            .borrow()
            .get(&id)
            .cloned()
            .unwrap_or_else(|| panic!("The given key '{}' was not present in the dictionary.", id));
        Encounter::duplicate(&encounter)
    }
}
