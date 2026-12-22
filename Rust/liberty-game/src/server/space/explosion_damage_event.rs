use crate::common::ArchetypeExplosion;
use crate::common::DamageCause;
use crate::common::ObjectId;
use liberty_engine::mathematics::Vector;
use liberty_physics::world::CollisionGroup;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ExplosionDamageEvent {
    pub this: Weak<Self>,
    pub source_id: Cell<ObjectId>,
    pub attacker_id: Cell<ObjectId>,
    pub cause: Cell<DamageCause>,
    pub position: Cell<Vector>,
    pub explosion: Rc<ArchetypeExplosion>,
    pub collision_group: Cell<CollisionGroup>,
}

impl ExplosionDamageEvent {
    pub fn new() -> Rc<Self> {
        panic!("An explosion damage event needs its explosion.")
    }
    pub fn new_explosion(explosion: Rc<ArchetypeExplosion>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            source_id: Cell::new(Default::default()),
            attacker_id: Cell::new(Default::default()),
            cause: Cell::new(DamageCause::Explosion),
            position: Cell::new(Default::default()),
            explosion,
            collision_group: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
