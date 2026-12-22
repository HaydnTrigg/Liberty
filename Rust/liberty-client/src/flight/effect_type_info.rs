use crate::flight::EffectLodType;
use crate::flight::EffectSystem;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EffectTypeInfo {
    pub this: Weak<Self>,
    pub nickname: Option<String>,
    pub priority: Cell<f32>,
    pub generic_priority: Cell<f32>,
    pub lod_type: Cell<EffectLodType>,
    pub radius: Cell<f32>,
    pub exist_offscreen: Cell<bool>,
    pub update_offscreen: Cell<bool>,
    pub run_time: Cell<f32>,
    pub draw_distance_range: RefCell<Vec<f32>>,
}

impl EffectTypeInfo {
    #[allow(clippy::too_many_arguments)]
    pub fn new_values(
        nickname: &str,
        priority: f32,
        generic_priority: f32,
        lod_type: EffectLodType,
        radius: f32,
        exist_offscreen: bool,
        update_offscreen: bool,
        run_time: f32,
        draw_distance_range: [f32; 2],
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Some(nickname.to_string()),
            priority: Cell::new(priority),
            generic_priority: Cell::new(generic_priority),
            lod_type: Cell::new(lod_type),
            radius: Cell::new(radius),
            exist_offscreen: Cell::new(exist_offscreen),
            update_offscreen: Cell::new(update_offscreen),
            run_time: Cell::new(run_time),
            draw_distance_range: RefCell::new(draw_distance_range.to_vec()),
        })
    }
    pub fn draw_distance(&self) -> f32 {
        let range = self.draw_distance_range.borrow();
        (range[1] - range[0]) * (1.0 - EffectSystem::minimum_priority()) + range[0]
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            draw_distance_range: RefCell::new(vec![0.0; 2]),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
