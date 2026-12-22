use crate::common::IdString;
use crate::content::NpcShipArchetype;
use crate::content::VectorSet;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct FormationShip {
    pub this: Weak<Self>,
    pub classes: Rc<VectorSet<u32>>,
    pub npc_ship_archetype: Cell<IdString>,
    pub archetype: RefCell<Option<Rc<NpcShipArchetype>>>,
    pub pilot: Cell<IdString>,
    pub min_count: Cell<i32>,
    pub max_count: Cell<i32>,
    pub make_class: Rc<VectorSet<u32>>,
    pub difficulty: Cell<i32>,
}

impl FormationShip {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            classes: VectorSet::new(),
            npc_ship_archetype: Cell::new(IdString::new()),
            archetype: RefCell::new(None),
            pilot: Cell::new(IdString::new()),
            min_count: Cell::new(1),
            max_count: Cell::new(1),
            make_class: VectorSet::new(),
            difficulty: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<FormationShip> {
        let copy = FormationShip::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<FormationShip>) {
        Self::copy_set(&self.classes, &other.classes);
        self.npc_ship_archetype.set(other.npc_ship_archetype.get());
        let archetype = other.archetype.borrow().clone();
        *self.archetype.borrow_mut() = archetype;
        self.pilot.set(other.pilot.get());
        self.min_count.set(other.min_count.get());
        self.max_count.set(other.max_count.get());
        Self::copy_set(&self.make_class, &other.make_class);
        self.difficulty.set(other.difficulty.get());
    }
    fn copy_set(target: &Rc<VectorSet<u32>>, source: &Rc<VectorSet<u32>>) {
        target.base.borrow_mut().clear();
        if !Rc::ptr_eq(target, source) {
            let values = source.base.borrow().clone();
            target.base.borrow_mut().extend(values);
        }
    }
}
