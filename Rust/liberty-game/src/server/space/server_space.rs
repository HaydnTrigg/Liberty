use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::EquippedObject;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::OrientationMatrices;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::ReadOnlySpaceObject;
use crate::common::SimpleObject;
use crate::common::SpaceObject;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::ServerModule;
use crate::server::StarSystem;
use crate::server::SystemLifetime;
use crate::server::messages::FreeTerminalMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::PhantomEnterMessage;
use crate::server::messages::PhantomLeaveMessage;
use crate::server::messages::ShipJumpedMessage;
use crate::server::space::HomelessObject;
use crate::server::space::ServerObject;
use crate::server::space::ServerShip;
use glam::{Mat3, Quat, Vec3};
use liberty_platform::Log;
use std::rc::Rc;

pub struct ServerSpace;

impl ServerSpace {
    pub fn update_phantoms() {
        let module = ServerModule::current();
        module.phantoms_updating.set(true);

        let listeners = module.phantoms.borrow().clone();
        for listener in &listeners {
            let entered = listener.entered.borrow().clone();
            for id in entered {
                let message = PhantomEnterMessage::new(id, listener.clone(), listener.system.get());
                Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
            }
            listener.entered.borrow_mut().clear();

            let left = listener.left.borrow().clone();
            for id in left {
                let message = PhantomLeaveMessage::new(id, listener.clone(), listener.system.get());
                Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
            }
            listener.left.borrow_mut().clear();
        }

        module.phantoms_updating.set(false);
    }
    pub fn find_game_object(id: ObjectId) -> Option<Rc<dyn ServerObject>> {
        let mut object = None;
        let mut system = None;
        if !Self::find_object(id, &mut object, &mut system) {
            object = None;
        }
        object
    }
    pub fn startup(allow_pvp: bool, system_lifetime: SystemLifetime) {
        let module = ServerModule::current();
        module.allow_pvp.set(allow_pvp);
        module.system_lifetime.set(system_lifetime);
        crate::server::space::SystemDatabase::startup();
        crate::server::space::ServerFuseDatabase::load();
    }
    pub fn shutdown() {
        crate::server::space::ServerFuseDatabase::shutdown_default();
        crate::server::space::SystemDatabase::shutdown();
    }
    pub fn remove_client(client: ClientId) {
        let system =
            Self::find_star_system(ServerModule::current().players.get(client).system.get());
        if let Some(system) = system {
            system.remove_client(client);
        }
    }
    pub fn add_jumped_ship(ship: &Rc<ServerShip>) {
        ServerModule::current()
            .jumped_ships
            .borrow_mut()
            .push(ship.clone());
    }
    pub fn remove_jumped_ship(ship: &Rc<ServerShip>) {
        ServerModule::current()
            .jumped_ships
            .borrow_mut()
            .retain(|jumped| !Rc::ptr_eq(jumped, ship));
    }
    pub fn update(delta: f32) {
        crate::server::space::SystemDatabase::update(delta);
        Self::update_phantoms();

        let module = ServerModule::current();
        let ships = module.jumped_ships.borrow().clone();
        for ship in &ships {
            let message = ShipJumpedMessage::new();
            message.system.set(ship.required_system().get_id());
            message.ship.set(ship.get_id());
            message.gate.set(ship.jump_gate.get());
            Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
        }
        module.jumped_ships.borrow_mut().clear();
    }
    pub fn find_star_system(id: SystemId) -> Option<Rc<StarSystem>> {
        if !id.is_valid() {
            return None;
        }

        ServerModule::current()
            .system_map
            .borrow()
            .get(&id)
            .cloned()
    }
    pub fn take_homeless_object(
        object: &Rc<dyn ServerObject>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
    ) {
        let module = ServerModule::current();
        let mut index = 0;
        while index < module.homeless_objects.borrow().len() {
            let homeless = module.homeless_objects.borrow()[index].clone();
            if Rc::ptr_eq(&homeless.object, object) {
                parameters.copy_from(&homeless.parameters);
                module.homeless_objects.borrow_mut().remove(index);
                return;
            }
            index += 1;
        }
    }
    pub fn destroy_homeless_object(object: &Rc<dyn ServerObject>) {
        let module = ServerModule::current();
        let mut index = 0;
        while index < module.homeless_objects.borrow().len() {
            let homeless = module.homeless_objects.borrow()[index].clone();
            if Rc::ptr_eq(&homeless.object, object) {
                module.homeless_objects.borrow_mut().remove(index);

                let message = ObjectDestroyedMessage::new();
                message.object.set(object.get_id());
                Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

                object.delete();
                return;
            }
            index += 1;
        }
    }
    pub fn add_homeless_object(
        object: Rc<dyn ServerObject>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
    ) {
        let homeless = Rc::new_cyclic(|this| HomelessObject {
            this: this.clone(),
            parameters: PhysicsSystemCreateParameters::new(),
            object,
        });
        homeless.parameters.copy_from(parameters);
        ServerModule::current()
            .homeless_objects
            .borrow_mut()
            .push(homeless);
    }
    pub fn find_live_object(
        id: ObjectId,
        object: &mut Option<Rc<dyn ServerObject>>,
        system: &mut Option<Rc<StarSystem>>,
    ) -> bool {
        if Self::find_object(id, object, system)
            && !object.as_ref().expect("The object was found.").is_dead()
        {
            return true;
        }
        *object = None;
        false
    }
    pub fn get_live_object(id: ObjectId) -> Option<Rc<dyn SpaceObject>> {
        let mut object = Self::find_game_object(id);
        if object.as_ref().is_some_and(|found| found.is_dead()) {
            object = None;
        }
        object.map(|found| found as Rc<dyn SpaceObject>)
    }
    pub fn find_object(
        id: ObjectId,
        object: &mut Option<Rc<dyn ServerObject>>,
        system: &mut Option<Rc<StarSystem>>,
    ) -> bool {
        *object = None;
        *system = None;

        let module = ServerModule::current();
        let found = if id.is_static() {
            module.global_solar_map.borrow().get(&id).cloned()
        } else {
            module.global_non_solar_map.borrow().get(&id).cloned()
        };
        if let Some(found) = found {
            *system = found.get_system();
            *object = Some(found);
            return true;
        }

        let homeless_objects = module.homeless_objects.borrow().clone();
        for homeless in &homeless_objects {
            if homeless.object.get_id() == id {
                *object = Some(homeless.object.clone());
                *system = None;
                return true;
            }
        }

        false
    }
    pub fn get_launch_position(
        client: ClientId,
        dock_object: &mut ObjectId,
        dock_index: &mut i32,
        position: &mut Vec3,
        orientation: &mut Quat,
    ) {
        *dock_object = ObjectId::none();
        *dock_index = -1;

        let module = ServerModule::current();
        let player = module.players.get(client);
        let system = Self::find_star_system(player.system.get());
        let mut docked = false;

        if player.launch_base.get().is_valid() {
            let mut docks: Vec<Rc<dyn SpaceObject>> = Vec::new();
            if let Some(system) = &system {
                system.find_docking(&mut docks, player.launch_base.get());
            }

            if !docks.is_empty() {
                let dock = StarSystem::server_object_of(docks[0].clone())
                    .expect("The dock is a server object.");
                *dock_object = dock.get_id();
                if dock.get_object_type() == ObjectType::DockingRing {
                    *dock_index = 1;
                } else {
                    module.free_terminal.set(-1);
                    let message = FreeTerminalMessage::new();
                    message.client.set(client);
                    message.object.set(*dock_object);
                    Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
                    *dock_index = if module.free_terminal.get() == -1 {
                        0
                    } else {
                        module.free_terminal.get()
                    };
                }

                let mut matrix = Mat3::default();
                StarSystem::equipped_object_of(dock.common_simple_object())
                    .expect("The dock is an equipped object.")
                    .get_launch_point(position, &mut matrix, *dock_index);
                *orientation = Quat::from_mat3(&matrix);
                docked = true;
            } else {
                Log::warning(&format!(
                    "No docking rings for base {:X}",
                    player.launch_base.get().value
                ));

                let base = system
                    .as_ref()
                    .and_then(|system| system.find(ObjectId::new(player.launch_base.get().value)))
                    .and_then(|found| ReadOnlySpaceObject::get_common_object(found.as_ref()))
                    .and_then(|common| common.as_simple_object());
                if let Some(base) = base {
                    let mut direction = -base.get_position();
                    direction = direction.normalize();

                    let mut center = Vec3::default();
                    *position = base.get_position()
                        + direction * base.get_physical_radius(&mut center) * 2.2;
                    *orientation = Quat::from_mat3(&OrientationMatrices::look(direction));
                    docked = true;
                }
            }

            player.launch_base.set(BaseId::none());
        } else if !player.starting_ring.get().is_empty() && system.is_some() {
            let solar = system
                .as_ref()
                .and_then(|system| system.find_solar(player.starting_ring.get().id))
                .and_then(|found| ReadOnlySpaceObject::get_common_object(found.as_ref()))
                .and_then(|common| {
                    (common as Rc<dyn std::any::Any>)
                        .downcast::<crate::common::Solar>()
                        .ok()
                });
            if let Some(solar) = solar {
                *dock_object = solar.get_id();
                *dock_index = if solar.get_object_type() == ObjectType::DockingRing {
                    1
                } else {
                    0
                };

                let mut matrix = Mat3::default();
                solar.get_launch_point(position, &mut matrix, *dock_index);
                *orientation = Quat::from_mat3(&matrix);
                docked = true;
            }
        }

        if !docked {
            *position = player.get_position();
            *orientation = Quat::from_mat3(&player.get_orientation());
        }
    }
    pub fn find_object_system(id: ObjectId) -> Option<Rc<StarSystem>> {
        let mut object = None;
        let mut system = None;
        Self::find_object(id, &mut object, &mut system);

        system
    }
}
