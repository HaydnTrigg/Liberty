use crate::flight::ObjectDatabase;
use crate::flight::Space;
use crate::screens::Messaging;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::GeometrySphere;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::ScannerEquip;
use liberty_game::common::Ship;
use liberty_game::common::ZoneProperties;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static HUD_WARNINGS_ANOMALY_DETECTED: Cell<u32> = Cell::new(NicknameId::create(Some("anomaly_detected")));
    static HUD_WARNINGS_DANGER: Cell<u32> = Cell::new(NicknameId::create(Some("danger")));
    static HUD_WARNINGS_RADIATION_DAMAGE_DETECTED: Cell<u32> = Cell::new(NicknameId::create(Some("radiation_damage_detected")));
    static HUD_WARNINGS_MINES_DETECTED: Cell<u32> = Cell::new(NicknameId::create(Some("mines_detected")));
    static HUD_WARNINGS_VOLATILE_GASES_DETECTED: Cell<u32> = Cell::new(NicknameId::create(Some("volatile_gases_detected")));
    static HUD_WARNINGS_WARNING: Cell<u32> = Cell::new(NicknameId::create(Some("warning")));
    static HUD_WARNINGS_SENSOR_EFFICIENCY_REDUCED: Cell<u32> = Cell::new(NicknameId::create(Some("sensor_efficiency_reduced")));
    static HUD_WARNINGS_INCREASED_DRAG_DETECTED: Cell<u32> = Cell::new(NicknameId::create(Some("increased_drag_detected")));
    static HUD_WARNINGS_IN_RADIATION: Cell<bool> = Cell::new(Default::default());
    static HUD_WARNINGS_STATE: Rc<HudWarningsState> = HudWarnings::initial_state();
}

pub struct HudWarnings;

impl HudWarnings {
    pub const WARNING_INTERVAL: f32 = 2.0;
    pub const ZONE_RADIUS: f32 = 25.0;
    pub const ANOMALY_RANGE_SQUARED: f32 = 4000000.0;
    pub fn anomaly_detected() -> u32 {
        HUD_WARNINGS_ANOMALY_DETECTED.with(Cell::get)
    }
    pub fn set_anomaly_detected(value: u32) {
        HUD_WARNINGS_ANOMALY_DETECTED.with(|cell| cell.set(value));
    }
    pub fn danger() -> u32 {
        HUD_WARNINGS_DANGER.with(Cell::get)
    }
    pub fn set_danger(value: u32) {
        HUD_WARNINGS_DANGER.with(|cell| cell.set(value));
    }
    pub fn radiation_damage_detected() -> u32 {
        HUD_WARNINGS_RADIATION_DAMAGE_DETECTED.with(Cell::get)
    }
    pub fn set_radiation_damage_detected(value: u32) {
        HUD_WARNINGS_RADIATION_DAMAGE_DETECTED.with(|cell| cell.set(value));
    }
    pub fn mines_detected() -> u32 {
        HUD_WARNINGS_MINES_DETECTED.with(Cell::get)
    }
    pub fn set_mines_detected(value: u32) {
        HUD_WARNINGS_MINES_DETECTED.with(|cell| cell.set(value));
    }
    pub fn volatile_gases_detected() -> u32 {
        HUD_WARNINGS_VOLATILE_GASES_DETECTED.with(Cell::get)
    }
    pub fn set_volatile_gases_detected(value: u32) {
        HUD_WARNINGS_VOLATILE_GASES_DETECTED.with(|cell| cell.set(value));
    }
    pub fn warning() -> u32 {
        HUD_WARNINGS_WARNING.with(Cell::get)
    }
    pub fn set_warning(value: u32) {
        HUD_WARNINGS_WARNING.with(|cell| cell.set(value));
    }
    pub fn sensor_efficiency_reduced() -> u32 {
        HUD_WARNINGS_SENSOR_EFFICIENCY_REDUCED.with(Cell::get)
    }
    pub fn set_sensor_efficiency_reduced(value: u32) {
        HUD_WARNINGS_SENSOR_EFFICIENCY_REDUCED.with(|cell| cell.set(value));
    }
    pub fn increased_drag_detected() -> u32 {
        HUD_WARNINGS_INCREASED_DRAG_DETECTED.with(Cell::get)
    }
    pub fn set_increased_drag_detected(value: u32) {
        HUD_WARNINGS_INCREASED_DRAG_DETECTED.with(|cell| cell.set(value));
    }
    pub fn static_in_radiation() -> bool {
        HUD_WARNINGS_IN_RADIATION.with(Cell::get)
    }
    pub fn set_static_in_radiation(value: bool) {
        HUD_WARNINGS_IN_RADIATION.with(|cell| cell.set(value));
    }
    fn initial_state() -> Rc<HudWarningsState> {
        HudWarningsState::new()
    }
    pub fn state() -> Rc<HudWarningsState> {
        HUD_WARNINGS_STATE.with(Clone::clone)
    }
    pub fn update(delta_time: f32) {
        Self::state().update(delta_time);
    }
    pub fn in_radiation() -> bool {
        Self::static_in_radiation()
    }
}

