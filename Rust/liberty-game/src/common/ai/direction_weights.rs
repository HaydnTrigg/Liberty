use crate::common::ai::PickedDirection;

#[derive(Clone, Copy, Default, PartialEq)]
pub struct DirectionWeights {
    pub left: f32,
    pub right: f32,
    pub up: f32,
    pub down: f32,
}

impl DirectionWeights {
    pub fn new(left: f32, right: f32, up: f32, down: f32) -> Self {
        Self {
            left,
            right,
            up,
            down,
        }
    }
    pub fn left(&self) -> f32 {
        self.left
    }
    pub fn set_left(&mut self, value: f32) {
        self.left = value;
    }
    pub fn right(&self) -> f32 {
        self.right
    }
    pub fn set_right(&mut self, value: f32) {
        self.right = value;
    }
    pub fn up(&self) -> f32 {
        self.up
    }
    pub fn set_up(&mut self, value: f32) {
        self.up = value;
    }
    pub fn down(&self) -> f32 {
        self.down
    }
    pub fn set_down(&mut self, value: f32) {
        self.down = value;
    }
    pub fn set(&mut self, direction: PickedDirection, value: f32) {
        match direction {
            PickedDirection::Left => self.left = value,
            PickedDirection::Right => self.right = value,
            PickedDirection::Up => self.up = value,
            PickedDirection::Down => self.down = value,
            PickedDirection::None => {}
        }
    }
}
