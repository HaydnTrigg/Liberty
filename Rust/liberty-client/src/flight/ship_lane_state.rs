use crate::flight::EffectInstance;
use crate::flight::TradeLane;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ShipLaneState {
    pub this: Weak<Self>,
    pub lane: RefCell<Option<Rc<TradeLane>>>,
    pub lane_effect: Rc<EffectInstance>,
    pub tunnel_effect: Rc<EffectInstance>,
    pub progress: Cell<ShipLaneStateLaneProgress>,
}

impl ShipLaneState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            lane: RefCell::new(None),
            lane_effect: EffectInstance::new(),
            tunnel_effect: EffectInstance::new(),
            progress: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.tunnel_effect.delete();
        self.lane_effect.delete();
    }
}

#[derive(Clone, Copy, Default)]
pub struct ShipLaneStateLaneProgress {
    pub lane_side: bool,
    pub ring_side: bool,
    pub travel_started: bool,
    pub traveling: bool,
    pub splashed: bool,
    pub entered: bool,
    pub exited: bool,
}
