use crate::common::ObjectId;
use crate::common::ZoneProperties;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use crate::server::space::SpaceObjects;
use crate::server::space::StarSystems;
use crate::server::space::Zones;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

const MAX_ZONES: usize = 8;

#[derive(Default)]
pub struct InZoneCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub inside: Cell<bool>,
    pub zone_type: Cell<ZoneProperties>,
    pub object: RefCell<String>,
    pub object_id: Cell<ObjectId>,
}

impl InZoneCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            inside: Cell::new(true),
            zone_type: Cell::new(ZoneProperties::None),
            object: RefCell::new(String::new()),
            object_id: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn object(&self) -> String {
        self.object.borrow().clone()
    }
    pub fn set_object(&self, value: String) {
        *self.object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for InZoneCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.inside.set(ini.get_bool(0));
        self.set_object(ini.get_string(1));
        if !ini.is_empty(2) {
            if eq_ignore_case(&ini.get_string(2), "OBJECT_ZONE") {
                self.zone_type.set(ZoneProperties::Density);
            } else if eq_ignore_case(&ini.get_string(2), "EXCLUSION_ZONE") {
                self.zone_type.set(ZoneProperties::Exclusion);
            } else if eq_ignore_case(&ini.get_string(2), "NEBULA_ZONE") {
                self.zone_type.set(ZoneProperties::Nebula);
            } else if eq_ignore_case(&ini.get_string(2), "DUST_ZONE") {
                self.zone_type.set(ZoneProperties::Spacedust);
            }
        }
    }
    fn test(&self, _message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none()
            || mission.required_owner_player().ship.borrow().is_none()
        {
            return false;
        }
        let object = self.object();
        self.object_id.set(mission.find_ship_id(&object));
        if !self.object_id.get().is_valid() {
            return false;
        }
        let Some(info) = mission.required_owner_player().get_system() else {
            return false;
        };
        let mut location = Vector::default();
        let mut orientation = Matrix3::default();
        if !SpaceObjects::get_location_orientation(
            self.object_id.get(),
            &mut location,
            &mut orientation,
        ) {
            return false;
        }
        let mut zones = [0u32; MAX_ZONES];
        let mut count = 0u32;
        StarSystems::in_zones(
            info.get_id(),
            location,
            0.0,
            &mut zones,
            MAX_ZONES as u32,
            &mut count,
        );
        let mut in_zone = false;
        for zone_index in 0..count {
            let mut properties = ZoneProperties::None;
            Zones::get_properties(zones[zone_index as usize], &mut properties);
            if properties.intersects(self.zone_type.get()) {
                in_zone = true;
            }
        }
        in_zone == self.inside.get()
            || (!self.inside.get() && self.zone_type.get() == ZoneProperties::None)
    }
    fn activate(&self) {
        let object = self.object();
        self.object_id
            .set(self.base.mission().find_object_id(&object));
    }
}
