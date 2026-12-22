use crate::interface::BaseRichTextWindow;
use crate::interface::BaseRichTextWindowBase;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UIFastTable;
use crate::interface::UIFastTableBase;
use crate::interface::UIScroll;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::base_rich_text_window_handle_command;
use crate::interface::ui_fast_table_setup;
use crate::screens::ToolTipInfo;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub type TableScrollCallback = Rc<dyn Fn(i32, i32)>;

pub struct UIScrollTable {
    pub this: Weak<Self>,
    pub base: UIFastTableBase,
    pub scroll_callback: RefCell<Option<TableScrollCallback>>,
    pub fixed: Cell<i32>,
    pub scroll: RefCell<Option<Rc<dyn UIScroll>>>,
}

impl UIScrollTable {
    pub fn new() -> Rc<Self> {
        let table = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIFastTableBase::new(),
            scroll_callback: RefCell::new(None),
            fixed: Cell::new(0),
            scroll: RefCell::new(None),
        });
        table.base.base.initialize_tip(table.clone());
        table
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_scroll(&self) -> Rc<dyn UIScroll> {
        self.scroll
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The table has no scroll bar."))
    }
    pub fn set_range(&self, total: i32, fixed: i32) {
        self.fixed.set(fixed);
        let shown = (self.get_row_count() as i32 - fixed) as u32;
        if total as u32 <= shown {
            self.required_scroll().set_scroll_value(0.0);
            self.required_scroll().hide();
        } else {
            self.required_scroll().show();
            self.required_scroll().set_range(0.0, total as f32);
            self.required_scroll().set_page(shown as f32);
            self.required_scroll().set_step(1.0);
        }
        self.invalidate(true, true);
    }
    pub fn get_first_row(&self) -> i32 {
        FloatConversion::float_to_int(
            self.required_scroll()
                .ui_scroll_base()
                .scroll_position
                .get(),
        )
    }
    pub fn set_callback(&self, callback: Option<TableScrollCallback>) {
        *self.scroll_callback.borrow_mut() = callback.clone();
        if let Some(callback) = callback {
            callback(
                self.get_first_row(),
                self.get_row_count() as i32 - self.fixed.get(),
            );
        }
    }
    pub fn set_scroll_distance(&self, distance: f32) {
        self.base.base.margin.set(distance);
        let scroll = self.scroll.borrow().clone();
        if let Some(scroll) = scroll {
            let transform = self.window3_d_base().transform.get();
            scroll.set_offset(
                transform.orientation
                    * Vector::new(distance + self.base.base.width.get(), 0.0, 0.0),
            );
            scroll.place(transform);
        }
    }
}

impl LinkTree<dyn Window3D> for UIScrollTable {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UIScrollTable {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::ui_fast_table_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::ui_fast_table_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::ui_fast_table_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn place(&self, placement: Transform) {
        crate::interface::ui_fast_table_place(self, placement)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        if !ui_fast_table_setup(self, parent, setup) {
            return false;
        }

        let scroll = self.create_scroll_bar();
        *self.scroll.borrow_mut() = scroll;
        self.set_range(self.get_row_count() as i32, 0);
        self.required_scroll().set_scroll_value(0.0);
        true
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        crate::interface::ui_fast_table_update(self)
    }
    fn update_disabled(&self) {
        crate::interface::base_rich_text_window_update_disabled(self)
    }
    fn on_mouse_leave(&self, mouse: Vector) {
        crate::interface::ui_fast_table_on_mouse_leave(self, mouse)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::ui_fast_table_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if command == WindowCommand::ScrollMoved {
            let scroll = self.scroll.borrow().clone();
            let same = match (sender, &scroll) {
                (Some(a), Some(b)) => std::ptr::addr_eq(Rc::as_ptr(a), Rc::as_ptr(b)),
                (None, None) => true,
                _ => false,
            };
            if same {
                let callback = self.scroll_callback.borrow().clone();
                if let Some(callback) = callback {
                    callback(
                        self.get_first_row(),
                        self.get_row_count() as i32 - self.fixed.get(),
                    );
                }
                return true;
            }
            if sender.is_none() {
                return true;
            }
        }
        base_rich_text_window_handle_command(self, command, sender, value)
    }

    fn draw(&self) {
        crate::interface::ui_fast_table_draw(self)
    }
}

impl WindowControl for UIScrollTable {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        crate::interface::base_rich_text_window_set_model_offset(self, offset)
    }
}

impl BaseRichTextWindow for UIScrollTable {
    fn base_rich_text_window_base(&self) -> &BaseRichTextWindowBase {
        &self.base.base
    }
    fn base_rich_text_window_rc(&self) -> Rc<dyn BaseRichTextWindow> {
        self.rc()
    }
    fn layout_lines(&self) {
        crate::interface::ui_fast_table_layout_lines(self)
    }
    fn get_tool_tip(&self) -> Option<Rc<ToolTipInfo>> {
        crate::interface::ui_fast_table_get_tool_tip(self)
    }
}

impl UIFastTable for UIScrollTable {
    fn ui_fast_table_base(&self) -> &UIFastTableBase {
        &self.base
    }
    fn ui_fast_table_rc(&self) -> Rc<dyn UIFastTable> {
        self.rc()
    }
}

impl IDataViewOwner for UIScrollTable {}
