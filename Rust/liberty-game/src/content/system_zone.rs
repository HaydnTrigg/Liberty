use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ReputationGroupId;
use crate::common::WeightedVector;
use crate::common::ZoneShape;
use crate::content::SystemPathLabel;
use crate::content::SystemPatrolPath;
use crate::content::VignetteZoneTypes;
use crate::content::ZonePopulation;
use crate::content::systems::SystemInfo;
use crate::server::space::Zones;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SystemZone {
    pub this: Weak<Self>,
    pub zone: u32,
    pub system: Rc<SystemInfo>,
    pub path: RefCell<Option<Rc<SystemPatrolPath>>>,
    pub unpopulated: Cell<bool>,
    pub is_trade_lane: Cell<bool>,
    pub lawful_missions: Cell<bool>,
    pub unlawful_missions: Cell<bool>,
    pub r#type: Cell<VignetteZoneTypes>,
    pub population: Rc<ZonePopulation>,
}

impl SystemZone {
    pub fn new(id: u32, system: Rc<SystemInfo>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            zone: id,
            system,
            path: RefCell::new(None),
            unpopulated: Cell::new(true),
            is_trade_lane: Cell::new(false),
            lawful_missions: Cell::new(false),
            unlawful_missions: Cell::new(false),
            r#type: Cell::new(VignetteZoneTypes::Open),
            population: ZonePopulation::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_radius(&self) -> f32 {
        Zones::get_radius(self.zone)
    }
    pub fn read(
        &self,
        ini: &mut IniReader,
        path_label: &Rc<SystemPathLabel>,
        read_population: bool,
    ) -> bool {
        while ini.read_value() {
            if ini.is_value("nickname") {
                if ini.value().contains("Tradelane") {
                    let mut shape = ZoneShape::default();
                    Zones::get_shape(self.zone, &mut shape);
                    if shape == ZoneShape::Box {
                        let mut size = Vector::default();
                        Zones::get_size(self.zone, &mut size);
                        if size.x * 10.0 < size.z && size.y * 10.0 < size.z {
                            self.is_trade_lane.set(true);
                        }
                    }
                } else if ini.value().contains("vignette") {
                    self.lawful_missions.set(true);
                }
            } else if ini.is_value("path_label") {
                path_label.zone.set(self.zone);
                path_label.label.set(IdString {
                    id: NicknameId::create(Some(&ini.get_string(0))),
                });
                path_label.indices.add_unique(&(ini.get_int(1) as u32));
                let mut value_index: u32 = 2;
                while !ini.is_empty(value_index) {
                    path_label
                        .indices
                        .add_unique(&(ini.get_int(value_index) as u32));
                    value_index += 1;
                }
            } else if ini.is_value("usage") {
                let mut value_index: u32 = 0;
                while !ini.is_empty(value_index) {
                    let usage = ini.get_string(value_index);
                    if eq_ignore_case(&usage, "trade") {
                        path_label.is_trade_route.set(true);
                    }
                    value_index += 1;
                }
            } else if ini.is_value("mission_eligible") || ini.is_value("faction") {
            } else if ini.is_value("density") {
                self.population.density.set(ini.get_int(0) as u32);
            } else if ini.is_value("repop_time") {
                self.population.repopulation_time.set(ini.get_float(0));
                if self.population.repopulation_time.get() <= 0.0 {
                    self.population.repopulation_time.set(1.0);
                }
            } else if ini.is_value("mission_type") {
                self.lawful_missions.set(false);
                let mut value_index: u32 = 0;
                while !ini.is_empty(value_index) {
                    let r#type = ini.get_string(value_index);
                    if eq_ignore_case(&r#type, "unlawful") {
                        self.unlawful_missions.set(true);
                    } else if eq_ignore_case(&r#type, "lawful") {
                        self.lawful_missions.set(true);
                    }
                    value_index += 1;
                }
                if !self.unlawful_missions.get() && !self.lawful_missions.get() {
                    self.lawful_missions.set(true);
                }
            } else if ini.is_value("vignette_type") {
                let r#type = ini.get_string(0);
                if eq_ignore_case(&r#type, "field") {
                    self.r#type.set(VignetteZoneTypes::Field);
                } else if eq_ignore_case(&r#type, "exclusion") {
                    self.r#type.set(VignetteZoneTypes::Exclusion);
                } else {
                    self.r#type.set(VignetteZoneTypes::Open);
                }
            } else if read_population {
                self.population.read(ini, self.system.clone(), &self.rc());
            }
        }
        if read_population {
            self.unpopulated
                .set(!self.population.populated.get() && path_label.zone.get() == 0);
        }
        !self.unpopulated.get()
            || path_label.zone.get() != 0
            || self.lawful_missions.get()
            || self.unlawful_missions.get()
    }
    pub fn get_population(&self) -> Option<Rc<WeightedVector<ReputationGroupId>>> {
        let mut table = None;
        Zones::get_population(self.zone, &mut table);
        table
    }
    pub fn required_population(&self) -> Rc<WeightedVector<ReputationGroupId>> {
        self.get_population().expect("The zone has no population.")
    }
    pub fn get_attack_weight(&self) -> f32 {
        if self.unpopulated.get() {
            return 0.0;
        }
        self.population.trade_lane_attack_weight.get()
    }
    pub fn get_ends(&self, start: &mut Vector, end: &mut Vector) {
        let mut size = Vector::default();
        Zones::get_size(self.zone, &mut size);
        let mut orientation = Matrix3::default();
        Zones::get_orientation(self.zone, &mut orientation);
        let transform = Transform::new(orientation, Zones::get_position(self.zone));
        *start = transform.rotate_translate(Vector::new(0.0, size.y * 0.5, 0.0));
        *end = transform.rotate_translate(Vector::new(0.0, size.y * -0.5, 0.0));
    }
    pub fn get_path(&self) -> Option<Rc<SystemPatrolPath>> {
        self.path.borrow().clone()
    }
}
