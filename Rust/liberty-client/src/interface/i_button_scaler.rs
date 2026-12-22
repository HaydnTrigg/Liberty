use crate::common::FrameTiming;
use crate::interface::ButtonScalerState;
use crate::interface::WindowControl;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Transform;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub trait IButtonScaler: Any {
    fn button_scaler_state(&self) -> Rc<ButtonScalerState>;
    fn scales(&self) -> Vec<Rc<IButtonScalerScale>> {
        self.button_scaler_state().scales.borrow().clone()
    }
    fn elapsed(&self) -> f32 {
        self.button_scaler_state().elapsed.get()
    }
    fn scaling(&self) -> bool {
        self.button_scaler_state().scaling.get()
    }
    fn duration(&self) -> f32 {
        self.button_scaler_state().duration.get()
    }
    fn scale_done(&self) {}
    fn add(&self, window: Option<&Rc<dyn WindowControl>>, from: f32, target: f32) {
        self.button_scaler_state()
            .scales
            .borrow_mut()
            .push(IButtonScalerScale::new(window.cloned(), from, target));
    }
    fn begin(&self, duration: f32) {
        let state = self.button_scaler_state();
        state.duration.set(duration);
        state.scaling.set(true);
        state.elapsed.set(0.0);
        state.scales.borrow_mut().clear();
    }
    fn update_scales(&self) {
        let state = self.button_scaler_state();
        if !state.scaling.get() {
            return;
        }

        state
            .elapsed
            .set((state.elapsed.get() as f64 + FrameTiming::get_delta()) as f32);
        if state.elapsed.get() >= state.duration.get() {
            state.elapsed.set(state.duration.get());
            state.scaling.set(false);
        }

        let progress = 1.0
            - ((state.elapsed.get() / state.duration.get() * MathConstants::PI).cos() + 1.0) * 0.5;
        for scale in self.scales() {
            let value = scale.from + (scale.target - scale.from) * progress;
            if let Some(instance) = scale
                .window
                .as_ref()
                .and_then(|window| window.window_control_base().object.instance())
            {
                let mut transform = Transform::from_translation(instance.transform().translation);
                transform.orientation.scale(value);
                instance.set_transform(transform);
                instance.update_joints();
            }
        }

        if !state.scaling.get() {
            self.scale_done();
        }
    }
    fn is_active(&self) -> bool {
        self.scaling()
    }
}

#[derive(Default)]
pub struct IButtonScalerScale {
    pub this: Weak<Self>,
    pub from: f32,
    pub target: f32,
    pub window: Option<Rc<dyn WindowControl>>,
}

impl IButtonScalerScale {
    pub fn new(window: Option<Rc<dyn WindowControl>>, from: f32, target: f32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            from,
            target,
            window,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
