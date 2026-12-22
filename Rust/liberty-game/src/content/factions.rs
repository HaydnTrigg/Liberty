use crate::GameRandom;
use crate::common::ReputationGroupId;
use crate::common::WeightedVector;
use crate::content::Attitude;
use crate::content::ContentModule;
use crate::content::NpcShipArchetype;
use crate::content::ReputationScale;
use crate::content::ShipClasses;
use crate::content::VectorSet;
use crate::content::VectorSets;
use crate::content::random_missions::FactionProperties;
use crate::server::Reputations;
use std::rc::Rc;

pub struct Factions;

fn find_archetype(ship: u32) -> Option<Rc<NpcShipArchetype>> {
    let module = ContentModule::current();
    let archetypes = module.npc_ship_archetypes.borrow();
    NpcShipArchetype::find(ship, &archetypes)
}

impl Factions {
    pub fn find_hostile(
        factions: &[(ReputationGroupId, f32)],
        reputation: i32,
        hostile: &mut Vec<(ReputationGroupId, f32)>,
    ) {
        hostile.clear();
        for &(faction, weight) in factions {
            if Self::get_attitude_reputation_id(faction, reputation) == Attitude::Hostile {
                hostile.push((faction, weight));
            }
        }
    }
    pub fn find_in_zone(
        population: &Rc<WeightedVector<ReputationGroupId>>,
        factions: &Rc<VectorSet<ReputationGroupId>>,
        candidates: &mut Vec<(ReputationGroupId, f32)>,
    ) {
        for &(faction, weight) in population.base.borrow().iter() {
            if factions.base.borrow().contains(&faction) {
                candidates.push((faction, weight));
            }
        }
    }
    pub fn get_attitude(group: ReputationGroupId, other: ReputationGroupId) -> Attitude {
        let mut reputation = 0.0f32;
        Reputations::get_reputation_group_other_feelings(group, other, &mut reputation);
        Self::attitude_of(reputation)
    }
    pub fn get_attitude_reputation_id(group: ReputationGroupId, reputation_id: i32) -> Attitude {
        let mut reputation = 0.0f32;
        Reputations::get_reputation_group_feelings(reputation_id, group, &mut reputation);
        Self::attitude_of(reputation)
    }
    pub fn get_hostile_to_share(
        factions: &Rc<WeightedVector<ReputationGroupId>>,
        group: ReputationGroupId,
    ) -> f32 {
        let entries = factions.base.borrow().clone();
        if entries.is_empty() {
            return 0.0;
        }
        let mut hostile_weight = 0.0f32;
        let mut total_weight = 0.0f32;
        for (faction, weight) in entries {
            if Self::get_attitude(faction, group) == Attitude::Hostile {
                hostile_weight += weight;
            }
            total_weight += weight;
        }
        let scale = 1.0 / total_weight;
        scale * hostile_weight
    }
    fn groups() -> Vec<ReputationGroupId> {
        FactionProperties::get_groups().base.borrow().clone()
    }
    pub fn find_with_ships(
        ships: &Rc<VectorSet<u32>>,
        factions: &Rc<VectorSet<ReputationGroupId>>,
    ) {
        factions.base.borrow_mut().clear();
        for group in Self::groups() {
            let Some(properties) = FactionProperties::find(group) else {
                continue;
            };
            let mut has_all_ships = true;
            for ship in ships.base.borrow().iter() {
                if !properties.npc_ships.borrow().contains(ship) {
                    has_all_ships = false;
                    break;
                }
            }
            if has_all_ships {
                factions.add_unique(&group);
            }
        }
    }
    pub fn find_with_class(
        classes: &Rc<VectorSet<u32>>,
        factions: &Rc<VectorSet<ReputationGroupId>>,
    ) {
        factions.base.borrow_mut().clear();
        for group in Self::groups() {
            let Some(properties) = FactionProperties::find(group) else {
                continue;
            };
            let ships = properties.npc_ships.borrow().clone();
            for ship in ships {
                let archetype = find_archetype(ship);
                if let Some(archetype) = archetype
                    && !VectorSets::intersection(classes, &archetype.npc_class)
                        .base
                        .borrow()
                        .is_empty()
                {
                    factions.add_unique(&group);
                    break;
                }
            }
        }
    }
    pub fn find_with_classes(
        classes: &Rc<VectorSet<u32>>,
        factions: &Rc<VectorSet<ReputationGroupId>>,
    ) {
        factions.base.borrow_mut().clear();
        for group in Self::groups() {
            let Some(properties) = FactionProperties::find(group) else {
                continue;
            };
            let ships = properties.npc_ships.borrow().clone();
            for ship in ships {
                if Self::has_ship_classes(classes, find_archetype(ship).as_ref()) {
                    factions.add_unique(&group);
                    break;
                }
            }
        }
    }
    pub fn has_ship_classes(
        classes: &Rc<VectorSet<u32>>,
        archetype: Option<&Rc<NpcShipArchetype>>,
    ) -> bool {
        let Some(archetype) = archetype else {
            return false;
        };
        let class_list = classes.base.borrow().clone();
        for ship_class in class_list {
            match ShipClasses::find(ship_class) {
                None => {
                    if archetype.npc_class.base.borrow().contains(&ship_class) {
                        continue;
                    }
                    let properties = VectorSet::<u32>::new();
                    ShipClasses::get(archetype.ship_archetype.get(), &properties);
                    if !properties.base.borrow().contains(&ship_class) {
                        return false;
                    }
                }
                Some(members) => {
                    let has_member = members
                        .base
                        .borrow()
                        .iter()
                        .any(|member| archetype.npc_class.base.borrow().contains(member));
                    if !has_member {
                        return false;
                    }
                }
            }
        }
        true
    }
    pub fn has_ship_class(faction: ReputationGroupId, classes: &Rc<VectorSet<u32>>) -> bool {
        let Some(properties) = FactionProperties::find(faction) else {
            return false;
        };
        let ships = properties.npc_ships.borrow().clone();
        for ship in ships {
            let Some(archetype) = find_archetype(ship) else {
                continue;
            };
            for ship_class in classes.base.borrow().iter() {
                if archetype.npc_class.base.borrow().contains(ship_class) {
                    return true;
                }
            }
        }
        false
    }
    pub fn find_npc_ship_archetypes(
        faction: ReputationGroupId,
        classes: &Rc<VectorSet<u32>>,
        archetypes: &mut Vec<Rc<NpcShipArchetype>>,
    ) {
        archetypes.clear();
        let Some(properties) = FactionProperties::find(faction) else {
            return;
        };
        let ships = properties.npc_ships.borrow().clone();
        for ship in ships {
            let archetype = find_archetype(ship);
            if Self::has_ship_classes(classes, archetype.as_ref()) {
                archetypes.push(archetype.expect("The archetype has the ship classes."));
            }
        }
    }
    pub fn pick_npc_ship_archetype(
        faction: ReputationGroupId,
        classes: &Rc<VectorSet<u32>>,
        level: i32,
    ) -> Option<Rc<NpcShipArchetype>> {
        let mut nearest: Option<Rc<NpcShipArchetype>> = None;
        let mut archetypes = Vec::new();
        if FactionProperties::find(faction).is_some() {
            Self::find_npc_ship_archetypes(faction, classes, &mut archetypes);
            if level > 0 {
                for archetype in &archetypes {
                    let closer = match &nearest {
                        None => true,
                        Some(nearest) => {
                            level.wrapping_sub(archetype.get_level()).wrapping_abs()
                                < level.wrapping_sub(nearest.get_level()).wrapping_abs()
                        }
                    };
                    if closer {
                        nearest = Some(archetype.clone());
                    }
                }
                archetypes.retain(|candidate| {
                    !(candidate.get_level() < level - 1 || candidate.get_level() > level + 1)
                });
            }
            if archetypes.is_empty()
                && let Some(nearest) = &nearest
            {
                archetypes.push(nearest.clone());
            }
        }
        if !archetypes.is_empty() {
            Some(archetypes[GameRandom::element_index(&archetypes) as usize].clone())
        } else {
            nearest
        }
    }
    fn attitude_of(reputation: f32) -> Attitude {
        if reputation >= ReputationScale::NEUTRAL_MAXIMUM {
            return Attitude::Friendly;
        }
        if reputation > ReputationScale::NEUTRAL_MINIMUM {
            Attitude::Neutral
        } else {
            Attitude::Hostile
        }
    }
}
