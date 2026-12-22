use crate::common::ArchetypeId;
use crate::content::DirectiveList;
use crate::content::Formation;
use crate::content::NpcObjectInfo;
use crate::content::NpcObjectInfoBase;
use crate::content::VectorSet;
use crate::content::npc_object_info_destruct;
use crate::server::ShipAiDirectivePriority;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct NpcDirectivesInfoBase {
    pub base: NpcObjectInfoBase,
    pub formation: RefCell<Option<Rc<Formation>>>,
    pub formation_position: Cell<u32>,
    pub leader: Cell<i32>,
    pub members: Rc<VectorSet<u32>>,
    pub directives: Rc<DirectiveList>,
    pub controller: Cell<u32>,
    pub priority: Cell<ShipAiDirectivePriority>,
    pub ship_archetype: Cell<ArchetypeId>,
}

impl NpcDirectivesInfoBase {
    pub fn new() -> Self {
        Self {
            base: NpcObjectInfoBase::new(),
            formation: RefCell::new(None),
            formation_position: Cell::new(-1i32 as u32),
            leader: Cell::new(-1),
            members: VectorSet::new(),
            directives: DirectiveList::new(),
            controller: Cell::new(0),
            priority: Cell::new(ShipAiDirectivePriority::HoldFire),
            ship_archetype: Cell::new(ArchetypeId::none()),
        }
    }
}

impl Default for NpcDirectivesInfoBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait NpcDirectivesInfo: NpcObjectInfo {
    fn npc_directives_info_base(&self) -> &NpcDirectivesInfoBase;
    fn npc_directives_info_rc(&self) -> Rc<dyn NpcDirectivesInfo>;
    fn get_formation(&self) -> Option<Rc<Formation>> {
        self.npc_directives_info_base().formation.borrow().clone()
    }
    fn get_formation_position(&self) -> u32 {
        self.npc_directives_info_base().formation_position.get()
    }
    fn get_leader_id(&self) -> i32 {
        self.npc_directives_info_base().leader.get()
    }
    fn get_priority(&self) -> ShipAiDirectivePriority {
        self.npc_directives_info_base().priority.get()
    }
    fn get_ship_archetype(&self) -> ArchetypeId {
        self.npc_directives_info_base().ship_archetype.get()
    }
}

pub fn npc_directives_info_destruct<This: NpcDirectivesInfo + ?Sized>(this: &This) {
    this.npc_directives_info_base()
        .directives
        .base
        .borrow_mut()
        .clear();
    npc_object_info_destruct(this);
}
