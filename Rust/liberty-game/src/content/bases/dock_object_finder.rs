use crate::common::BaseId;
use crate::common::ObjectId;
use crate::server::space::StarSystemsSystemObject;
use crate::server::space::StarSystemsSystemObjectEnumerator;
use crate::server::space::StarSystemsSystemObjectEnumeratorBase;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DockObjectFinder {
    pub this: Weak<Self>,
    pub base: StarSystemsSystemObjectEnumeratorBase,
    pub base_2: BaseId,
    pub dock_object: Cell<ObjectId>,
    pub position: Cell<Vector>,
}

impl DockObjectFinder {
    pub fn new(base: BaseId, position: &mut Vector) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StarSystemsSystemObjectEnumeratorBase::new(),
            base_2: base,
            dock_object: Cell::new(Default::default()),
            position: Cell::new(*position),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StarSystemsSystemObjectEnumerator for DockObjectFinder {
    fn star_systems_system_object_enumerator_base(&self) -> &StarSystemsSystemObjectEnumeratorBase {
        &self.base
    }
    fn star_systems_system_object_enumerator_rc(
        &self,
    ) -> Rc<dyn StarSystemsSystemObjectEnumerator> {
        self.rc()
    }
    fn invoke(&self, object: &Rc<StarSystemsSystemObject>) -> bool {
        if object.dock_with.get() != self.base_2 {
            return true;
        }
        self.dock_object
            .set(ObjectId::from_nickname(Some(&object.nickname.borrow())));
        self.position.set(object.position.get());
        false
    }
}
