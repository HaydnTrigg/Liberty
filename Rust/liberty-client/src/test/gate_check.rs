use crate::flight::Space;
use crate::test::Autopilot;
use crate::test::TestDriver;
use liberty_engine::mathematics::Vector;
use liberty_game::common::EquippedObject;
use liberty_game::common::ObjectType;
use liberty_game::common::ai::BehaviorType;
use std::cell::Cell;

thread_local! {
    static GATE_CHECK_CHECKED: Cell<bool> = const { Cell::new(false) };
}

pub struct GateCheck;

impl GateCheck {
    const MAX_OFF_AXIS: f32 = 100.0;
    pub fn update() {
        let ship = Autopilot::find_player_ship()
            .filter(|ship| ship.equipped_object_base().control_exclusion.get().player());
        let (Some(player), Some(ship)) = (Space::get_player(), ship) else {
            GATE_CHECK_CHECKED.set(false);
            return;
        };
        let Some(behavior) = ship.get_behavior_interface() else {
            return;
        };
        if GATE_CHECK_CHECKED.get()
            || behavior.current_behavior.get() != BehaviorType::Dock
            || behavior.dock().dock_target_type.get() != ObjectType::JumpGate
        {
            return;
        }
        let Some(gate) = behavior.dock().target.get() else {
            return;
        };
        GATE_CHECK_CHECKED.set(true);
        let from = player.get_position() - gate.get_position();
        let axis = gate.get_orientation().get_k();
        let off = (from - axis * Vector::dot(from, axis)).magnitude();
        let text = format!("jumping through a gate {off:.0} m off its axis");
        TestDriver::report(&text);
        if off > Self::MAX_OFF_AXIS {
            TestDriver::finish(false, Some(&text));
        }
    }
}
