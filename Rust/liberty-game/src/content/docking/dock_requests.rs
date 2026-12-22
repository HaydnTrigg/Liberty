use crate::LinkedListNode;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::content::ContentModule;
use crate::content::DockActivation;
use crate::content::DockReservation;
use crate::content::GameSupport;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::ObjectIds;
use crate::content::comms::GcsDockEvent;
use crate::content::comms::GcsEvent;
use crate::content::docking::DockPoints;
use crate::content::docking::WingDocking;
use crate::content::messages::JumpgateActivatedMessage;
use crate::content::space::NpcGroups;
use crate::content::space::ShipQueue;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::Controllers;
use crate::server::DockHostResponse;
use crate::server::ShipAi;
use crate::server::ShipAiCancelDirective;
use crate::server::ShipAiDockDirective;
use crate::server::ShipAiOperation;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsTerminalInfo;
use std::rc::Rc;
use std::rc::Weak;

pub struct DockRequests;

impl DockRequests {
    pub fn update_dock_activations() {
        let module = ContentModule::current();
        let mut opened: Vec<ObjectId> = Vec::new();
        let pending_activations = module.pending_dock_activations.borrow().clone();
        for pending in &pending_activations {
            let current = module
                .dock_activations
                .borrow()
                .iter()
                .find(|activation| {
                    activation.object.get() == pending.object.get()
                        && activation.dock_point_index.get() == pending.dock_point_index.get()
                })
                .cloned();

            if let Some(current) = current {
                if current.active.get() != pending.active.get()
                    && SpaceObjects::activate_dock_point(
                        pending.object.get(),
                        pending.active.get(),
                        pending.dock_point_index.get(),
                    )
                {
                    current.active.set(pending.active.get());
                    if pending.active.get() {
                        opened.push(pending.object.get());
                    }
                }
            } else if SpaceObjects::activate_dock_point(
                pending.object.get(),
                pending.active.get(),
                pending.dock_point_index.get(),
            ) {
                module
                    .dock_activations
                    .borrow_mut()
                    .push(DockActivation::duplicate(pending));
                if pending.active.get() {
                    opened.push(pending.object.get());
                }
            }
        }
        module.pending_dock_activations.borrow_mut().clear();

        for object_id in &opened {
            let message = Rc::new_cyclic(|this| JumpgateActivatedMessage {
                this: this.clone(),
                base: ControllerMessageBase::new(),
                gate: *object_id,
            });
            Controllers::send_message(ObjectIds::ALL, &(message as Rc<dyn ControllerMessage>));
        }
    }
    pub fn set_dock_activation(object_id: ObjectId, index: i32, active: bool) {
        let module = ContentModule::current();
        for pending in module.pending_dock_activations.borrow().iter() {
            if pending.object.get() == object_id && pending.dock_point_index.get() == index {
                if !pending.active.get() {
                    pending.active.set(active);
                }
                return;
            }
        }

        let activation = DockActivation::new();
        activation.object.set(object_id);
        activation.dock_point_index.set(index);
        activation.active.set(active);
        module
            .pending_dock_activations
            .borrow_mut()
            .push(activation);
    }
    pub fn update_dock_reservations() {
        let module = ContentModule::current();
        let mut orders: Vec<Rc<DockRequestsExpiredReservationOrder>> = Vec::new();
        let mut node = module.dock_requests.first();
        while let Some(current) = node {
            let reservation = current.value();
            if !reservation.scripted.get()
                && !reservation.at_point.get()
                && GameSupport::get_time_difference(
                    GameSupport::get_game_time(),
                    reservation.creation_time,
                ) > 90.0
            {
                let npc =
                    SystemInfo::require(reservation.system.get()).find_ship(reservation.ship.get());
                match npc {
                    None => orders.push(DockRequestsExpiredReservationOrder::new_order(
                        None,
                        reservation.ship.get(),
                        reservation.target.get(),
                        false,
                    )),
                    Some(npc) => {
                        if !NpcDirectivesBase::is_follower(&npc) {
                            orders.push(DockRequestsExpiredReservationOrder::new_order(
                                Some(npc),
                                reservation.ship.get(),
                                reservation.target.get(),
                                true,
                            ));
                        }
                    }
                }
                node = current.next();
            } else if DockPoints::is_in_dock_range(
                reservation.system.get(),
                reservation.ship.get(),
                reservation.target.get(),
                reservation.dock_point_index.get(),
            ) {
                DockRequests::set_dock_activation(
                    reservation.target.get(),
                    reservation.dock_point_index.get(),
                    true,
                );
                node = current.next();
            } else if reservation.at_point.get() {
                node = DockRequests::release_dock_reservation(&current);
            } else {
                DockRequests::set_dock_activation(
                    reservation.target.get(),
                    reservation.dock_point_index.get(),
                    false,
                );
                node = current.next();
            }
        }

        for order in &orders {
            if let Some(npc) = &order.npc {
                let cancel = ShipAiCancelDirective::new();
                ShipAi::submit_directive(npc.get_id(), &(cancel as Rc<dyn ShipAiOperation>));
                if order.dock_again {
                    let dock = ShipAiDockDirective::new();
                    dock.target.set(order.target);
                    ShipAi::submit_directive(npc.get_id(), &(dock as Rc<dyn ShipAiOperation>));
                }
            } else {
                DockRequests::cancel_dock(order.ship, false);
            }
        }
    }
    pub fn request_dock(
        system: SystemId,
        ship: ObjectId,
        target: ObjectId,
        index: &mut i32,
        scripted: bool,
    ) -> DockHostResponse {
        let info = SystemInfo::get(system);
        let npc = info.and_then(|info| info.find_ship(ship));
        let Some(npc) = npc else {
            return DockHostResponse::Dock;
        };

        let position = npc.get_position();
        let reputation = npc.required_reputation().get_reputation();
        let classes = DockPoints::get_class_set(&npc);
        let result =
            DockPoints::check_dock(&classes, reputation, ship, Some(position), target, index);
        if result == DockHostResponse::ProceedDock {
            ContentModule::current().dock_requests.add_last(
                DockReservation::new_system_id_object_id_object_id_i32_bool(
                    system,
                    npc.controlled_object_base().id.get(),
                    target,
                    *index,
                    scripted,
                ),
            );
        }
        result
    }
    pub fn cancel_dock(ship: ObjectId, whole_wing: bool) {
        let module = ContentModule::current();
        let mut system: Option<Rc<SystemInfo>> = None;

        let mut waiting = ShipQueue::find_dock_entry(&module.dock_queue, ship);
        while let Some(current) = waiting {
            let next = current.next();
            let value = current.value();
            if value.ship.get() == ship {
                if system.is_none() {
                    system = Some(SystemInfo::require(value.system.get()));
                }
                WingDocking::set_wing_lights(
                    value.ship.get(),
                    false,
                    system.as_ref().expect("system"),
                );
                module.dock_queue.remove_node(&current);
            }
            waiting = next;
        }

        let mut reservation = ShipQueue::find_dock_entry(&module.dock_requests, ship);
        if let Some(first) = &reservation {
            SpaceObjects::dock(ship, first.value().target.get(), -1, DockHostResponse::Dock);
            while let Some(current) = reservation {
                let value = current.value();
                if value.ship.get() == ship {
                    if system.is_none() {
                        system = SystemInfo::get(value.system.get());
                    }
                    reservation = DockRequests::release_dock_reservation(&current);
                } else {
                    reservation = current.next();
                }
            }
        }

        let npc = if whole_wing {
            system.as_ref().and_then(|system| system.find_ship(ship))
        } else {
            None
        };
        if let Some(npc) = npc {
            let wing = NpcGroups::collect_followers(npc.npc_directives_base().leader.get());
            for member in &wing {
                let id = member.get_id();
                if id != ship {
                    DockRequests::cancel_dock(id, false);
                }
            }
        }
    }
    pub fn release_dock_reservation(
        released: &Rc<LinkedListNode<Rc<DockReservation>>>,
    ) -> Option<Rc<LinkedListNode<Rc<DockReservation>>>> {
        let module = ContentModule::current();
        let released_value = released.value();
        let has_queued = module
            .queued_npc_ships
            .borrow()
            .get(&released_value.target.get())
            .is_some_and(|queued| queued.count() != 0);
        if !has_queued {
            DockRequests::set_dock_activation(
                released_value.target.get(),
                released_value.dock_point_index.get(),
                false,
            );
        }
        let next = released.next();
        module.dock_requests.remove_node(released);

        let mut waiting = module.dock_queue.first();
        while let Some(current) = waiting {
            let value = current.value();
            let mut index = -1;
            let mut result = DockHostResponse::Dock;
            let mut r#type = ObjectType::None;
            if SpaceObjects::get_type(value.target.get(), &mut r#type) {
                if r#type == ObjectType::DockingRing {
                    index = if value.at_point.get() { 1 } else { 0 };
                }
                result = DockRequests::request_dock(
                    value.system.get(),
                    value.ship.get(),
                    value.target.get(),
                    &mut index,
                    value.scripted.get(),
                );
            }

            match result {
                DockHostResponse::ProceedDock => {
                    let system = SystemInfo::get(value.system.get());
                    let event = GcsDockEvent::new(system.as_ref());
                    if index != -1 {
                        let terminal = SpaceObjectsTerminalInfo::new();
                        SpaceObjects::get_terminal_info(value.target.get(), index, &terminal);
                        event.dock_type.set(terminal.r#type.get());
                    } else {
                        let classes = DockPoints::get_class_set(
                            &SystemInfo::require(value.system.get()).require_ship(value.ship.get()),
                        );
                        event
                            .dock_type
                            .set(DockPoints::get_dock_type(value.target.get(), &classes));
                    }
                    event.base.sender.set(value.target.get());
                    event.base.receiver.set(value.ship.get());
                    event.dock_index.set(index);
                    event.response.set(DockHostResponse::ProceedDock);
                    event.cleared.set(true);
                    module.gcs_manager.handle(&(event as Rc<dyn GcsEvent>));

                    let mut target_type = ObjectType::None;
                    SpaceObjects::get_type(value.target.get(), &mut target_type);
                    SpaceObjects::dock(
                        value.ship.get(),
                        value.target.get(),
                        index,
                        DockHostResponse::ProceedDock,
                    );
                    if !target_type.is_gate() {
                        WingDocking::dock_followers(
                            value.system.get(),
                            value.ship.get(),
                            false,
                            true,
                        );
                    } else {
                        WingDocking::dock_followers_at_once(
                            value.system.get(),
                            value.ship.get(),
                            value.target.get(),
                            index,
                        );
                    }
                    waiting = DockRequests::remove_waiting(&current);
                }
                DockHostResponse::Hostile
                | DockHostResponse::AccessDenied
                | DockHostResponse::DockDenied
                | DockHostResponse::Dock => {
                    SpaceObjects::dock(value.ship.get(), value.target.get(), -1, result);
                    waiting = DockRequests::remove_waiting(&current);
                }
                DockHostResponse::DockInUse => {
                    waiting = current.next();
                }
                _ => {
                    waiting = Some(current);
                }
            }
        }
        next
    }
    fn remove_waiting(
        waiting: &Rc<LinkedListNode<Rc<DockReservation>>>,
    ) -> Option<Rc<LinkedListNode<Rc<DockReservation>>>> {
        let next = waiting.next();
        ContentModule::current().dock_queue.remove_node(waiting);
        next
    }
    pub fn find_dock_reservation(ship: ObjectId, target: &mut ObjectId, index: &mut u32) -> bool {
        for reservation in ContentModule::current().dock_requests.values() {
            if reservation.ship.get() == ship {
                *index = reservation.dock_point_index.get() as u32;
                *target = reservation.target.get();
                return true;
            }
        }
        false
    }
    pub fn find_dock_reservation_terminal_type(
        ship: ObjectId,
        target: &mut ObjectId,
        index: &mut u32,
        terminal_type: &mut TerminalType,
    ) -> bool {
        if !DockRequests::find_dock_reservation(ship, target, index) {
            return false;
        }

        let info = SpaceObjectsTerminalInfo::new();
        SpaceObjects::get_terminal_info(*target, *index as i32, &info);
        *terminal_type = info.r#type.get();
        true
    }
}

#[derive(Default)]
pub struct DockRequestsExpiredReservationOrder {
    pub this: Weak<Self>,
    pub npc: Option<Rc<dyn NpcDirectives>>,
    pub ship: ObjectId,
    pub target: ObjectId,
    pub dock_again: bool,
}

impl DockRequestsExpiredReservationOrder {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            npc: Default::default(),
            ship: Default::default(),
            target: Default::default(),
            dock_again: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn new_order(
        npc: Option<Rc<dyn NpcDirectives>>,
        ship: ObjectId,
        target: ObjectId,
        dock_again: bool,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            npc,
            ship,
            target,
            dock_again,
        })
    }
}
