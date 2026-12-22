use crate::flight::HudStatus;
use crate::flight::Space;
use liberty_engine::mathematics::Vector;
use liberty_game::common::EngineEquip;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::Ship;
use liberty_game::common::SpaceObject;
use liberty_game::common::StrafeDirection;
use liberty_game::common::ai::BehaviorManager;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static PLAYER_CONTROLS_THROTTLE: Cell<f32> = Cell::new(Default::default());
}

pub struct PlayerControls;

impl PlayerControls {
    pub fn static_throttle() -> f32 {
        PLAYER_CONTROLS_THROTTLE.with(Cell::get)
    }
    pub fn set_static_throttle(value: f32) {
        PLAYER_CONTROLS_THROTTLE.with(|cell| cell.set(value));
    }
    pub fn set_direction(x: f32, y: f32, z: f32) {
        if (x != 0.0 || y != 0.0)
            && HudStatus::with_instance(|cell| cell.borrow().clone())
                .is_some_and(|status| status.turret_view.get() || status.rear_view.get())
        {
            return;
        }
        if let Some(manager) = Self::player_behavior_manager() {
            manager.update_current_behavior_direction(Vector::new(x, y, z));
        }
    }
    pub fn reset_direction() {
        if let Some(manager) = Self::player_behavior_manager() {
            manager.reset_current_behavior_direction();
        }
    }
    pub fn set_afterburner(engaged: bool) {
        if let Some(manager) = Self::player_behavior_manager() {
            manager.update_current_behavior_afterburner(engaged);
        }
    }
    pub fn set_auto_level(enabled: bool) {
        if let Some(manager) = Self::player_behavior_manager() {
            manager.update_current_behavior_auto_level(enabled);
        }
    }
    pub fn set_auto_avoidance(enabled: bool) {
        if let Some(manager) = Self::player_behavior_manager() {
            manager.update_current_behavior_auto_avoidance(enabled);
        }
    }
    pub fn set_brake_reverse(engaged: bool) {
        if let Some(manager) = Self::player_behavior_manager() {
            manager.update_current_behavior_brake_reverse(engaged);
        }
    }
    pub fn set_cruise(engaged: bool) {
        if let Some(manager) = Self::player_behavior_manager() {
            manager.update_current_behavior_cruise(engaged);
        }
    }
    pub fn set_engine_engaged(engaged: bool) {
        if let Some(manager) = Self::player_behavior_manager() {
            manager.update_current_behavior_engage_engine(engaged);
        }
    }
    pub fn strafe_burst(direction: StrafeDirection) {
        if let Some(manager) = Self::player_behavior_manager() {
            manager.update_current_behavior_slide_strafe_burst(direction);
        }
    }
    pub fn get_throttle() -> f32 {
        let Some(player) = Space::get_player() else {
            return 0.0;
        };
        let mut throttle = Self::static_throttle();
        player.get_throttle(&mut throttle);
        Self::set_static_throttle(throttle);
        throttle
    }
    pub fn set_throttle(value: f32) {
        let throttle = value.clamp(-1.0, 1.0);
        Self::set_static_throttle(throttle);

        if let Some(manager) = Self::player_behavior_manager() {
            manager.update_current_behavior_throttle(throttle);
        }
        if Self::static_throttle() == 0.0 {
            Self::set_cruise(false);
        }
    }
    pub fn is_cruise_engaged() -> bool {
        Self::player_engine().is_some_and(|engine| engine.is_cruise_engaged())
    }
    pub fn is_engine_active() -> bool {
        Self::player_engine().is_some_and(|engine| engine.is_active())
    }
    pub fn set_turn_sensitivity(value: f32) {
        let ship = Space::get_player()
            .and_then(|player| ReadOnlySpaceObject::get_common_object(&*player))
            .and_then(|object| object.downcast::<Ship>());
        if let Some(behavior) = ship.and_then(|ship| ship.get_behavior_interface()) {
            behavior.set_turn_sensitivity(value);
        }
    }
    pub fn player_behavior_manager() -> Option<Rc<BehaviorManager>> {
        let player = Space::get_player().map(|player| player as Rc<dyn SpaceObject>);
        BehaviorManager::get_or_create(player.as_ref())
    }
    pub fn player_engine() -> Option<Rc<EngineEquip>> {
        let ship = Space::get_player()
            .and_then(|player| ReadOnlySpaceObject::get_common_object(&*player))
            .and_then(|object| object.downcast::<Ship>())?;
        EngineEquip::cast(
            ship.equipped_object_base()
                .equip_manager
                .find_first(EquipType::Engine)
                .as_ref(),
        )
    }
}
