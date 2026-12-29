use crate::common::ClientId;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::LockedGate;
use crate::content::VectorSet;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use crate::content::systems::SystemInfo;
use crate::server::SessionSettings;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::rc::Rc;

pub struct GateLocks;

impl GateLocks {
    pub fn is_gate_locked(client: ClientId, gate: ObjectId) -> bool {
        #[cfg(feature = "testing")]
        if crate::TestServer::gates_open(client) {
            return false;
        }
        let locked = GateLocks::find_locked_gate(gate);
        locked.is_some_and(|locked| locked.is_locked(client))
    }
    pub fn is_dock_locked(ship: ObjectId, object_id: ObjectId) -> bool {
        if ship == ObjectId::none() {
            return false;
        }

        if let Some(player) = ContentPlayer::find_by_ship(ship) {
            return GateLocks::is_gate_locked(player.client, object_id);
        }

        let mut system = SystemId::none();
        SpaceObjects::get_system(object_id, &mut system);
        if system.is_valid()
            && let Some(info) = SystemInfo::get(system)
        {
            let npc = info.find_ship(ship);
            if npc.as_ref().is_none_or(|npc| npc.is_space_pop()) {
                return GateLocks::is_dock_denied(object_id);
            }
        }
        false
    }
    pub fn stop_locked_followers(ship: ObjectId, object_id: ObjectId) {
        if !ship.is_valid() {
            return;
        }

        let mut system = SystemId::none();
        SpaceObjects::get_system(ship, &mut system);
        let Some(info) = SystemInfo::get(system) else {
            return;
        };

        let Some(npc) = info.find_ship(ship) else {
            return;
        };
        let leader = npc.npc_directives_base().leader.get();
        if leader == -1 {
            return;
        }

        let followers = NpcGroups::collect_followers(leader);
        for follower in &followers {
            if let Some(player) = ContentPlayer::find_by_ship(follower.get_id()) {
                let gate = GateLocks::find_locked_gate(object_id);
                if gate.is_some_and(|gate| gate.is_locked(player.client)) {
                    NpcGroups::break_formation(follower);
                }
            }
        }
    }
    pub fn lock_gate_for_npcs(gate: ObjectId) {
        ContentModule::current().npc_locked_gates.add_unique(&gate);
    }
    pub fn unlock_gate_for_npcs(gate: ObjectId) {
        let module = ContentModule::current();
        let mut gates = module.npc_locked_gates.base.borrow_mut();
        if let Some(index) = gates.iter().position(|candidate| *candidate == gate) {
            gates.remove(index);
        }
    }
    pub fn is_dock_denied(object_id: ObjectId) -> bool {
        ContentModule::current()
            .npc_locked_gates
            .base
            .borrow()
            .contains(&object_id)
    }
    pub fn get_locked_gates(client: ClientId, gates: &Rc<VectorSet<ObjectId>>) {
        #[cfg(feature = "testing")]
        if crate::TestServer::gates_open(client) {
            return;
        }
        let locked_gates = ContentModule::current().locked_gates.borrow().clone();
        for locked in &locked_gates {
            let listed = {
                let clients = locked.clients.base.borrow();
                clients.contains(&client) || clients.contains(&ClientId::all())
            };
            if listed {
                gates.add_unique(&locked.gate);
            }
        }
    }
    pub fn lock_gate(client: ClientId, gate: ObjectId) {
        if let Some(locked) = GateLocks::find_locked_gate(gate) {
            locked.clients.add_unique(&client);
        } else {
            let clients = VectorSet::new();
            clients.add_unique(&client);
            ContentModule::current()
                .locked_gates
                .borrow_mut()
                .push(LockedGate::new(gate, &clients));
        }
    }
    pub fn unlock_gate(client: ClientId, gate: ObjectId) {
        let module = ContentModule::current();
        if client == ClientId::all() {
            if let Some(locked) = GateLocks::find_locked_gate(gate) {
                remove_locked_gate(&module, &locked);
            }
        } else if gate == ObjectId::none() {
            let mut index = 0;
            while index < module.locked_gates.borrow().len() {
                let locked = module.locked_gates.borrow()[index].clone();
                remove_client(&locked.clients, client);
                if SessionSettings::current().story {
                    remove_client(&locked.clients, ClientId::all());
                }
                if locked.clients.base.borrow().is_empty() {
                    module.locked_gates.borrow_mut().remove(index);
                } else {
                    index += 1;
                }
            }
        } else if let Some(locked) = GateLocks::find_locked_gate(gate) {
            remove_client(&locked.clients, client);
            if SessionSettings::current().story {
                remove_client(&locked.clients, ClientId::all());
            }
            if locked.clients.base.borrow().is_empty() {
                remove_locked_gate(&module, &locked);
            }
        }
    }
    pub fn find_locked_gate(gate: ObjectId) -> Option<Rc<LockedGate>> {
        ContentModule::current()
            .locked_gates
            .borrow()
            .iter()
            .find(|locked| locked.gate == gate)
            .cloned()
    }
    pub fn save(file: &mut String) {
        let gates = VectorSet::new();

        GateLocks::get_locked_gates(ClientId::all(), &gates);
        let module = ContentModule::current();
        let npc_locked_gates = module.npc_locked_gates.base.borrow().clone();
        if !npc_locked_gates.is_empty() || !gates.base.borrow().is_empty() {
            file.push_str("[locked_gates]\r\n");
        }
        for gate in &npc_locked_gates {
            file.push_str(&format!("npc_locked_gate = {}\r\n", gate));
        }
        for gate in gates.base.borrow().iter() {
            file.push_str(&format!("locked_gate = {}\r\n", gate));
        }
    }
    pub fn load(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("locked_gates") {
                continue;
            }
            while ini.read_value() {
                if ini.is_value("locked_gate") {
                    let gate = ObjectId::new(ini.get_int(0) as u32);

                    GateLocks::lock_gate(ClientId::all(), gate);
                } else if ini.is_value("npc_locked_gate") {
                    let gate = ObjectId::new(ini.get_int(0) as u32);

                    GateLocks::lock_gate_for_npcs(gate);
                }
            }
        }
    }
}

fn remove_client(clients: &Rc<VectorSet<ClientId>>, client: ClientId) {
    let mut clients = clients.base.borrow_mut();
    if let Some(index) = clients.iter().position(|candidate| *candidate == client) {
        clients.remove(index);
    }
}

fn remove_locked_gate(module: &Rc<ContentModule>, locked: &Rc<LockedGate>) {
    let mut locked_gates = module.locked_gates.borrow_mut();
    if let Some(index) = locked_gates
        .iter()
        .position(|candidate| Rc::ptr_eq(candidate, locked))
    {
        locked_gates.remove(index);
    }
}
