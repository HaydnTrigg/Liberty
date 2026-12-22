use crate::common::ClientId;
use crate::common::ReadOnlySpaceObject;
use crate::common::Ship;
use crate::server::ChatId;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::GroupMessageType;
use crate::server::ServerChat;
use crate::server::ServerModule;
use crate::server::SetMissionMessagePacket;
use crate::server::SetMissionObjectivesPacket;
use crate::server::StarSystem;
use crate::server::messages::GroupMemberAddedMessage;
use crate::server::messages::GroupMemberRemovedMessage;
use crate::server::players::PlayerData;
use crate::server::space::ServerObject;
use crate::server::space::ServerSpace;
use std::any::Any;
use std::cell::RefCell;
use std::collections::BTreeSet;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerGroup {
    pub this: Weak<Self>,
    pub id: u32,
    pub members: RefCell<BTreeSet<ClientId>>,
    pub invites: RefCell<BTreeSet<ClientId>>,
}

impl PlayerGroup {
    pub const MAXIMUM_MEMBERS: i32 = 8;
    pub fn new() -> Rc<Self> {
        let module = ServerModule::current();
        module
            .last_group_id
            .set(module.last_group_id.get().wrapping_add(1));
        let id = module.last_group_id.get();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id,
            members: RefCell::new(BTreeSet::new()),
            invites: RefCell::new(BTreeSet::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_id(&self) -> u32 {
        self.id
    }
    pub fn is_full(&self) -> bool {
        self.members.borrow().len() as i32 >= Self::MAXIMUM_MEMBERS
    }
    pub fn destruct(&self) {
        let module = ServerModule::current();
        if self.id == module.last_group_id.get() {
            module
                .last_group_id
                .set(module.last_group_id.get().wrapping_sub(1));
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn add_member(&self, client: ClientId) {
        let module = ServerModule::current();
        let player = module.players.get(client);

        let members: Vec<ClientId> = self.members.borrow().iter().copied().collect();
        for &member in &members {
            ServerChat::send_group_message(member, GroupMessageType::MemberAdded, client);
        }
        for &member in &members {
            ServerChat::send_group_message(client, GroupMessageType::MemberAdded, member);
        }

        let mut mission = 0;
        for &member in &members {
            if module.players.get(member).mission_id.get() != 0 {
                mission = module.players.get(member).mission_id.get();
                break;
            }
        }
        let mut set_by = ClientId::none();
        for &member in &members {
            if module.players.get(member).mission_set_by.get() != ClientId::none() {
                set_by = module.players.get(member).mission_set_by.get();
                break;
            }
        }

        if player.mission_id.get() != 0 && mission == 0 {
            mission = player.mission_id.get();
            set_by = player.mission_set_by.get();
            for &member in &members {
                module.players.get(member).mission_id.set(mission);
                module.players.get(member).mission_set_by.set(set_by);
                module.client().send_group_mission(member, mission, set_by);
            }
        } else {
            player.mission_id.set(mission);
            player.mission_set_by.set(set_by);
            module.client().send_group_mission(client, mission, set_by);
        }

        self.members.borrow_mut().insert(client);
        module.players.send_group_id(client, self.id);
        *player.group.borrow_mut() = Some(self.rc());

        let message = GroupMemberAddedMessage::new();
        message.base.client.set(client);
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

        Self::set_ship_group(&player, self.id);
    }
    pub fn remove_member(&self, client: ClientId) {
        if !self.members.borrow().contains(&client) {
            return;
        }

        let message = GroupMemberRemovedMessage::new();
        message.base.client.set(client);
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
        self.members.borrow_mut().remove(&client);

        let module = ServerModule::current();
        let player = module.players.get(client);
        let members: Vec<ClientId> = self.members.borrow().iter().copied().collect();
        for &member in &members {
            ServerChat::send_group_message(member, GroupMessageType::MemberLeft, client);
        }
        ServerChat::send_group_message(client, GroupMessageType::YouLeft, client);

        player.mission_id.set(0);
        player.mission_set_by.set(ClientId::none());
        module
            .client()
            .send_group_mission(client, 0, ClientId::none());
        module
            .client()
            .send_set_mission_objectives(client, &SetMissionObjectivesPacket::new());

        module.players.send_group_id(client, 0);
        *player.group.borrow_mut() = None;

        Self::set_ship_group(&player, 0);
    }
    pub fn get_member_count(&self) -> u32 {
        self.members.borrow().len() as u32
    }
    pub fn is_member(&self, client: ClientId) -> bool {
        self.members.borrow().contains(&client)
    }
    pub fn add_invite(&self, client: ClientId) {
        self.invites.borrow_mut().insert(client);
    }
    pub fn remove_invite(&self, client: ClientId) {
        self.invites.borrow_mut().remove(&client);
    }
    pub fn is_invited(&self, client: ClientId) -> bool {
        self.invites.borrow().contains(&client)
    }
    pub fn handle_client_logout(&self, client: ClientId) {
        self.remove_invite(client);
        self.remove_member(client);
        if self.get_member_count() == 0 {
            self.delete();
        }
    }
    pub fn deliver_chat(&self, size: u32, rdl: Option<&[u8]>) {
        let module = ServerModule::current();
        let members: Vec<ClientId> = self.members.borrow().iter().copied().collect();
        for member in members {
            let mut copy = rdl.map(|rdl| rdl.to_vec());
            module.chat_client().dispatch_chat(
                ChatId::from(member),
                ChatId::group(),
                size,
                copy.as_deref_mut(),
            );
        }
    }
    pub fn set_mission_message(&self, message: &Rc<SetMissionMessagePacket>) {
        let module = ServerModule::current();
        let members: Vec<ClientId> = self.members.borrow().iter().copied().collect();
        for member in members {
            module.client().send_set_mission_message(member, message);
        }
    }
    pub fn store_member_list(&self, members: &mut Vec<ClientId>) {
        members.extend(self.members.borrow().iter().copied());
    }
    pub fn reward_members(&self, money: i32) {
        let module = ServerModule::current();
        let members: Vec<ClientId> = self.members.borrow().iter().copied().collect();
        for member in members {
            module.players.get(member).adjust_cash(money, true);
        }
    }
    pub fn get_member(&self, index: i32) -> ClientId {
        let mut index = index;
        if index < 0 || index as u32 >= self.members.borrow().len() as u32 {
            return ClientId::none();
        }
        for &member in self.members.borrow().iter() {
            if index == 0 {
                return member;
            }
            index -= 1;
        }
        ClientId::none()
    }
    pub fn set_ship_group(player: &Rc<PlayerData>, group: u32) {
        let mut object: Option<Rc<dyn ServerObject>> = None;
        let mut system: Option<Rc<StarSystem>> = None;
        if !ServerSpace::find_object(player.ship.get(), &mut object, &mut system) {
            return;
        }
        let Some(object) = object else {
            return;
        };

        let Some(ship) = ReadOnlySpaceObject::get_common_object(object.as_ref())
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Ship>().ok())
        else {
            return;
        };

        ship.player_group_id.set(group);
        let player_system = ServerModule::current()
            .system_map
            .borrow()
            .get(&player.system.get())
            .cloned();
        if let Some(player_system) = player_system {
            player_system.ship_group_changed(player.ship.get());
        }
    }
}
