use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::IdString;
use crate::common::Reputation;
use crate::common::ReputationGroupCallback;
use crate::common::ReputationGroupId;
use crate::common::ReputationVibe;
use crate::common::ReputationVibeNames;
use crate::common::SolarReputations;
use crate::common::StringId;
use crate::server::GameApi;
use crate::server::GroupEnumerator;
use crate::server::ReputationRelation;
use crate::server::ServerModule;
use crate::server::SetReputationPacket;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::rc::Rc;

pub struct Reputations;

impl Reputations {
    pub const ID_COUNT: u32 = 4096;
    pub fn allocate_id(id: &mut i32) {
        let module = ServerModule::current();
        let mut candidate = module.last_reputation_id.get() + 1;
        if candidate >= Self::ID_COUNT {
            candidate = 0;
        }

        let mut searching = true;
        while module.reputation_ids.borrow()[candidate as usize] {
            if !searching {
                break;
            }
            candidate += 1;
            if candidate >= Self::ID_COUNT {
                candidate = 0;
            }
            if candidate == module.last_reputation_id.get() {
                searching = false;
            }
        }

        if !searching {
            *id = -1;
            return;
        }
        module.reputation_ids.borrow_mut()[candidate as usize] = true;
        module.last_reputation_id.set(candidate);
        *id = candidate as i32;
    }
    pub fn free_id(id: i32) {
        if id >= 0 && (id as u32) < Self::ID_COUNT {
            ServerModule::current().reputation_ids.borrow_mut()[id as usize] = false;
        }
    }
    pub fn alloc(vibe: &mut i32, first_name: &Rc<FormattedText>, second_name: &Rc<FormattedText>) {
        Self::allocate_id(vibe);

        if ReputationVibe::alloc(*vibe) {
            ReputationVibe::set_name(*vibe, first_name, second_name, None);
            Self::send_reputation(*vibe, ClientId::none());
        }
    }
    pub fn free(vibe: i32) {
        ReputationVibe::free(vibe);
        Self::free_id(vibe);
    }
    pub fn get_affiliation(vibe: i32, group: &mut ReputationGroupId) -> bool {
        if !ReputationVibe::get_affiliation(vibe, group, true) {
            *group = ReputationGroupId::none();
            return false;
        }
        true
    }
    pub fn set_affiliation(vibe: i32, group: ReputationGroupId) {
        if !ReputationVibe::set_affiliation(vibe, group, false) {
            return;
        }
        Self::send_reputation(vibe, ClientId::none());
    }
    pub fn set_reputation(vibe: i32, group: ReputationGroupId, feelings: f32) {
        if !ReputationVibe::set_group_feelings_towards(vibe, group, feelings) {
            return;
        }
        Self::send_reputation(vibe, ClientId::none());
    }
    pub fn get_reputation_group_feelings(vibe: i32, group: ReputationGroupId, feelings: &mut f32) {
        *feelings = 0.0;
        ReputationVibe::get_group_feelings_towards(vibe, group, feelings);
    }
    pub fn get_attitude(vibe: i32, other: i32, attitude: &mut f32) -> bool {
        *attitude = 0.0;
        ReputationVibe::attitude_towards(vibe, other, attitude)
    }
    pub fn set_attitude(vibe: i32, other: i32, attitude: f32) {
        let adjusted = ReputationVibe::adjust_attitude(vibe, other, attitude);
        if adjusted && !GameApi::single_player() {
            let client = ReputationVibe::get_client_id(other);
            if client != ClientId::none() {
                Self::send_reputation(vibe, client);
            }
        }
    }
    pub fn get_rank(vibe: i32, rank: &mut f32) {
        let mut value = 0u32;
        if !ReputationVibe::get_rank(vibe, &mut value) {
            *rank = 0.0;
            return;
        }
        *rank = value as f32;
    }
    pub fn set_rank(vibe: i32, rank: f32) {
        let mut client = ClientId::none();
        let mut old_rank = u32::MAX;
        if !GameApi::single_player() {
            client = ReputationVibe::get_client_id(vibe);
            if client != ClientId::none() {
                let client_vibe = client.value as i32;
                ReputationVibe::get_rank(client_vibe, &mut old_rank);
            }
        }

        let new_rank = FloatConversion::float_to_int(rank) as u32;
        if !ReputationVibe::set_rank(vibe, new_rank) {
            return;
        }

        if client != ClientId::none() && new_rank != old_rank {
            let module = ServerModule::current();
            let mut player = module.players.next_active_player(None);
            while let Some(current) = player {
                module
                    .client()
                    .send_player_rank(current.client.get(), client, new_rank);
                player = module.players.next_active_player(Some(&current));
            }
        }
    }
    pub fn get_reputation_group(group: &mut ReputationGroupId, nickname: Option<&str>) -> bool {
        let name = nickname.unwrap_or("");

        let id = Reputation::get_id(name);
        *group = id;
        id != ReputationGroupId::none()
    }
    pub fn get_name(vibe: i32, first_name: &Rc<FormattedText>, second_name: &Rc<FormattedText>) {
        let mut name: Option<String> = None;
        ReputationVibe::get_name(vibe, first_name, second_name, &mut name);
    }
    pub fn get_reputation_group_other_feelings(
        group: ReputationGroupId,
        other: ReputationGroupId,
        feelings: &mut f32,
    ) {
        if group == ReputationGroupId::none() || other == ReputationGroupId::none() {
            return;
        }
        Reputation::get_feelings_towards(group, other, feelings);
    }
    pub fn get_group_name(group: ReputationGroupId, name: &mut StringId) {
        *name = Reputation::get_name(group);
    }
    pub fn get_short_group_name(group: ReputationGroupId, name: &mut StringId) {
        *name = Reputation::get_short_name(group);
    }
    pub fn get_group_feelings_towards(vibe: i32, group: ReputationGroupId, feelings: &mut f32) {
        ReputationVibe::get_group_feelings_towards(vibe, group, feelings);
    }
    pub fn get_reputation(vibe: &mut i32, nickname: Option<&str>) {
        let id = IdString::new_name(nickname);
        *vibe = SolarReputations::find(id);
    }
    pub fn enumerate_groups(enumerator: &Rc<dyn ReputationsEnumerator>) {
        let callback: Rc<dyn ReputationGroupCallback> = GroupEnumerator::new(enumerator.clone());
        Reputation::enumerate(&callback);
    }
    pub fn send_reputation(vibe: i32, client: ClientId) {
        let module = ServerModule::current();
        if GameApi::single_player() {
            let packet = SetReputationPacket::new();
            packet.vibe.set(vibe);
            let count = Reputation::group_count() as usize;
            *packet.relations.borrow_mut() = vec![ReputationRelation::default(); count];

            let mut relations = vec![crate::common::ReputationRelation::default(); count];
            let mut name: Option<String> = None;
            let mut affiliation = packet.affiliation.get();
            let mut rank = packet.rank.get();
            let mut relation_count = packet.relation_count.get();
            ReputationVibe::get(
                packet.vibe.get(),
                &mut affiliation,
                &mut rank,
                &mut relation_count,
                &mut relations,
                ReputationVibeNames {
                    first: &packet.first_name,
                    second: &packet.second_name,
                },
                &mut name,
            );
            packet.affiliation.set(affiliation);
            packet.rank.set(rank);
            packet.relation_count.set(relation_count);
            {
                let mut packet_relations = packet.relations.borrow_mut();
                for relation_index in 0..relations.len() {
                    packet_relations[relation_index].group = relations[relation_index].group;
                    packet_relations[relation_index].feeling = relations[relation_index].feelings;
                }
            }
            *packet.name.borrow_mut() = name.unwrap_or_default();

            let mut player = module.players.next_active_player(None);
            while let Some(current) = player {
                module
                    .client()
                    .send_set_reputation(current.get_client_id(), &packet);
                player = module.players.next_active_player(Some(&current));
            }
        } else if module.players.is_logged_in(client) {
            let packet = SetReputationPacket::new();
            packet.vibe.set(vibe);
            packet.affiliation.set(ReputationGroupId::none());
            packet.rank.set(0);
            let player_reputation_id = module.players.get(client).reputation_id.get();
            let mut attitude = packet.attitude.get();
            ReputationVibe::attitude_towards(
                packet.vibe.get(),
                player_reputation_id,
                &mut attitude,
            );
            packet.attitude.set(attitude);
            module.client().send_set_reputation(client, &packet);
        }
    }
}

#[derive(Default)]
pub struct ReputationsEnumeratorBase;

impl ReputationsEnumeratorBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ReputationsEnumerator: Any {
    fn reputations_enumerator_base(&self) -> &ReputationsEnumeratorBase;
    fn reputations_enumerator_rc(&self) -> Rc<dyn ReputationsEnumerator>;
    fn process(&self, group: ReputationGroupId) -> bool;
}
