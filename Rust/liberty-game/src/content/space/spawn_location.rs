use crate::content::ControlledObject;
use crate::content::SpawnObstacle;
use crate::content::space::SpawnZoneKind;
use glam::{Affine3, Vec3};
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SpawnLocation {
    pub this: Weak<Self>,
    pub nearby: bool,
    pub zone_kind: SpawnZoneKind,
    pub controller: u32,
    pub player_ship: RefCell<Option<Rc<dyn ControlledObject>>>,
    pub transform: Cell<Affine3>,
    pub velocity: Vec3,
    pub obstacles: Vec<Rc<SpawnObstacle>>,
}

impl SpawnLocation {
    pub fn new(
        nearby: bool,
        zone_kind: SpawnZoneKind,
        controller: u32,
        player_ship: Option<Rc<dyn ControlledObject>>,
        transform: Affine3,
        velocity: Vec3,
        obstacles: &[Rc<SpawnObstacle>],
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nearby,
            zone_kind,
            controller,
            player_ship: RefCell::new(player_ship),
            transform: Cell::new(transform),
            velocity,
            obstacles: obstacles.to_vec(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn player_ship(&self) -> Rc<dyn ControlledObject> {
        self.player_ship
            .borrow()
            .clone()
            .expect("The spawn location has no player ship.")
    }
    pub fn set_player_ship(&self, value: Rc<dyn ControlledObject>) {
        *self.player_ship.borrow_mut() = Some(value);
    }
}
