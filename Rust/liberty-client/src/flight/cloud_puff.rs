use crate::flight::SpaceRandom;
use liberty_engine::mathematics::Vector;
use liberty_game::GameRandom;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CloudPuff {
    pub this: Weak<Self>,
    pub position: Cell<Vector>,
    pub color: Cell<Vector>,
    pub size: Cell<f32>,
    pub shape: Cell<i32>,
    pub flash_position: Cell<Vector>,
    pub flash_up: Cell<Vector>,
    pub flash_time: Cell<f32>,
    pub flash_brightness: Cell<f32>,
    pub drift: Cell<Vector>,
    pub placed: Cell<bool>,
    pub hidden: Cell<bool>,
    pub depth: Cell<f32>,
}

impl CloudPuff {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            color: Cell::new(Default::default()),
            size: Cell::new(Default::default()),
            shape: Cell::new(Default::default()),
            flash_position: Cell::new(Default::default()),
            flash_up: Cell::new(Default::default()),
            flash_time: Cell::new(Default::default()),
            flash_brightness: Cell::new(Default::default()),
            drift: Cell::new(Default::default()),
            placed: Cell::new(Default::default()),
            hidden: Cell::new(Default::default()),
            depth: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn init(
        &self,
        position: Vector,
        radius: f32,
        color_a: Vector,
        color_b: Vector,
        weights: &[f32],
        shape_count: i32,
    ) {
        self.position.set(position);
        self.size.set(SpaceRandom::range(0.8, 1.2) * radius);
        self.color
            .set(color_a + (color_b - color_a) * GameRandom::next_single());
        self.shape.set(GameRandom::next(shape_count));
        let pick = SpaceRandom::next_fraction() as f32;
        let mut sum = 0.0f32;
        for shape_index in 0..shape_count {
            sum += weights[shape_index as usize];
            if pick < sum {
                self.shape.set(shape_index);
                break;
            }
        }
        self.depth.set(0.0);
        self.flash_time.set(-1.0);
    }
}
