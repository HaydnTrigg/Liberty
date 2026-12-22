use crate::GameRandom;
use crate::LinkedList;
use crate::LinkedListNode;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::TerminalType;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::DockReservation;
use crate::content::NpcObjectInfo;
use crate::content::NpcShip;
use crate::content::NpcShipInfo;
use crate::content::NpcShipQueue;
use crate::content::ObjectIds;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsHandlerKind;
use crate::content::comms::GcsHandlers;
use crate::content::comms::GcsLaunchEvent;
use crate::content::comms::GcsPhantomHandler;
use crate::content::directives::NpcDelayDirective;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcLaunchDirective;
use crate::content::docking::DockPoints;
use crate::content::messages::NpcCreatedMessage;
use crate::content::space::SpaceSupport;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::DockHostResponse;
use crate::server::GameApi;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsTerminalInfo;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::rc::Rc;

pub struct ShipQueue;

fn with_waiting<R>(
    queue: ObjectId,
    f: impl FnOnce(&LinkedList<Rc<NpcShipInfo>>) -> R,
) -> Option<R> {
    ContentModule::current()
        .queued_npc_ships
        .borrow()
        .get(&queue)
        .map(f)
}

impl ShipQueue {
    pub fn find_dock_entry(
        reservations: &LinkedList<Rc<DockReservation>>,
        ship: ObjectId,
    ) -> Option<Rc<LinkedListNode<Rc<DockReservation>>>> {
        let mut node = reservations.first();
        while let Some(current) = node {
            if current.value().ship.get() == ship {
                return Some(current);
            }
            node = current.next();
        }
        None
    }
    pub fn queue_npc_ship(
        info: &Rc<NpcShipInfo>,
        queue_object: ObjectId,
    ) -> (bool, Option<Rc<NpcShip>>) {
        let module = ContentModule::current();
        if !module.queued_npc_ships.borrow().contains_key(&queue_object) {
            module
                .queued_npc_ships
                .borrow_mut()
                .insert(queue_object, LinkedList::new());
        }
        let copy = NpcShipInfo::duplicate(info);
        with_waiting(queue_object, |waiting| waiting.add_last(copy));
        let ship = Self::create_queued_ships();
        let queued = with_waiting(queue_object, |left| left.count() != 0).unwrap_or(false);
        (queued, ship)
    }
    fn drop_waiting(queue: ObjectId) {
        let dropped = with_waiting(queue, |waiting| waiting.values()).unwrap_or_default();
        for info in dropped {
            info.delete();
        }
        with_waiting(queue, |waiting| waiting.clear());
    }
    pub fn create_queued_ships() -> Option<Rc<NpcShip>> {
        let mut result: Option<Rc<NpcShip>> = None;
        let mut queue = NpcShipQueue::next_queue(None);
        while let Some(object_id) = queue {
            if !ContentModule::current()
                .queued_npc_ships
                .borrow()
                .contains_key(&object_id)
            {
                panic!(
                    "The given key '{}' was not present in the dictionary.",
                    object_id
                );
            }
            let mut node = with_waiting(object_id, |waiting| waiting.first()).flatten();
            while let Some(current) = node.clone() {
                let mut r#type = ObjectType::None;
                if !SpaceObjects::get_type(object_id, &mut r#type) {
                    Self::drop_waiting(object_id);
                    break;
                }
                let info = current.value();
                let mut index = info.dock_index.get();
                let terminal = SpaceObjectsTerminalInfo::new();
                let mut dock_position = Vector::default();
                let mut dock_orientation = Matrix3::default();
                if r#type.is_gate() {
                    if info.base.formation_position.get() == 0 || info.base.leader.get() == -1 {
                        Self::add_first_directive(&info, NpcDelayDirective::new).set_delay(2.0);
                    }
                } else if r#type.is_dockable() {
                    if r#type == ObjectType::DockingRing {
                        index = 1;
                    }
                    let reputation = info.base.base.reputation.required().get_reputation();
                    let dock = DockPoints::check_dock(
                        &info.base.members,
                        reputation,
                        ObjectId::none(),
                        None,
                        object_id,
                        &mut index,
                    );
                    if dock == DockHostResponse::Hostile || dock == DockHostResponse::DockDenied {
                        info.delete();
                        node = with_waiting(object_id, |waiting| {
                            Self::remove_queued(waiting, &current)
                        })
                        .flatten();
                        continue;
                    }
                    if dock == DockHostResponse::Dock
                        || (dock == DockHostResponse::DockInUse && info.despawn_time.get() >= 0.0)
                    {
                        Self::drop_waiting(object_id);
                        break;
                    }
                    if dock == DockHostResponse::DockInUse {
                        node = current.next();
                        continue;
                    }
                    if dock == DockHostResponse::ProceedDock {
                        SpaceObjects::get_terminal_info(object_id, index, &terminal);
                        let hardpoint = terminal.hardpoint.borrow().clone();
                        SpaceObjects::get_hardpoint_orientation(
                            object_id,
                            Some(&hardpoint),
                            &mut dock_position,
                            &mut dock_orientation,
                        );
                    }
                    Self::place_launched_ship(
                        &info,
                        r#type,
                        terminal.r#type.get(),
                        dock_position,
                        dock_orientation,
                    );
                    let terminal_type = terminal.r#type.get();
                    let moor = terminal_type != TerminalType::Unnamed
                        && terminal_type != TerminalType::MoorSmall
                        && terminal_type != TerminalType::MoorMedium
                        && terminal_type != TerminalType::MoorLarge;
                    if info.despawn_time.get() != -1.0 || moor {
                        Self::add_first_directive(&info, NpcLaunchDirective::new).set_target(
                            object_id,
                            index,
                            terminal.r#type.get(),
                        );
                    }
                }
                info.dock_index.set(index);
                info.spawn_object.set(object_id);
                let ship = NpcShip::new(&info);
                if info.despawn_time.get() >= 0.0 {
                    result = Some(ship.clone());
                }
                info.required_system().add_ship(&ship);
                let message: Rc<dyn ControllerMessage> = NpcCreatedMessage::new_ship(ship.clone());
                Controllers::send_message(ObjectIds::ALL, &message);
                if r#type.is_gate() {
                    SpaceObjects::jump_in(ship.get_id(), object_id);
                } else if r#type.is_dockable() {
                    let reservation = DockReservation::new();
                    reservation.system.set(info.required_system().get_id());
                    reservation.target.set(object_id);
                    reservation.dock_point_index.set(index);
                    reservation.ship.set(ship.controlled_object_base().id.get());
                    reservation.at_point.set(true);
                    ContentModule::current()
                        .dock_requests
                        .add_last(DockReservation::duplicate(&reservation));
                    if r#type == ObjectType::Station || r#type == ObjectType::Capital {
                        let handler = GcsHandlers::require(GcsHandlerKind::Phantom) as Rc<dyn Any>;
                        let phantom = handler
                            .downcast::<GcsPhantomHandler>()
                            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
                        phantom.add_pending_hail(
                            ship.get_id(),
                            SpaceSupport::ANY_PHANTOM.as_ref(),
                            SpaceSupport::LAUNCH_HAIL_DELAY,
                        );
                    }
                    let system = info.base.base.system.borrow().clone();
                    let event = GcsLaunchEvent::new(system.as_ref());
                    SpaceObjects::get_terminal_info(
                        reservation.target.get(),
                        reservation.dock_point_index.get(),
                        &terminal,
                    );
                    event.dock_type.set(terminal.r#type.get());
                    event.base.sender.set(reservation.target.get());
                    event
                        .base
                        .receiver
                        .set(ship.controlled_object_base().id.get());
                    ContentModule::current()
                        .gcs_manager
                        .handle(&(event as Rc<dyn GcsEvent>));
                    if r#type != ObjectType::Station {
                        SpaceObjects::launch(ship.get_id(), object_id, 0);
                    }
                }
                info.delete();
                node = with_waiting(object_id, |waiting| Self::remove_queued(waiting, &current))
                    .flatten();
                node = match node {
                    Some(next) => next.next(),
                    None => with_waiting(object_id, |waiting| waiting.first()).flatten(),
                };
            }
            if with_waiting(object_id, |waiting| waiting.count() == 0).unwrap_or(false) {
                ContentModule::current()
                    .queued_npc_ships
                    .borrow_mut()
                    .remove(&object_id);
            }
            queue = NpcShipQueue::next_queue(Some(object_id));
        }
        result
    }
    fn remove_queued(
        waiting: &LinkedList<Rc<NpcShipInfo>>,
        queued: &Rc<LinkedListNode<Rc<NpcShipInfo>>>,
    ) -> Option<Rc<LinkedListNode<Rc<NpcShipInfo>>>> {
        let next = queued.next();
        waiting.remove_node(queued);
        next
    }
    pub fn add_guided_ship(ship: Option<&Rc<NpcShip>>) {
        ContentModule::current()
            .behavior_ships
            .add_last(ship.cloned());
    }
    pub fn remove_guided_ship(ship: Option<&Rc<NpcShip>>) {
        let module = ContentModule::current();
        let mut node = module.behavior_ships.first();
        while let Some(current) = node {
            let same = match (current.value(), ship) {
                (None, None) => true,
                (Some(value), Some(ship)) => Rc::ptr_eq(&value, ship),
                _ => false,
            };
            if same {
                current.set_value(None);
                return;
            }
            node = current.next();
        }
    }
    pub fn place_launched_ship(
        info: &Rc<NpcShipInfo>,
        r#type: ObjectType,
        dock_type: TerminalType,
        position: Vector,
        orientation: Matrix3,
    ) {
        if r#type == ObjectType::DockingRing {
            let height = GameRandom::next_single_minimum_limit(0.0, 10000.0);
            info.position
                .set(position + Vector::new(0.0, height + 10000.0, 0.0));
            return;
        }
        info.orientation.set(orientation);
        if dock_type != TerminalType::MoorSmall
            && dock_type != TerminalType::MoorMedium
            && dock_type != TerminalType::MoorLarge
        {
            let turn = Matrix3::from_quaternion(Quaternion::from_axis_angle(
                info.orientation.get().get_j(),
                MathConstants::PI,
            ));
            info.orientation.set(turn * info.orientation.get());
        }
        let mut mount = Vector::default();
        let mut mount_orientation = Matrix3::default();
        GameApi::find_hardpoint(
            Some("HpMount"),
            info.base.ship_archetype.get(),
            &mut mount,
            &mut mount_orientation,
        );
        mount = info.orientation.get() * mount + position;
        let mut delta = position - mount;
        delta = info.orientation.get().transpose() * delta;
        info.position.set(info.orientation.get() * delta + position);
    }
    pub fn add_first_directive<TDirective: NpcDirective + 'static>(
        info: &Rc<NpcShipInfo>,
        make: fn() -> Rc<TDirective>,
    ) -> Rc<TDirective> {
        let directive = make();
        info.base
            .directives
            .base
            .borrow_mut()
            .insert(0, directive.clone() as Rc<dyn NpcDirective>);
        directive
    }
}
