use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::MissionKind;
use crate::content::VectorSet;
use crate::content::players::ToughnessPoint;
use crate::server::GameApi;
use crate::server::RankSource;
use crate::server::SessionSettings;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct ContentPlayerStats {
    pub this: Weak<Self>,
    pub ship_types_killed: RefCell<BTreeMap<ArchetypeId, i32>>,
    pub random_missions_completed: RefCell<BTreeMap<MissionKind, i32>>,
    pub total_time_played: Cell<f32>,
    pub systems_visited: Rc<VectorSet<SystemId>>,
    pub bases_visited: Rc<VectorSet<BaseId>>,
    pub holes_visited: Rc<VectorSet<ObjectId>>,
}

impl ContentPlayerStats {
    pub const MAX_RANK: i32 = 40;
    pub const MAX_WORTH: i32 = 999999999;
    pub const NO_NEXT_RANK: i32 = 2147483647;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship_types_killed: RefCell::new(BTreeMap::new()),
            random_missions_completed: RefCell::new(BTreeMap::new()),
            total_time_played: Cell::new(0.0),
            systems_visited: VectorSet::new(),
            bases_visited: VectorSet::new(),
            holes_visited: VectorSet::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn visit_base(&self, base: BaseId) {
        self.bases_visited.add_unique(&base);
    }
    pub fn visit_hole(&self, hole: ObjectId) {
        self.holes_visited.add_unique(&hole);
    }
    pub fn visit_system(&self, system: SystemId) {
        let mut freeport_seven = SystemId::none();
        GameApi::get_system_id(&mut freeport_seven, Some("FP7_system"));
        if system != freeport_seven {
            self.systems_visited.add_unique(&system);
        }
    }
    pub fn save(&self, file: &mut String) {
        for (r#type, count) in self.ship_types_killed.borrow().iter() {
            file.push_str(&format!("ship_type_killed = {}, {}\r\n", r#type, count));
        }
        for (r#type, count) in self.random_missions_completed.borrow().iter() {
            file.push_str(&format!(
                "rm_completed = {}, {}\r\n",
                r#type.0 as i32, count
            ));
        }

        file.push_str(&format!(
            "total_time_played = {}\r\n",
            format_fixed_6(self.total_time_played.get())
        ));

        for system in self.systems_visited.base.borrow().iter() {
            file.push_str(&format!("sys_visited = {}\r\n", system));
        }
        for base in self.bases_visited.base.borrow().iter() {
            file.push_str(&format!("base_visited = {}\r\n", base));
        }
        for hole in self.holes_visited.base.borrow().iter() {
            file.push_str(&format!("holes_visited = {}\r\n", hole));
        }
    }
    pub fn read_value(&self, ini: &mut IniReader) {
        if ini.is_value("ship_type_killed") {
            let count = ini.get_int(1);
            let r#type = ArchetypeId::new(ini.get_int(0) as u32);
            self.ship_types_killed
                .borrow_mut()
                .entry(r#type)
                .or_insert(count);
        } else if ini.is_value("rm_completed") {
            let count = ini.get_int(1);
            let r#type = MissionKind(ini.get_int(0) as u8);
            self.random_missions_completed
                .borrow_mut()
                .entry(r#type)
                .or_insert(count);
        } else if ini.is_value("total_time_played") {
            self.total_time_played.set(ini.get_float(0));
        } else if ini.is_value("sys_visited") {
            self.systems_visited
                .add_unique(&SystemId::new(ini.get_int(0) as u32));
        } else if ini.is_value("base_visited") {
            self.bases_visited
                .add_unique(&BaseId::new(ini.get_int(0) as u32));
        } else if ini.is_value("holes_visited") {
            self.holes_visited
                .add_unique(&ObjectId::new(ini.get_int(0) as u32));
        }
    }
    pub fn read_toughness_scale(ini: &mut IniReader) {
        let module = ContentModule::current();
        let mut worth: i32 = 0;
        while ini.read_header() {
            if !ini.is_header("PlayerToughnessScale") {
                continue;
            }

            while ini.read_value() {
                if ini.is_value("ptough_graph_pt") {
                    let point_rank = ini.get_int(1);
                    let mut point_worth = ini.get_int(0) as u32;
                    if point_worth < worth as u32 {
                        point_worth = worth as u32;
                    }
                    worth = point_worth as i32;
                    let capped_rank = if point_rank < ContentPlayerStats::MAX_RANK {
                        point_rank
                    } else {
                        ContentPlayerStats::MAX_RANK
                    };
                    module
                        .toughness_scale
                        .borrow_mut()
                        .push(ToughnessPoint::new(
                            point_worth,
                            if 1 < capped_rank { capped_rank } else { 1 },
                        ));
                }
            }
            break;
        }

        if SessionSettings::current().rank_source == RankSource::Worth {
            while worth < ContentPlayerStats::MAX_WORTH {
                worth = worth.wrapping_add(if 1 < worth / 8 { worth / 8 } else { 1 });
                let mut toughness_scale = module.toughness_scale.borrow_mut();
                let count = toughness_scale.len() as i32;
                toughness_scale.push(ToughnessPoint::new(worth as u32, count));
            }
        }
    }
    pub fn census_toughness_scale() -> Vec<ToughnessPoint> {
        ContentModule::current().toughness_scale.borrow().clone()
    }
    pub fn get_money_needed(worth: u32, next_worth: &mut f32, rank: u32, player_rank: i32) -> i32 {
        if rank < player_rank as u32 {
            *next_worth = 0.0;
            for point in ContentModule::current().toughness_scale.borrow().iter() {
                if point.rank == player_rank.wrapping_add(1) {
                    *next_worth = point.worth as f32;
                    break;
                }
            }
        }

        if *next_worth == 0.0 {
            return ContentPlayerStats::NO_NEXT_RANK;
        }
        let needed = *next_worth - worth as f32;
        FloatConversion::float_to_int(if 1.0 < needed { needed } else { 1.0 })
    }
}

pub(crate) fn format_fixed_6(value: f32) -> String {
    if value.is_nan() {
        return "NaN".to_string();
    }
    if value.is_infinite() {
        return if value < 0.0 {
            "-Infinity".to_string()
        } else {
            "Infinity".to_string()
        };
    }
    format!("{:.6}", value)
}
