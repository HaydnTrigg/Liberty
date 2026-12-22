use crate::common::ArchetypeId;
use crate::common::ObjectId;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::ControlledObjectBase;
use crate::content::DirectiveList;
use crate::content::Formation;
use crate::content::NpcDirectivesInfo;
use crate::content::NpcObjectInfo;
use crate::content::ShipClasses;
use crate::content::controlled_object_destruct;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcDockDirective;
use crate::content::docking::DockRequests;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use crate::server::GameApi;
use crate::server::ShipAi;
use crate::server::ShipAiCancelDirective;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiIDirectiveCallback;
use crate::server::ShipAiOperation;
use crate::server::ShipAiOperationResult;
use crate::server::space::SpaceObjects;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct NpcDirectivesBase {
    pub base: ControlledObjectBase,
    pub in_combat: Cell<bool>,
    pub being_scanned: Cell<bool>,
    pub lane_entry_ring: Cell<ObjectId>,
    pub lane_end_ring: Cell<ObjectId>,
    pub members: RefCell<Vec<u32>>,
    pub ship_archetype: ArchetypeId,
    pub threats: RefCell<Vec<(ObjectId, f32)>>,
    pub formation_position: Cell<u32>,
    pub formation: RefCell<Option<Rc<Formation>>>,
    pub leader: Cell<i32>,
    pub directives: Rc<DirectiveList>,
    pub current_index: Cell<i32>,
    pub priority: Cell<ShipAiDirectivePriority>,
    pub current: RefCell<Option<Rc<dyn NpcDirective>>>,
    pub controller: u32,
}

impl NpcDirectivesBase {
    pub fn new(info: &Rc<dyn NpcDirectivesInfo>) -> Self {
        let base = ControlledObjectBase::new(&(info.clone() as Rc<dyn NpcObjectInfo>));
        let info_base = info.npc_directives_info_base();
        Self {
            base,
            in_combat: Cell::new(false),
            being_scanned: Cell::new(false),
            lane_entry_ring: Cell::new(ObjectId::default()),
            lane_end_ring: Cell::new(ObjectId::default()),
            members: RefCell::new(info_base.members.base.borrow().clone()),
            ship_archetype: info.get_ship_archetype(),
            threats: RefCell::new(Vec::new()),
            formation_position: Cell::new(info.get_formation_position()),
            formation: RefCell::new(info.get_formation()),
            leader: Cell::new(info.get_leader_id()),
            directives: DirectiveList::new(),
            current_index: Cell::new(-1),
            priority: Cell::new(info.get_priority()),
            current: RefCell::new(None),
            controller: info_base.controller.get(),
        }
    }
    pub fn is_follower(npc: &Rc<dyn NpcDirectives>) -> bool {
        let base = npc.npc_directives_base();
        base.formation_position.get() != 0 && base.leader.get() != -1
    }
}

