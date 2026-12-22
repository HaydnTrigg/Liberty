use crate::common::FrameTiming;
use crate::common::OpenGl;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::ScrollArrow;
use crate::interface::UIScroll;
use crate::interface::UIScrollBase;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct UICycle {
    pub this: Weak<Self>,
    pub base: UIScrollBase,
}

impl UICycle {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIScrollBase::new(),
        })
    }
    fn step_repeat(&self) {
        let base = &self.base;
        if base.discrete.get() {
            base.maximum.set(base.maximum.get() - 1.0);
        }
        self.clamp();
        if base.discrete.get() {
            base.maximum.set(base.maximum.get() + 1.0);
        }
        self.layout();
        self.notify();
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LinkTree<dyn Window3D> for UICycle {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UICycle {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::window_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::ui_scroll_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::ui_scroll_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::interface::ui_scroll_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        crate::interface::ui_scroll_update(self)
    }
    fn on_mouse_over(&self, mouse: Vector) {
        crate::interface::ui_scroll_on_mouse_over(self, mouse)
    }
    fn on_mouse_leave(&self, mouse: Vector) {
        crate::interface::ui_scroll_on_mouse_leave(self, mouse)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        let base = &self.base;
        if !base.enabled.get() || mouse_event.key.get() != KeyMap::KEY_BUTTON0 {
            return false;
        }

        let point = self.to_plane(WindowManager::mouse_position());

        base.repeat.set(ScrollArrow::None);
        if !self.on_bar(point) {
            return self.on_mouse_button_own(mouse_event);
        }

        if mouse_event.r#type.get() == WindowEventType::Pressed {
            if base.up_arrow.contains(point) {
                base.repeat.set(ScrollArrow::Up);
                base.scroll_position
                    .set(base.scroll_position.get() - base.step.get());
            } else if base.down.contains(point) {
                base.repeat.set(ScrollArrow::Down);
                base.scroll_position
                    .set(base.scroll_position.get() + base.step.get());
            } else {
                return true;
            }

            base.repeat_delay.set(UIScrollBase::FIRST_REPEAT_DELAY);
            self.step_repeat();
        }
        true
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        let base = &self.base;
        OpenGl::begin_flat_draw(self.window3_d_base().transform.get());

        if base.horizontal.get() {
            self.draw_side_arrow(&base.down, true, false);
            self.draw_side_arrow(&base.up_arrow, true, true);
        } else {
            self.draw_arrow(&base.down, true, false);
            self.draw_arrow(&base.up_arrow, true, true);
        }

        let repeat = base.repeat.get();
        if repeat == ScrollArrow::None {
            return;
        }

        if base.repeat_delay.get() < 0.0 {
            if repeat == ScrollArrow::Up || repeat == ScrollArrow::Down {
                let step = if repeat == ScrollArrow::Down {
                    base.step.get()
                } else {
                    -base.step.get()
                };
                base.scroll_position.set(base.scroll_position.get() + step);
                self.step_repeat();
            }
            base.repeat_delay.set(UIScrollBase::REPEAT_INTERVAL);
        } else {
            base.repeat_delay
                .set(base.repeat_delay.get() - FrameTiming::get_delta() as f32);
        }
    }
}

impl WindowControl for UICycle {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        crate::interface::ui_scroll_set_model_offset(self, offset)
    }
    fn set_scroll_range(&self, first: i32, last: i32) {
        crate::interface::ui_scroll_set_scroll_range(self, first, last)
    }
    fn set_scroll_position(&self, position: i32) {
        crate::interface::ui_scroll_set_scroll_position(self, position)
    }
    fn get_scroll_position(&self) -> i32 {
        crate::interface::ui_scroll_get_scroll_position(self)
    }
}

impl UIScroll for UICycle {
    fn ui_scroll_base(&self) -> &UIScrollBase {
        &self.base
    }
    fn ui_scroll_rc(&self) -> Rc<dyn UIScroll> {
        self.rc()
    }
}

impl IDataViewOwner for UICycle {}
