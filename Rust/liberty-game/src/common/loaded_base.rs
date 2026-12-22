use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CacheString;
use crate::common::IdString;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::UniverseBase;
use crate::common::UniverseBaseBase;
use crate::common::VisitState;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LoadedBase {
    pub this: Weak<Self>,
    pub base: UniverseBaseBase,
    pub id: Cell<IdString>,
    pub nickname: RefCell<CacheString>,
    pub ids_name: Cell<StringId>,
    pub file: RefCell<CacheString>,
    pub system: Cell<IdString>,
    pub base_run_by: RefCell<String>,
    pub space_object: Cell<ObjectId>,
    pub visit: Cell<VisitState>,
    pub small_ship1: Cell<ArchetypeId>,
    pub small_ship2: Cell<ArchetypeId>,
    pub small_ship3: Cell<ArchetypeId>,
    pub medium_ship1: Cell<ArchetypeId>,
    pub medium_ship2: Cell<ArchetypeId>,
    pub medium_ship3: Cell<ArchetypeId>,
    pub large_ship1: Cell<ArchetypeId>,
    pub large_ship2: Cell<ArchetypeId>,
    pub large_ship3: Cell<ArchetypeId>,
    pub terrain_tiny: Cell<ArchetypeId>,
    pub terrain_small: Cell<ArchetypeId>,
    pub terrain_medium: Cell<ArchetypeId>,
    pub terrain_large: Cell<ArchetypeId>,
    pub terrain_dynamic1: Cell<ArchetypeId>,
    pub terrain_dynamic2: Cell<ArchetypeId>,
    pub autosave_forbidden: Cell<bool>,
}

impl LoadedBase {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UniverseBaseBase::new(),
            id: Cell::new(IdString::default()),
            nickname: RefCell::new(CacheString::default()),
            ids_name: Cell::new(StringId::None),
            file: RefCell::new(CacheString::default()),
            system: Cell::new(IdString::default()),
            base_run_by: RefCell::new(String::new()),
            space_object: Cell::new(ObjectId::none()),
            visit: Cell::new(VisitState::default()),
            small_ship1: Cell::new(ArchetypeId::none()),
            small_ship2: Cell::new(ArchetypeId::none()),
            small_ship3: Cell::new(ArchetypeId::none()),
            medium_ship1: Cell::new(ArchetypeId::none()),
            medium_ship2: Cell::new(ArchetypeId::none()),
            medium_ship3: Cell::new(ArchetypeId::none()),
            large_ship1: Cell::new(ArchetypeId::none()),
            large_ship2: Cell::new(ArchetypeId::none()),
            large_ship3: Cell::new(ArchetypeId::none()),
            terrain_tiny: Cell::new(ArchetypeId::none()),
            terrain_small: Cell::new(ArchetypeId::none()),
            terrain_medium: Cell::new(ArchetypeId::none()),
            terrain_large: Cell::new(ArchetypeId::none()),
            terrain_dynamic1: Cell::new(ArchetypeId::none()),
            terrain_dynamic2: Cell::new(ArchetypeId::none()),
            autosave_forbidden: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl UniverseBase for LoadedBase {
    fn universe_base_base(&self) -> &UniverseBaseBase {
        &self.base
    }
    fn universe_base_rc(&self) -> Rc<dyn UniverseBase> {
        self.rc()
    }
    fn get_id(&self) -> BaseId {
        BaseId::new(self.id.get().id)
    }
    fn get_nickname(&self) -> Option<String> {
        Some(self.nickname.borrow().value())
    }
    fn get_name(&self) -> StringId {
        self.ids_name.get()
    }
    fn get_file(&self) -> String {
        self.file.borrow().value()
    }
    fn get_system(&self) -> SystemId {
        SystemId::new(self.system.get().id)
    }
    fn get_base_run_by(&self) -> String {
        self.base_run_by.borrow().clone()
    }
    fn get_small_ship1(&self) -> ArchetypeId {
        self.small_ship1.get()
    }
    fn get_small_ship2(&self) -> ArchetypeId {
        self.small_ship2.get()
    }
    fn get_small_ship3(&self) -> ArchetypeId {
        self.small_ship3.get()
    }
    fn get_medium_ship1(&self) -> ArchetypeId {
        self.medium_ship1.get()
    }
    fn get_medium_ship2(&self) -> ArchetypeId {
        self.medium_ship2.get()
    }
    fn get_medium_ship3(&self) -> ArchetypeId {
        self.medium_ship3.get()
    }
    fn get_large_ship1(&self) -> ArchetypeId {
        self.large_ship1.get()
    }
    fn get_large_ship2(&self) -> ArchetypeId {
        self.large_ship2.get()
    }
    fn get_large_ship3(&self) -> ArchetypeId {
        self.large_ship3.get()
    }
    fn get_terrain_tiny(&self) -> ArchetypeId {
        self.terrain_tiny.get()
    }
    fn get_terrain_small(&self) -> ArchetypeId {
        self.terrain_small.get()
    }
    fn get_terrain_medium(&self) -> ArchetypeId {
        self.terrain_medium.get()
    }
    fn get_terrain_large(&self) -> ArchetypeId {
        self.terrain_large.get()
    }
    fn get_terrain_dynamic1(&self) -> ArchetypeId {
        self.terrain_dynamic1.get()
    }
    fn get_terrain_dynamic2(&self) -> ArchetypeId {
        self.terrain_dynamic2.get()
    }
    fn is_autosave_forbidden(&self) -> bool {
        self.autosave_forbidden.get()
    }
    fn set_system(&self, system: SystemId) {
        let mut id = self.system.get();
        id.id = system.value;
        self.system.set(id);
    }
    fn get_space_object(&self) -> ObjectId {
        self.space_object.get()
    }
    fn get_visit(&self) -> VisitState {
        self.visit.get()
    }
    fn set_space_object(&self, object: ObjectId) {
        self.space_object.set(object);
    }
    fn set_visit(&self, visit: VisitState) {
        self.visit.set(visit);
    }
}