pub trait NpcDirectives: ControlledObject + ShipAiIDirectiveCallback {
    fn npc_directives_base(&self) -> &NpcDirectivesBase;
    fn npc_directives_rc(&self) -> Rc<dyn NpcDirectives>;
    fn is_npc_ship(&self) -> bool {
        npc_directives_is_npc_ship(self)
    }
    fn is_in_combat(&self) -> bool {
        npc_directives_is_in_combat(self)
    }
    fn reset_directives(&self) {
        let base = self.npc_directives_base();
        base.directives.base.borrow_mut().clear();
        base.current_index.set(-1);
    }
    fn get_directives(&self) -> Rc<DirectiveList> {
        DirectiveList::duplicate(&self.npc_directives_base().directives)
    }
    fn get_formation_position(&self) -> i32 {
        self.npc_directives_base().formation_position.get() as i32
    }
    fn get_leader_id(&self) -> i32 {
        self.npc_directives_base().leader.get()
    }
    fn required_formation(&self) -> Rc<Formation> {
        self.npc_directives_base()
            .formation
            .borrow()
            .clone()
            .expect("The ship is in no formation.")
    }
    fn get_cargo_hold_size(&self) -> u32 {
        let mut size = 0;
        GameApi::get_cargo_hold_size(self.npc_directives_base().ship_archetype, &mut size);
        size
    }
    fn get_cargo_occupied(&self) -> u32 {
        let mut occupied = 0;
        SpaceObjects::get_cargo_space_occupied(self.get_id(), &mut occupied);
        occupied
    }
    fn add_threat(&self, ship: ObjectId, value: f32) {
        if !ship.is_valid() {
            return;
        }

        let mut threats = self.npc_directives_base().threats.borrow_mut();
        for index in 0..threats.len() {
            if threats[index].0 == ship {
                threats[index] = (ship, threats[index].1 + value);
                return;
            }
        }
        threats.push((ship, value));
    }
    fn get_top_threats(&self, player: &mut ObjectId, any: &mut ObjectId) {
        let mut best_any = (ObjectId::none(), 0.0f32);
        let mut best_player = (ObjectId::none(), 0.0f32);

        let threats = self.npc_directives_base().threats.borrow().clone();
        for threat in threats {
            if ContentPlayer::find_by_ship(threat.0).is_some() && threat.1 >= best_player.1 {
                best_player = threat;
            }
            if threat.1 >= best_any.1 {
                best_any = threat;
            }
        }

        *player = best_player.0;
        *any = best_any.0;
    }
    fn is_member(&self, id: u32) -> bool {
        self.npc_directives_base().members.borrow().contains(&id)
    }
    fn is_class_member(&self, archetype: u32) -> bool {
        let Some(ship_class) = ShipClasses::find(archetype) else {
            return false;
        };

        let members = ship_class.base.borrow().clone();
        for member in members {
            if self.is_member(member) {
                return true;
            }
        }
        false
    }
    fn get_leader(&self) -> Rc<dyn NpcDirectives> {
        let base = self.npc_directives_base();
        if base.formation_position.get() != 0 && base.leader.get() != -1 {
            return NpcGroups::collect_followers(base.leader.get())[0].clone();
        }
        self.npc_directives_rc()
    }
    fn set_leader(&self, leader: i32, formation_position: u32, formation: Option<Rc<Formation>>) {
        let base = self.npc_directives_base();
        base.leader.set(leader);
        base.formation_position.set(formation_position);
        *base.formation.borrow_mut() = formation;
    }
    fn set_lane_rings(&self, entry_ring: ObjectId, end_ring: ObjectId) {
        let base = self.npc_directives_base();
        base.lane_entry_ring.set(entry_ring);
        base.lane_end_ring.set(end_ring);
    }
    fn in_trade_lane(&self) -> bool {
        self.npc_directives_base().lane_entry_ring.get() != ObjectId::none()
    }
    fn get_lane_rings(&self, entry_ring: &mut ObjectId, end_ring: &mut ObjectId) {
        let base = self.npc_directives_base();
        *entry_ring = base.lane_entry_ring.get();
        *end_ring = base.lane_end_ring.get();
    }
    fn cancel_directives(&self) {
        let operation: Rc<dyn ShipAiOperation> = ShipAiCancelDirective::new();
        ShipAi::submit_directive(self.get_id(), &operation);
        self.reset_directives();
    }
    fn add_directive(&self, directive: &Rc<dyn NpcDirective>) {
        self.npc_directives_base()
            .directives
            .base
            .borrow_mut()
            .push(directive.clone());
    }
    fn set_directives(&self, list: &Rc<DirectiveList>, priority: ShipAiDirectivePriority) {
        let base = self.npc_directives_base();
        base.priority.set(priority);
        self.cancel_directives();
        base.directives.copy_from(list);
        base.current_index.set(-1);
        self.next_directive();
    }
    fn copy_directives(&self, other: &Rc<dyn NpcDirectives>) {
        let base = self.npc_directives_base();
        self.cancel_directives();
        base.directives
            .copy_from(&other.npc_directives_base().directives);

        let first = base.directives.base.borrow().first().cloned();
        if let Some(first) = first
            && first.get_directive_type() == NpcDirectiveType::Dock
            && let Ok(dock) = (first as Rc<dyn Any>).downcast::<NpcDockDirective>()
        {
            let mut index = 0u32;
            let mut target = dock.operation.target.get();
            let found = DockRequests::find_dock_reservation(self.get_id(), &mut target, &mut index);
            dock.operation.target.set(target);
            if found {
                dock.operation.use_index.set(true);
                dock.operation.index.set(index as i32);
            }
        }

        base.current_index.set(-1);
        self.next_directive();
    }
    fn next_directive(&self) {
        let base = self.npc_directives_base();
        let mut directive: Option<Rc<dyn NpcDirective>> = None;

        if base.current_index.get() != -1 {
            let mut directives = base.directives.base.borrow_mut();
            directives.remove(base.current_index.get() as usize);
            if base.current_index.get() == directives.len() as i32 {
                base.current_index.set(-1);
            } else {
                directive = Some(directives[base.current_index.get() as usize].clone());
            }
        } else {
            let directives = base.directives.base.borrow();
            if !directives.is_empty() {
                base.current_index.set(0);
                directive = Some(directives[0].clone());
            }
        }

        if let Some(directive) = directive {
            *base.current.borrow_mut() = Some(directive.clone());
            if !directive.execute(&self.npc_directives_rc()) {
                self.next_directive();
            }
        }
    }
    fn restart_directives(&self) {
        self.npc_directives_base().current_index.set(-1);
        self.next_directive();
    }
    fn directives_done(&self) -> bool {
        self.npc_directives_base()
            .directives
            .base
            .borrow()
            .is_empty()
    }
    fn get_current(&self) -> Option<Rc<dyn NpcDirective>> {
        npc_directives_get_current(self)
    }
    fn required_current(&self) -> Rc<dyn NpcDirective> {
        self.get_current()
            .expect("The ship has started no directive.")
    }
    fn submit_directive(&self, operation: &Rc<dyn ShipAiOperation>) -> bool {
        ShipAi::submit_directive(self.get_id(), operation) == ShipAiOperationResult::Accepted
    }
    fn get_priority(&self) -> ShipAiDirectivePriority {
        self.npc_directives_base().priority.get()
    }
    fn set_priority(&self, priority: ShipAiDirectivePriority) {
        self.npc_directives_base().priority.set(priority);
        ShipAi::set_directive_priority(self.get_id(), priority);
    }
    fn is_space_pop(&self) -> bool {
        self.npc_directives_base().controller == ContentModule::current().space_pop_controller.get()
    }
}

pub fn npc_directives_is_npc_ship<This: NpcDirectives + ?Sized>(_this: &This) -> bool {
    false
}

pub fn npc_directives_is_in_combat<This: NpcDirectives + ?Sized>(this: &This) -> bool {
    this.npc_directives_base().in_combat.get()
}

pub fn npc_directives_destruct<This: NpcDirectives + ?Sized>(this: &This) {
    this.npc_directives_base()
        .directives
        .base
        .borrow_mut()
        .clear();
    controlled_object_destruct(this);
}

pub fn npc_directives_directive_event<This: NpcDirectives + ?Sized>(this: &This) {
    if !this
        .npc_directives_base()
        .directives
        .base
        .borrow()
        .is_empty()
    {
        this.next_directive();
    }
}

pub fn npc_directives_get_current<This: NpcDirectives + ?Sized>(
    this: &This,
) -> Option<Rc<dyn NpcDirective>> {
    this.npc_directives_base().current.borrow().clone()
}
