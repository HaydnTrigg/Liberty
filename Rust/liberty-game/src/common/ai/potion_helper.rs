use crate::common::ClientId;
use crate::common::ReadOnlySpaceObject;
use crate::common::SpaceObject;
use crate::common::SubObjectIds;
use crate::common::ai::PotionStage;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct PotionHelperBase {
    pub stage: Cell<PotionStage>,
    pub cargo_id: Cell<u16>,
    pub count: Cell<i32>,
    pub pre_delay: Cell<f32>,
    pub post_delay: Cell<f32>,
    pub at_damage_percent: Cell<f32>,
    pub stage_time: Cell<f32>,
}

impl PotionHelperBase {
    pub fn new() -> Self {
        Self {
            cargo_id: Cell::new(SubObjectIds::NONE),
            pre_delay: Cell::new(2.0),
            post_delay: Cell::new(5.0),
            at_damage_percent: Cell::new(0.35),
            ..Default::default()
        }
    }
}

pub trait PotionHelper: Any {
    fn potion_helper_base(&self) -> &PotionHelperBase;
    fn potion_helper_rc(&self) -> Rc<dyn PotionHelper>;
    fn get_level(&self, ship: &Rc<dyn ReadOnlySpaceObject>) -> f32;
    fn update(&self, delta_time: f32, ship: &Rc<dyn SpaceObject>) {
        if ship.is_player() {
            return;
        }

        let base = self.potion_helper_base();
        base.stage_time.set(base.stage_time.get() + delta_time);
        match base.stage.get() {
            PotionStage::Waiting => {
                if base.count.get() > 0
                    && self.get_level(&(ship.clone() as Rc<dyn ReadOnlySpaceObject>))
                        <= base.at_damage_percent.get()
                {
                    base.stage_time.set(0.0);
                    base.stage.set(PotionStage::Using);
                }
            }
            PotionStage::Using => {
                if base.stage_time.get() >= base.pre_delay.get() {
                    ship.use_item(base.cargo_id.get(), 1, ClientId::local());
                    base.stage_time.set(0.0);
                    base.stage.set(PotionStage::Pausing);
                }
            }
            PotionStage::Pausing => {
                if base.stage_time.get() >= base.post_delay.get() {
                    base.stage.set(PotionStage::Waiting);
                    base.stage_time.set(0.0);
                }
            }
        }
    }
}
