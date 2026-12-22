use std::cell::{Cell, Ref, RefCell, RefMut};
use std::rc::Rc;

use super::component_slot::SlotValues;
use super::{
    ArchetypeJoint, ArchetypePart, ComponentSlot, HardpointInfo, Hardpoints, PartName, SceneEngine,
};

pub type EngineArchetypeRef = Rc<EngineArchetype>;

pub struct EngineArchetype {
    slots: RefCell<SlotValues>,
    id: i32,
    name: String,
    crc: u32,
    references: Cell<i32>,
    is_freed: Cell<bool>,
    parts: RefCell<Vec<Rc<ArchetypePart>>>,
    joints: RefCell<Vec<Rc<ArchetypeJoint>>>,
}

impl EngineArchetype {
    pub(crate) fn new(id: i32, name: &PartName) -> EngineArchetype {
        EngineArchetype {
            slots: RefCell::new(Vec::new()),
            id,
            name: name.safe_name().to_string(),
            crc: name.crc,
            references: Cell::new(0),
            is_freed: Cell::new(false),
            parts: RefCell::new(Vec::new()),
            joints: RefCell::new(Vec::new()),
        }
    }

    pub fn id(&self) -> i32 {
        self.id
    }

    pub fn name(&self) -> &str {
        &self.name
    }

    pub fn crc(&self) -> u32 {
        self.crc
    }

    pub fn references(&self) -> i32 {
        self.references.get()
    }

    pub fn is_freed(&self) -> bool {
        self.is_freed.get()
    }

    pub(crate) fn set_is_freed(&self, value: bool) {
        self.is_freed.set(value);
    }

    pub fn parts(&self) -> Ref<'_, Vec<Rc<ArchetypePart>>> {
        self.parts.borrow()
    }

    pub fn parts_mut(&self) -> RefMut<'_, Vec<Rc<ArchetypePart>>> {
        self.parts.borrow_mut()
    }

    pub fn joints(&self) -> Ref<'_, Vec<Rc<ArchetypeJoint>>> {
        self.joints.borrow()
    }

    pub fn joints_mut(&self) -> RefMut<'_, Vec<Rc<ArchetypeJoint>>> {
        self.joints.borrow_mut()
    }

    pub fn is_compound(&self) -> bool {
        !self.parts.borrow().is_empty()
    }

    pub fn hardpoint_names(&self) -> Vec<String> {
        Hardpoints::names_of(self)
    }

    pub fn try_get_hardpoint(&self, name: &PartName) -> Option<HardpointInfo> {
        Hardpoints::try_get(self, name)
    }

    pub fn try_get<T: Clone + 'static>(&self, slot: &ComponentSlot<T>) -> Option<T> {
        slot.try_get(&self.slots.borrow())
    }

    pub fn set<T: Clone + 'static>(&self, slot: &ComponentSlot<T>, value: T) {
        slot.set(&mut self.slots.borrow_mut(), value);
    }

    pub fn clear<T>(&self, slot: &ComponentSlot<T>) {
        slot.clear(&mut self.slots.borrow_mut());
    }

    pub(crate) fn add_reference(&self) {
        if self.is_freed.get() {
            return;
        }

        self.references.set(self.references.get().wrapping_add(1));

        let parts = self.parts.borrow().clone();
        for part in &parts {
            part.archetype().add_reference();
        }
    }

    pub(crate) fn release_reference(&self, engine: &SceneEngine) -> i32 {
        self.references.set(self.references.get().wrapping_sub(1));
        let parts = self.parts.borrow().clone();
        for part in &parts {
            engine.release_archetype(part.archetype());
        }
        self.references.get()
    }

    pub fn get_part(&self, name: &PartName) -> Option<Rc<ArchetypePart>> {
        self.parts
            .borrow()
            .iter()
            .find(|part| part.crc() == name.crc)
            .cloned()
    }

    pub fn get_part_name(&self, archetype: &EngineArchetype) -> Option<String> {
        self.parts
            .borrow()
            .iter()
            .find(|part| std::ptr::eq(Rc::as_ptr(part.archetype()), archetype))
            .map(|part| part.name().to_string())
    }
}
