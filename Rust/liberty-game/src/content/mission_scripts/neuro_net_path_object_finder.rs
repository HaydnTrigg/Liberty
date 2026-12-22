use crate::content::NameLimits;
use crate::server::space::StarSystemsSystemObject;
use crate::server::space::StarSystemsSystemObjectEnumerator;
use crate::server::space::StarSystemsSystemObjectEnumeratorBase;
use liberty_engine::mathematics::Vector;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NeuroNetPathObjectFinder {
    pub this: Weak<Self>,
    pub base: StarSystemsSystemObjectEnumeratorBase,
    pub name: String,
    pub position: Cell<Vector>,
    pub found: Cell<bool>,
}

impl NeuroNetPathObjectFinder {
    pub fn new(name: &str) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StarSystemsSystemObjectEnumeratorBase::new(),
            name: NameLimits::cut(Some(name), NameLimits::NICKNAME).unwrap_or_default(),
            position: Cell::new(Vector::default()),
            found: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StarSystemsSystemObjectEnumerator for NeuroNetPathObjectFinder {
    fn star_systems_system_object_enumerator_base(&self) -> &StarSystemsSystemObjectEnumeratorBase {
        &self.base
    }
    fn star_systems_system_object_enumerator_rc(
        &self,
    ) -> Rc<dyn StarSystemsSystemObjectEnumerator> {
        self.rc()
    }
    fn invoke(&self, object: &Rc<StarSystemsSystemObject>) -> bool {
        if self.found.get() || !eq_ignore_case(&object.nickname.borrow(), &self.name) {
            return true;
        }
        self.position.set(object.position.get());
        self.found.set(true);
        false
    }
}
