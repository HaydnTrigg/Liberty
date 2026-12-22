use crate::common::ai::DirectionPickerState;
use crate::common::ai::DirectionWeights;
use crate::common::ai::PickedDirection;
use crate::game_random::GameRandom;
use std::any::Any;
use std::rc::Rc;

pub trait IDirectionPicker: Any {
    fn direction_picker_state(&self) -> Rc<DirectionPickerState>;
    fn last_direction(&self) -> PickedDirection {
        self.direction_picker_state().last_direction.get()
    }
    fn weights(&self) -> DirectionWeights {
        self.direction_picker_state().weights.get()
    }
    fn pick_direction(&self) -> PickedDirection {
        let state = self.direction_picker_state();
        let last_direction = state.last_direction.get();
        let weights = state.weights.get();
        let left_weight = if last_direction == PickedDirection::Left {
            0.0
        } else {
            weights.left
        };
        let right_weight = if last_direction == PickedDirection::Right {
            0.0
        } else {
            weights.right
        };
        let up_weight = if last_direction == PickedDirection::Up {
            0.0
        } else {
            weights.up
        };
        let down_weight = if last_direction == PickedDirection::Down {
            0.0
        } else {
            weights.down
        };
        let draw =
            GameRandom::next_single() * (down_weight + up_weight + right_weight + left_weight);
        if draw < left_weight {
            state.last_direction.set(PickedDirection::Left);
        } else if draw < right_weight + left_weight {
            state.last_direction.set(PickedDirection::Right);
        } else if draw < up_weight + right_weight + left_weight {
            state.last_direction.set(PickedDirection::Up);
        } else {
            state.last_direction.set(PickedDirection::Down);
        }
        state.last_direction.get()
    }
}
