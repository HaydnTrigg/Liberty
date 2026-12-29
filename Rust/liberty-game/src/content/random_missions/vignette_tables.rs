use crate::GameRandom;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::WeightedVector;
use crate::content::ContentModule;
use crate::content::Factions;
use crate::content::ShipClasses;
use crate::content::SolarFormation;
use crate::content::SolarKind;
use crate::content::TraderCargo;
use crate::content::VectorSet;
use crate::content::random_missions::VignetteShipChoice;
use crate::content::systems::SystemInfo;
use crate::server::GameApi;
use crate::server::SessionSettings;
use crate::server::space::StarSystems;
use crate::server::space::Zones;
use glam::Vec3;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use std::cmp::Ordering;
use std::rc::Rc;

pub struct VignetteTables;

impl VignetteTables {
    pub const MAX_RANK: i32 = 25;
    pub fn get_mission_reward(difficulty: f32) -> i32 {
        let module = ContentModule::current();
        let money = module.difficulty_money.borrow();
        let mut index = 0usize;
        while index < money.len()
            && money[index]
                .0
                .partial_cmp(&difficulty)
                .is_none_or(Ordering::is_le)
        {
            index += 1;
        }
        if index == money.len() || index == 0 {
            return 0;
        }
        let (high, high_money) = money[index];
        let (low, low_money) = money[index - 1];
        TraderCargo::round_price(FloatConversion::float_to_int(
            (difficulty - low) / (high - low) * high_money.wrapping_sub(low_money) as f32
                + low_money as f32,
        ) as u32) as i32
    }
    pub fn load_rank_difficulties(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("RankAndFormationSizeToDifficulty") {
                continue;
            }
            while ini.read_value() {
                if ini.is_value("NPCRank") {
                    let rank = ini.get_int(0);
                    let module = ContentModule::current();
                    let mut table = module.rank_difficulty.borrow_mut();
                    let difficulties = table.entry(rank).or_default();
                    let mut value_index: u32 = 1;
                    while !ini.is_empty(value_index) {
                        difficulties.push(ini.get_float(value_index));
                        value_index += 1;
                    }
                }
            }
        }
    }
    pub fn pick_ship_choice(
        choice: &Rc<VignetteShipChoice>,
        difficulty: f32,
        faction: ReputationGroupId,
    ) {
        let classes = VectorSet::new();
        classes.add_unique(&ShipClasses::class_fighter());
        let mut archetypes = Vec::new();
        Factions::find_npc_ship_archetypes(faction, &classes, &mut archetypes);
        let max_rank = Self::MAX_RANK as usize;
        let mut ranks = vec![false; max_rank + 1];
        for archetype in archetypes.iter() {
            let level = archetype.level.get();
            if level > 0 && level <= Self::MAX_RANK {
                ranks[level as usize] = true;
            }
        }
        let mut sizes = vec![0i32; max_rank + 1];
        for rank in 1..=max_rank {
            sizes[rank] = -1;
            if !ranks[rank] {
                continue;
            }
            let module = ContentModule::current();
            let table = module.rank_difficulty.borrow();
            let Some(difficulties) = table.get(&(rank as i32)) else {
                continue;
            };
            for difficulty_index in 0..difficulties.len() as u32 {
                if difficulties[difficulty_index as usize] > difficulty {
                    if difficulty_index != 0 {
                        let below = difficulty - difficulties[difficulty_index as usize - 1];
                        let above = difficulties[difficulty_index as usize] - difficulty;
                        sizes[rank] = (if above < below {
                            difficulty_index + 1
                        } else {
                            difficulty_index
                        }) as i32;
                    }
                    break;
                }
            }
        }
        let choices: Rc<WeightedVector<Rc<VignetteShipChoice>>> = WeightedVector::new();
        for (rank, &size) in sizes.iter().enumerate().skip(1) {
            if size >= 1 {
                let ships = VignetteShipChoice::new_rank_count(rank as i32, size);
                let weight = if SessionSettings::current().max_players == 1 {
                    Self::single_player_size_weights()[size as usize]
                } else {
                    Self::multiplayer_size_weights()[size as usize]
                };
                choices.base.borrow_mut().push((ships, weight));
            }
        }
        let picked = choices.pick();
        if picked != -1 {
            let value = choices.base.borrow()[picked as usize].0.clone();
            choice.copy_from(&value);
        } else {
            choice.count.set(0);
        }
    }
    pub fn pick_solar_formation(kinds: &Rc<VectorSet<SolarKind>>) -> Option<Rc<SolarFormation>> {
        const MAX_CANDIDATES: usize = 64;
        let mut formations: Vec<Rc<SolarFormation>> = Vec::new();
        for formation in SolarFormation::get_all().values() {
            let required = VectorSet::new();
            let optional = VectorSet::new();
            formation.get_required_kinds(&required);
            formation.get_optional_kinds(&optional);
            let mut fits = true;
            for kind in required.base.borrow().iter() {
                if !kinds.contains(kind) {
                    fits = false;
                    break;
                }
            }
            for kind in kinds.base.borrow().iter() {
                if !fits {
                    break;
                }
                if !required.contains(kind) && !optional.contains(kind) {
                    fits = false;
                }
            }
            if fits {
                formations.push(formation.clone());
                if formations.len() == MAX_CANDIDATES {
                    break;
                }
            }
        }
        if !formations.is_empty() {
            return Some(formations[GameRandom::index(formations.len() as i32) as usize].clone());
        }
        None
    }
    pub fn get_vignette_zone(system: &Rc<SystemInfo>, position: Vec3) -> u32 {
        const MAX_ZONES: usize = 20;
        let mut zones = [0u32; MAX_ZONES];
        let mut count: u32 = 0;
        StarSystems::in_zones(
            system.get_id(),
            position,
            1.0,
            &mut zones,
            MAX_ZONES as u32,
            &mut count,
        );
        let mut zone: u32 = 0;
        let mut radius: f32 = -1.0;
        for zone_index in 0..count {
            let mut name = StringId::None;
            if Zones::get_name(zones[zone_index as usize], &mut name) && name != StringId::None {
                let zone_radius = Zones::get_radius(zones[zone_index as usize]);
                if zone_radius < radius || radius == -1.0 {
                    zone = zones[zone_index as usize];
                    radius = zone_radius;
                }
            }
        }
        if zone == 0 {
            let mut scale: f32 = 0.0;
            GameApi::get_nav_map_scale(system.get_id(), &mut scale);
            let half_width = 133333.0f32 / scale;
            let column = FloatConversion::double_to_int(
                (((position.x + half_width) / (half_width * 0.25)) as f64).floor(),
            );
            let row = FloatConversion::double_to_int(
                (((position.z + half_width) / (half_width * 0.25)) as f64).floor(),
            );
            zone = column.wrapping_mul(8).wrapping_add(row).wrapping_add(1) as u32;
        }
        zone
    }
    pub fn single_player_size_weights() -> Vec<f32> {
        vec![0.0, 0.0, 3.0, 9.0, 6.0, 2.0, 1.0, 1.0, 1.0]
    }
    pub fn multiplayer_size_weights() -> Vec<f32> {
        vec![0.0, 0.0, 2.0, 3.0, 9.0, 6.0, 4.0, 2.0, 1.0]
    }
}
