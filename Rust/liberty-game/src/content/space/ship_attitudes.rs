use crate::GameRandom;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::content::NpcDirectives;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use crate::content::systems::SystemInfo;
use crate::server::Reputations;
use crate::server::space::SpaceObjects;
use std::rc::Rc;

pub struct ShipAttitudes;

impl ShipAttitudes {
    pub fn set_ship_attitude(
        system: &Rc<SystemInfo>,
        first_ship: ObjectId,
        second_ship: ObjectId,
        group: bool,
        mutual: bool,
        attitude: f32,
    ) {
        if !group {
            let mut first_reputation = 0;
            let mut second_reputation = 0;
            if SpaceObjects::get_reputation(first_ship, &mut first_reputation)
                && SpaceObjects::get_reputation(second_ship, &mut second_reputation)
            {
                if ContentPlayer::find_by_ship(first_ship).is_none() {
                    Reputations::set_attitude(first_reputation, second_reputation, attitude);
                }
                if mutual && ContentPlayer::find_by_ship(second_ship).is_none() {
                    Reputations::set_attitude(second_reputation, first_reputation, attitude);
                }
            }
            return;
        }
        let first_group = Self::collect_group(&system.require_ship(first_ship));
        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(second_ship, &mut r#type);
        if r#type.is_ship() {
            let second_group = Self::collect_group(&system.require_ship(second_ship));
            for first_npc in &first_group {
                for second_npc in &second_group {
                    if first_npc.is_npc_ship() {
                        Reputations::set_attitude(
                            first_npc.required_reputation().get_reputation(),
                            Self::get_npc_reputation(second_npc),
                            attitude,
                        );
                        if mutual && second_npc.is_npc_ship() {
                            Reputations::set_attitude(
                                second_npc.required_reputation().get_reputation(),
                                first_npc.required_reputation().get_reputation(),
                                attitude,
                            );
                        }
                    } else if mutual && second_npc.is_npc_ship() {
                        Reputations::set_attitude(
                            second_npc.required_reputation().get_reputation(),
                            Self::get_npc_reputation(first_npc),
                            attitude,
                        );
                    }
                }
            }
            return;
        }
        let mut second_ship_reputation = 0;
        if !SpaceObjects::get_reputation(second_ship, &mut second_ship_reputation) {
            return;
        }
        for first_npc in &first_group {
            if first_npc.is_npc_ship() {
                Reputations::set_attitude(
                    first_npc.required_reputation().get_reputation(),
                    second_ship_reputation,
                    attitude,
                );
            }
            if mutual {
                Reputations::set_attitude(
                    second_ship_reputation,
                    Self::get_npc_reputation(first_npc),
                    attitude,
                );
            }
        }
    }
    pub fn is_in_group(npc: &Rc<dyn NpcDirectives>, ship: ObjectId) -> bool {
        let Some(other) = npc.required_system().find_ship(ship) else {
            return false;
        };
        let other_leader = other.npc_directives_base().leader.get();
        if other_leader != -1 && other_leader == npc.npc_directives_base().leader.get() {
            return true;
        }
        npc.controlled_object_base().id.get() == other.controlled_object_base().id.get()
    }
    pub fn set_random_attitude(
        first_ship: ObjectId,
        second_ship: ObjectId,
        min: f32,
        max: f32,
    ) -> f32 {
        let mut first_reputation = 0;
        let mut second_reputation = 0;
        if !SpaceObjects::get_reputation(first_ship, &mut first_reputation)
            || !SpaceObjects::get_reputation(second_ship, &mut second_reputation)
        {
            return -2.0;
        }
        let mut attitude = min;
        if min != max {
            attitude = GameRandom::between(min, max);
        }
        Reputations::set_attitude(first_reputation, second_reputation, attitude);
        attitude
    }
    pub fn get_ship_attitude(
        first_ship: ObjectId,
        second_ship: ObjectId,
        attitude: &mut f32,
    ) -> bool {
        let mut first_reputation = 0;
        let mut second_reputation = 0;
        SpaceObjects::get_reputation(first_ship, &mut first_reputation);
        SpaceObjects::get_reputation(second_ship, &mut second_reputation);
        Reputations::get_attitude(first_reputation, second_reputation, attitude)
    }
    pub fn is_solar(object_id: ObjectId) -> bool {
        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(object_id, &mut r#type) && r#type.is_solar()
    }
    pub fn collect_group(npc: &Rc<dyn NpcDirectives>) -> Vec<Rc<dyn NpcDirectives>> {
        if npc.get_leader_id() == -1 {
            vec![npc.clone()]
        } else {
            NpcGroups::collect_followers(npc.get_leader_id())
        }
    }
    pub fn get_npc_reputation(npc: &Rc<dyn NpcDirectives>) -> i32 {
        if npc.is_npc_ship() {
            return npc.required_reputation().get_reputation();
        }
        let mut reputation = 0;
        SpaceObjects::get_reputation(npc.get_id(), &mut reputation);
        reputation
    }
}
