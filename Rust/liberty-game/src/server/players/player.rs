use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::Costume;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemList;
use crate::common::EquipmentItemVector;
use crate::common::FormattedText;
use crate::common::GoodList;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::common::SubObjectIds;
use crate::content::MissionKind;
use crate::server::BestPath;
use crate::server::DialogButtons;
use crate::server::GameApiCargoEnumerator;
use crate::server::IServer;
use crate::server::MissionMessageType;
use crate::server::MissionObjectiveText;
use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use crate::server::PlayerStats;
use crate::server::ServerModule;
use crate::server::SetCameraPacket;
use crate::server::SetMissionMessagePacket;
use crate::server::SetMissionObjectiveStatePacket;
use crate::server::SetMissionObjectivesPacket;
use crate::server::StarSystem;
use crate::server::players::PlayerData;
use crate::server::space::ServerObject;
use crate::server::space::ServerSpace;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Player;

impl Player {
    pub fn mark_object(client: ClientId, object: ObjectId, marked: bool) -> bool {
        if !ServerModule::current().players.is_logged_in(client) {
            return false;
        }
        let mut found: Option<Rc<dyn ServerObject>> = None;
        let mut system: Option<Rc<StarSystem>> = None;
        if !ServerSpace::find_object(object, &mut found, &mut system) {
            return false;
        }
        let Some(found) = found else {
            return false;
        };
        found.set_flag(client, marked);
        ServerModule::current()
            .client()
            .send_mark_object(client, object, marked);
        true
    }
    pub fn get_ship(client: ClientId, ship: &mut ObjectId) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        *ship = ServerModule::current().players.get(client).ship.get();
    }
    pub fn get_ship_id(client: ClientId, archetype_id: &mut ArchetypeId) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        *archetype_id = ServerModule::current()
            .players
            .get(client)
            .ship_archetype
            .get();
    }
    pub fn get_reputation(client: ClientId, vibe: &mut i32) -> bool {
        *vibe = -1;
        if !ServerModule::current().players.is_logged_in(client) {
            return false;
        }
        *vibe = ServerModule::current()
            .players
            .get(client)
            .reputation_id
            .get();
        true
    }
    pub fn enumerate_cargo(client: ClientId, enumerator: &Rc<dyn GameApiCargoEnumerator>) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let items = ServerModule::current()
            .players
            .get(client)
            .equipment_description_list
            .equip
            .borrow()
            .clone();
        for item in items {
            if !item.is_equipped() {
                enumerator.cargo(
                    GoodList::get_good_id(item.get_archetype_id()),
                    item.get_id(),
                );
            }
        }
    }
    pub fn get_asset_value(client: ClientId, value: &mut f32) {
        *value = 0.0;
        let mut archetype_id = ArchetypeId::none();
        Self::get_ship_id(client, &mut archetype_id);
        if !archetype_id.is_valid() {
            return;
        }
        let Some(ship_good) = GoodList::get().find_by_ship_archetype(archetype_id) else {
            return;
        };
        *value = PlayerData::SHIP_VALUE * ship_good.price.get();
        let items = ServerModule::current()
            .players
            .get(client)
            .equipment_description_list
            .equip
            .borrow()
            .clone();
        for item in items {
            if !item.get_archetype_id().is_valid() {
                continue;
            }
            let Some(good) = GoodList::find_by_archetype(item.get_archetype_id()) else {
                continue;
            };
            if good.multi_count.get() {
                *value += item.get_count() as f32 * good.price.get();
            } else {
                *value += FloatConversion::float_to_int(item.get_status() * good.price.get())
                    .wrapping_mul(item.get_count()) as f32
                    * PlayerData::CARGO_VALUE;
            }
        }
    }
    pub fn inspect_cash(client: ClientId, cash: &mut i32) {
        *cash = 0;
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        *cash = ServerModule::current().players.get(client).get_money();
    }
    pub fn adjust_cash(client: ClientId, amount: i32) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        ServerModule::current()
            .players
            .get(client)
            .adjust_cash(amount, true);
    }
    pub fn get_rank(client: ClientId, rank: &mut i32) {
        *rank = 0;
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        *rank = ServerModule::current().players.get(client).get_rank();
    }
    pub fn set_rank(client: ClientId, rank: i32) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        ServerModule::current().players.get(client).rank.set(rank);
        ServerModule::current()
            .client()
            .send_player_rank(client, client, rank as u32);
    }
    pub fn get_money_needed_to_next_rank(client: ClientId, money: &mut i32) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        *money = ServerModule::current()
            .players
            .get(client)
            .money_needed_to_next_rank
            .get();
    }
    pub fn set_money_needed_to_next_rank(client: ClientId, money: i32) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        ServerModule::current()
            .players
            .get(client)
            .money_needed_to_next_rank
            .set(money);
    }
    pub fn remove_cargo(client: ClientId, id: u16, count: u32) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let player = ServerModule::current().players.get(client);
        if player.ship.get() != ObjectId::none() {
            let mut object: Option<Rc<dyn ServerObject>> = None;
            let mut system: Option<Rc<StarSystem>> = None;
            if !ServerSpace::find_object(player.ship.get(), &mut object, &mut system) {
                return;
            }
            let object = object.expect("The object was not found.");
            object.required_system().remove_cargo(&object, id, count);
            return;
        }
        player.remove_item(id, count as i32, true);
    }
    pub fn set_ship_and_loadout(
        client: ClientId,
        ship: ArchetypeId,
        equipment: &Rc<EquipmentItemVector>,
    ) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let player = ServerModule::current().players.get(client);
        player.set_ship_archetype(ship);
        let list = EquipmentItemList::new();
        let items = equipment.equip.borrow().clone();
        for item in items {
            let copy = EquipmentItem::duplicate(&item);
            copy.id.set(SubObjectIds::NONE);
            list.equip.borrow_mut().push(copy);
        }
        player.set_equipment(&list);
    }
    pub fn set_initial_position(client: ClientId, position: Vector) -> bool {
        if !ServerModule::current().players.is_logged_in(client) {
            return false;
        }
        ServerModule::current()
            .players
            .get(client)
            .position
            .set(position);
        true
    }
    pub fn set_initial_orientation(client: ClientId, orientation: Matrix3) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        ServerModule::current()
            .players
            .get(client)
            .orientation
            .set(orientation);
    }
    pub fn force_land(client: ClientId, base: BaseId) {
        ServerModule::current().server.dock(base, client);
    }
    pub fn display_mission_message(
        client: ClientId,
        text: &Rc<FormattedText>,
        r#type: MissionMessageType,
        to_group: bool,
    ) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let message = SetMissionMessagePacket::new();
        message.text.copy_from(text);
        message.kind.set(r#type);
        let player = ServerModule::current().players.get(client);
        if r#type == MissionMessageType::Failed {
            player.set_skip_autosave();
        }
        let group = player.group.borrow().clone();
        match group {
            Some(group) if to_group => group.set_mission_message(&message),
            _ => ServerModule::current()
                .client()
                .send_set_mission_message(client, &message),
        }
    }
    pub fn set_mission_objectives(
        client: ClientId,
        mission_id: u32,
        objectives: &[Rc<PlayerMissionObjective>],
        count: u32,
        title: &Rc<FormattedText>,
        mission_type: MissionKind,
        text: &Rc<FormattedText>,
    ) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let packet = SetMissionObjectivesPacket::new();
        packet.mission_id.set(mission_id);
        packet.objective_count.set(count);
        packet.title.copy_from(title);
        packet.mission_type.set(mission_type);
        packet.text.copy_from(text);
        let texts: Vec<Rc<MissionObjectiveText>> =
            (0..count).map(|_| MissionObjectiveText::new()).collect();
        for objective_index in 0..count as usize {
            texts[objective_index]
                .text
                .copy_from(&objectives[objective_index].text);
            texts[objective_index]
                .state
                .set(objectives[objective_index].state.get());
        }
        *packet.objectives.borrow_mut() = texts;
        ServerModule::current()
            .client()
            .send_set_mission_objectives(client, &packet);
    }
    pub fn set_mission_objective_state(
        client: ClientId,
        mission_id: u32,
        objective: i32,
        state: ObjectiveState,
    ) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let packet = SetMissionObjectiveStatePacket::new();
        packet.mission_id.set(mission_id);
        packet.objective.set(objective as u8);
        packet.state.set(state);
        ServerModule::current()
            .client()
            .send_set_mission_objective_state(client, &packet);
    }
    pub fn set_mission_id(
        client: ClientId,
        mission: u32,
        set_by: ClientId,
        notify_save: bool,
        save_string_id: StringId,
    ) {
        if ServerModule::current().players.is_logged_in(client) {
            let player = ServerModule::current().players.get(client);
            player.mission_id.set(mission);
            player.mission_set_by.set(set_by);
            if notify_save {
                ServerModule::current()
                    .client()
                    .send_mission_save_a(player.client.get(), save_string_id);
            }
            ServerModule::current()
                .client()
                .send_group_mission(client, mission, set_by);
        }
    }
    pub fn send_neural_net_message(client: ClientId, message: u32) {
        if message == 0 || !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        ServerModule::current()
            .client()
            .send_neural_net_message(client, message);
    }
    pub fn pop_up_dialog(
        client: ClientId,
        title: &Rc<FormattedText>,
        text: &Rc<FormattedText>,
        buttons: DialogButtons,
    ) {
        ServerModule::current()
            .client()
            .send_pop_up_dialog(client, title, text, buttons);
    }
    pub fn return_best_path(client: ClientId, path: &Rc<BestPath>) {
        ServerModule::current()
            .client()
            .send_request_best_path(client, path);
    }
    pub fn return_player_stats(client: ClientId, stats: &Rc<PlayerStats>) {
        ServerModule::current()
            .client()
            .send_request_player_stats(client, stats);
    }
    pub fn set_camera(client: ClientId, transform: Transform) -> bool {
        if !ServerModule::current().players.is_logged_in(client) {
            return false;
        }
        let packet = SetCameraPacket::new();
        packet.position.set(transform.translation);
        packet
            .orientation
            .set(Quaternion::from_matrix(transform.orientation));
        ServerModule::current()
            .client()
            .send_set_camera(client, &packet);
        true
    }
    pub fn revert_camera(client: ClientId) -> bool {
        if !ServerModule::current().players.is_logged_in(client) {
            return false;
        }
        ServerModule::current().client().send_revert_camera(client);
        true
    }
    pub fn load_hint(client: ClientId, costume: &Costume) {
        ServerModule::current()
            .client()
            .send_load_hint(client, costume.clone());
    }
    pub fn get_name(client: ClientId, name: &mut String) {
        if ServerModule::current().players.is_logged_in(client) {
            let text = ServerModule::current()
                .players
                .get_active_character_name(client);
            *name = text.unwrap_or_else(|| "<bad name>".to_string());
        }
    }
    pub fn get_group_members(client: ClientId, members: &mut Vec<ClientId>) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let group = ServerModule::current()
            .players
            .get(client)
            .group
            .borrow()
            .clone();
        match group {
            Some(group) => group.store_member_list(members),
            None => members.push(client),
        }
    }
    pub fn get_group_size(client: ClientId, size: &mut u32) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let group = ServerModule::current()
            .players
            .get(client)
            .group
            .borrow()
            .clone();
        *size = match group {
            Some(group) => group.get_member_count(),
            None => 1,
        };
    }
    pub fn is_group_member(client: ClientId, other: ClientId, member: &mut bool) {
        if client == other {
            *member = true;
            return;
        }
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let group = ServerModule::current()
            .players
            .get(client)
            .group
            .borrow()
            .clone();
        *member = match group {
            Some(group) => group.is_member(other),
            None => false,
        };
    }
    pub fn remove_from_group(client: ClientId) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let group = ServerModule::current()
            .players
            .get(client)
            .group
            .borrow()
            .clone();
        let Some(group) = group else {
            return;
        };
        group.remove_member(client);
    }
    pub fn reward_group(client: ClientId, money: i32) {
        if !ServerModule::current().players.is_logged_in(client) {
            return;
        }
        let group = ServerModule::current()
            .players
            .get(client)
            .group
            .borrow()
            .clone();
        match group {
            Some(group) => group.reward_members(money),
            None => Self::adjust_cash(client, money),
        }
    }
}

pub struct PlayerMissionObjective {
    pub this: Weak<Self>,
    pub state: Cell<ObjectiveState>,
    pub text: Rc<FormattedText>,
}

impl PlayerMissionObjective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            state: Cell::new(ObjectiveState {
                kind: ObjectiveKind::Active,
                ..Default::default()
            }),
            text: FormattedText::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.text.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn copy_from(&self, other: &Rc<PlayerMissionObjective>) {
        self.state.set(other.state.get());
        self.text.copy_from(&other.text);
    }
}
