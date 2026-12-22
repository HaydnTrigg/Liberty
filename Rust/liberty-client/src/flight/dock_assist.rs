use crate::ClientMain;
use crate::flight::ClientGameObject;
use crate::flight::ClientShip;
use crate::flight::HudManeuvers;
use crate::flight::Space;
use crate::flight::client_game_object::ClientObjectCast;
use crate::flight::same_client_object;
use crate::screens::Player;
use liberty_game::common::BaseId;
use liberty_game::common::DockCancelReason;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameMode;
use liberty_game::common::ObjectId;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::SpaceObject;
use liberty_game::common::ai::BehaviorType;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static DOCK_ASSIST_ENABLED: Cell<bool> = const { Cell::new(true) };
    static DOCK_ASSIST_STATION: Cell<ObjectId> = Cell::new(Default::default());
    static DOCK_ASSIST_WAITED: Cell<f32> = Cell::new(Default::default());
    static DOCK_ASSIST_TOUCHED: Cell<bool> = Cell::new(Default::default());
}

pub struct DockAssist;

impl DockAssist {
    pub fn enabled() -> bool {
        DOCK_ASSIST_ENABLED.with(Cell::get)
    }
    pub fn set_enabled(value: bool) {
        DOCK_ASSIST_ENABLED.with(|cell| cell.set(value));
    }
    const TOUCH_TIME: f32 = 30.0;
    const NEAR_TIME: f32 = 60.0;
    const NEAR_DISTANCE: f32 = 1000.0;
    fn station() -> ObjectId {
        DOCK_ASSIST_STATION.with(Cell::get)
    }
    fn set_station(value: ObjectId) {
        DOCK_ASSIST_STATION.with(|cell| cell.set(value));
    }
    fn waited() -> f32 {
        DOCK_ASSIST_WAITED.with(Cell::get)
    }
    fn set_waited(value: f32) {
        DOCK_ASSIST_WAITED.with(|cell| cell.set(value));
    }
    fn touched() -> bool {
        DOCK_ASSIST_TOUCHED.with(Cell::get)
    }
    fn set_touched(value: bool) {
        DOCK_ASSIST_TOUCHED.with(|cell| cell.set(value));
    }
    pub fn note_collision(first: &Rc<dyn ClientGameObject>, second: &Rc<dyn ClientGameObject>) {
        let player = Space::get_player();
        if Self::station() != ObjectId::none()
            && (same_client_object(Some(first), player.as_ref())
                && second.get_id() == Self::station()
                || same_client_object(Some(second), player.as_ref())
                    && first.get_id() == Self::station())
        {
            Self::set_touched(true);
        }
    }
    pub fn update(delta: f32) {
        let touched = Self::touched();
        Self::set_touched(false);

        let ship = Space::get_player().and_then(|player| player.as_client::<ClientShip>());
        let manager = ship
            .as_ref()
            .and_then(|ship| ship.get_common_ship())
            .and_then(|ship| ship.get_behavior_interface());
        let dock = manager
            .filter(|manager| manager.current_behavior.get() == BehaviorType::Dock)
            .map(|manager| manager.dock());
        let station = dock.as_ref().and_then(|dock| dock.target.get());
        let (Some(ship), Some(dock), Some(station)) = (ship, dock, station) else {
            Self::set_station(ObjectId::none());
            return;
        };
        if !Self::enabled()
            || !GameMode::is_single_player()
            || ship.landing.get()
            || Self::station() != ObjectId::none() && station.get_id() != Self::station()
        {
            Self::set_station(ObjectId::none());
            return;
        }

        let mut base_id = BaseId::none();
        station.get_dock_target(&mut base_id);
        if Self::station() == ObjectId::none() {
            if dock.requested.get() && dock.dock_index.get() >= 0 && base_id != BaseId::none() {
                Self::set_station(station.get_id());
                Self::set_waited(0.0);
            }
            return;
        }

        if dock.dock_index.get() < 0 {
            return;
        }

        Self::set_waited(Self::waited() + delta);
        let position = ship.get_position();
        let near = (position - station.get_position()).magnitude() <= Self::NEAR_DISTANCE
            || (position - dock.dock_position.get()).magnitude() <= Self::NEAR_DISTANCE;
        if Self::waited() >= Self::TOUCH_TIME && touched
            || Self::waited() >= Self::NEAR_TIME && near
        {
            Log::notice(&format!(
                "dock assist: docked after {:.0} s, {}",
                Self::waited(),
                if touched {
                    "touching the station"
                } else {
                    "near it"
                }
            ));
            Self::set_waited(f32::NEG_INFINITY);
            ClientMain::server().dock(base_id, Player::client_id());
        } else if Self::waited() >= Self::NEAR_TIME {
            Log::notice("dock assist: dock canceled");
            Self::set_station(ObjectId::none());
            HudManeuvers::required().start_maneuver(BehaviorType::FreeFlight, false);
            ship.request_dock_cancel(DockCancelReason::GaveUp);
        }
    }
}
