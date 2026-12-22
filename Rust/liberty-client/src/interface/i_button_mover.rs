use crate::common::FrameTiming;
use crate::interface::ButtonMoverState;
use crate::interface::WindowControl;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub trait IButtonMover: Any {
    fn button_mover_state(&self) -> Rc<ButtonMoverState>;
    fn moves(&self) -> Vec<Rc<IButtonMoverMove>> {
        self.button_mover_state().moves.borrow().clone()
    }
    fn elapsed(&self) -> f32 {
        self.button_mover_state().elapsed.get()
    }
    fn moving(&self) -> bool {
        self.button_mover_state().moving.get()
    }
    fn duration(&self) -> f32 {
        self.button_mover_state().duration.get()
    }
    fn move_done(&self) {}
    fn add(&self, window: &Rc<dyn WindowControl>, from: Vector, target: Vector) {
        self.button_mover_state()
            .moves
            .borrow_mut()
            .push(IButtonMoverMove::new(window.clone(), from, target));
    }
    fn begin(&self, duration: f32) {
        let state = self.button_mover_state();
        state.duration.set(duration);
        state.moving.set(true);
        state.elapsed.set(0.0);
        state.moves.borrow_mut().clear();
    }
    fn update_moves(&self) {
        let state = self.button_mover_state();
        if !state.moving.get() {
            return;
        }

        state
            .elapsed
            .set((state.elapsed.get() as f64 + FrameTiming::get_delta()) as f32);
        if state.elapsed.get() >= state.duration.get() {
            state.elapsed.set(state.duration.get());
            state.moving.set(false);
        }

        let progress = state.elapsed.get() / state.duration.get();
        for r#move in self.moves() {
            r#move
                .window
                .set_model_offset(r#move.from + (r#move.target - r#move.from) * progress);
        }

        if !state.moving.get() {
            self.move_done();
        }
    }
    fn is_active(&self) -> bool {
        self.moving()
    }
    fn finish(&self) {
        let state = self.button_mover_state();
        if !state.moving.get() {
            return;
        }

        state.moving.set(false);
        for r#move in self.moves() {
            r#move.window.set_model_offset(r#move.target);
        }
        self.move_done();
    }
}

pub struct IButtonMoverMove {
    pub this: Weak<Self>,
    pub from: Vector,
    pub target: Vector,
    pub window: Rc<dyn WindowControl>,
}

impl IButtonMoverMove {
    pub fn new(window: Rc<dyn WindowControl>, from: Vector, target: Vector) -> Rc<Self> {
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
