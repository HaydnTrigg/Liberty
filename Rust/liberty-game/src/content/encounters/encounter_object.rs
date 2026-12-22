use crate::common::ObjectId;
use crate::content::NpcShip;
use crate::content::encounters::EncounterGroupBase;
use crate::content::encounters::EncounterObjectPart;
use crate::content::encounters::EncounterObjectState;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct EncounterObjectBase {
    pub hostile: Cell<bool>,
    pub state: Cell<EncounterObjectState>,
    pub is_target: Cell<bool>,
    pub attitude: Cell<f32>,
    pub object: Cell<ObjectId>,
    npc: RefCell<Option<Rc<NpcShip>>>,
    pub parts: RefCell<Vec<Rc<EncounterObjectPart>>>,
}

impl EncounterObjectBase {
    pub fn new() -> Self {
        Self {
            hostile: Cell::new(true),
            state: Cell::new(EncounterObjectState::default()),
            is_target: Cell::new(false),
            attitude: Cell::new(EncounterGroupBase::NO_ATTITUDE),
            object: Cell::new(ObjectId::default()),
            npc: RefCell::new(None),
            parts: RefCell::new(Vec::new()),
        }
    }
    pub fn copy_parts(parts: &mut Vec<Rc<EncounterObjectPart>>, other: &[Rc<EncounterObjectPart>]) {
        parts.clear();
        for part in other {
            parts.push(part.clone_default());
        }
    }
}

pub trait EncounterObject: Any {
    fn encounter_object_base(&self) -> &EncounterObjectBase;
    fn encounter_object_rc(&self) -> Rc<dyn EncounterObject>;
    fn destruct(&self) {
        encounter_object_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
    fn get_object(&self) -> ObjectId {
        self.encounter_object_base().object.get()
    }
    fn npc(&self) -> Rc<NpcShip> {
        self.encounter_object_base()
            .npc
            .borrow()
            .clone()
            .expect("The encounter's object is no ship.")
    }
    fn set_npc(&self, value: Rc<NpcShip>) {
        *self.encounter_object_base().npc.borrow_mut() = Some(value);
    }
    fn copy_from(&self, other: &Rc<dyn EncounterObject>) {
        let base = self.encounter_object_base();
        let other = other.encounter_object_base();
        base.hostile.set(other.hostile.get());
        base.state.set(other.state.get());
        base.is_target.set(other.is_target.get());
        base.attitude.set(other.attitude.get());
        base.object.set(other.object.get());
        let npc = other.npc.borrow().clone();
        *base.npc.borrow_mut() = npc;
        let parts = other.parts.borrow().clone();
        EncounterObjectBase::copy_parts(&mut base.parts.borrow_mut(), &parts);
    }
}

impl dyn EncounterObject {
    pub fn downcast<T: EncounterObject>(self: &Rc<Self>) -> Option<Rc<T>> {
        (self.clone() as Rc<dyn Any>).downcast::<T>().ok()
    }
    pub fn cast<T: EncounterObject>(self: &Rc<Self>) -> Rc<T> {
        self.downcast::<T>().expect("Specified cast is not valid.")
    }
}

pub fn encounter_object_destruct<This: EncounterObject + ?Sized>(_this: &This) {}
