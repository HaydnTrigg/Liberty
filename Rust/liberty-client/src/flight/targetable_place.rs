use glam::Vec3;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TargetablePlace {
    pub this: Weak<Self>,
    pub r#type: Cell<ObjectType>,
    pub position: Cell<Vec3>,
    pub world_position: Cell<Vec3>,
    pub id: Cell<ObjectId>,
    pub radius: Cell<f32>,
    pub under_mouse: Cell<bool>,
    pub distance: Cell<f32>,
    pub listed: Cell<bool>,
    pub on_screen: Cell<bool>,
    pub player_ship: Cell<bool>,
    pub in_system: Cell<bool>,
    pub objective: Cell<bool>,
    pub waypoint: Cell<bool>,
}

impl TargetablePlace {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            in_system: Cell::new(true),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