#[derive(Default)]
pub struct HudWarningsState {
    pub this: Weak<Self>,
    pub anomaly_id: Cell<ObjectId>,
    pub last_zone_flags: Cell<ZoneProperties>,
    pub time_since_zone_check: Cell<f32>,
}

impl HudWarningsState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            anomaly_id: Cell::new(Default::default()),
            last_zone_flags: Cell::new(Default::default()),
            time_since_zone_check: Cell::new(2.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reset(&self) {
        self.anomaly_id.set(ObjectId::none());
        self.last_zone_flags.set(ZoneProperties::None);
        self.time_since_zone_check
            .set(HudWarnings::WARNING_INTERVAL);
    }
    pub fn entered(&self, zone_flags: ZoneProperties, hazard_flag: ZoneProperties) -> bool {
        (zone_flags & hazard_flag) != ZoneProperties::None
            && (self.last_zone_flags.get() & hazard_flag) == ZoneProperties::None
    }
    pub fn update(&self, delta_time: f32) {
        let Some(player) = Space::get_player().filter(|player| {
            !player.is_vanished()
                && player
                    .required_common_object()
                    .as_simple_object()
                    .expect("Specified cast is not valid.")
                    .get_hit_points()
                    != 0.0
        }) else {
            self.reset();
            HudWarnings::set_static_in_radiation(false);
            return;
        };

        let position = player.get_position();
        let ship = player
            .required_common_object()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.");

        let mut close = false;
        if let Some(scanner) = ship
            .equipped_object_base()
            .equip_manager
            .find_first(EquipType::Scanner)
        {
            let list = scanner
                .downcast::<ScannerEquip>()
                .expect("Specified cast is not valid.")
                .scan_list
                .clone();
            for entry_index in 0..list.count.get() {
                let Some(other) = list.objects[entry_index as usize].get() else {
                    continue;
                };
                let mut r#type = ObjectType::None;
                if other.query_object_type(&mut r#type) != ObjectResult::Ok
                    || r#type != ObjectType::JumpHole
                {
                    continue;
                }
                let offset = other.get_position() - position;
                if offset.x * offset.x + offset.y * offset.y + offset.z * offset.z
                    < HudWarnings::ANOMALY_RANGE_SQUARED
                {
                    close = true;
                    let id = other.get_id();
                    if self.anomaly_id.get() != id {
                        self.anomaly_id.set(id);
                        Messaging::say(HudWarnings::anomaly_detected());
                    }
                }
            }
        }
        if !close {
            self.anomaly_id.set(ObjectId::none());
        }

        if ship.is_using_tradelane() {
            return;
        }

        self.time_since_zone_check
            .set(self.time_since_zone_check.get() + delta_time);
        if self.time_since_zone_check.get() < HudWarnings::WARNING_INTERVAL {
            return;
        }

        let system = ObjectDatabase::instance().required_system();
        let mut sphere = GeometrySphere::new();
        sphere.center = position;
        sphere.radius = HudWarnings::ZONE_RADIUS;
        let zone_flags = system.get_zone_properties(sphere);
        if zone_flags != self.last_zone_flags.get() {
            let in_atmosphere = ship.atmosphere_solar.borrow().is_some();
            if (zone_flags & ZoneProperties::Damage) != ZoneProperties::None {
                if !in_atmosphere {
                    HudWarnings::set_static_in_radiation(true);
                }
            } else {
                HudWarnings::set_static_in_radiation(false);
            }

            if self.entered(zone_flags, ZoneProperties::Damage) {
                if !in_atmosphere {
                    Messaging::say(HudWarnings::danger());
                    Messaging::say(HudWarnings::radiation_damage_detected());
                }
            } else if self.entered(zone_flags, ZoneProperties::Mines) {
                Messaging::say(HudWarnings::danger());
                Messaging::say(HudWarnings::mines_detected());
            } else if self.entered(zone_flags, ZoneProperties::VolatileGases) {
                Messaging::say(HudWarnings::danger());
                Messaging::say(HudWarnings::volatile_gases_detected());
            } else if self.entered(zone_flags, ZoneProperties::Interference) {
                Messaging::say(HudWarnings::warning());
                Messaging::say(HudWarnings::sensor_efficiency_reduced());
            } else if self.entered(zone_flags, ZoneProperties::Drag) {
                Messaging::say(HudWarnings::warning());
                Messaging::say(HudWarnings::increased_drag_detected());
            }
        }
        self.last_zone_flags.set(zone_flags);
        self.time_since_zone_check.set(0.0);
    }
}
