use crate::interface::IWindowSetup;
use crate::interface::LinkTreeBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowEvent;
use crate::interface::WindowKey;
use crate::interface::WindowManager;
use crate::interface::WindowManagerDrawList;
use crate::interface::anchor;
use glam::{Affine3, Mat3, Vec2, Vec3};
use liberty_platform::VirtualKey;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Window3DBase {
    pub base: LinkTreeBase<dyn Window3D>,
    pub r#type: RefCell<Option<String>>,
    pub name: RefCell<Option<String>>,
    pub next_capture: RefCell<Option<Rc<dyn Window3D>>>,
    pub transform: Cell<Affine3>,
    pub active: Cell<bool>,
    pub visible: Cell<bool>,
    pub is_closed: Cell<bool>,
    pub pickable: Cell<bool>,
    pub z_order: Cell<u32>,
    pub pick_order: Cell<u32>,
    pub layer: Cell<u32>,
}

impl Window3DBase {
    pub fn new() -> Self {
        Self {
            base: LinkTreeBase::new(),
            r#type: RefCell::new(None),
            name: RefCell::new(Some(String::new())),
            next_capture: RefCell::new(None),
            transform: Cell::new(Affine3::IDENTITY),
            active: Cell::new(false),
            visible: Cell::new(false),
            is_closed: Cell::new(false),
            pickable: Cell::new(true),
            z_order: Cell::new(0),
            pick_order: Cell::new(0),
            layer: Cell::new(0),
        }
    }
    pub fn require_setup<T: IWindowSetup + 'static>(setup: Option<&Rc<dyn IWindowSetup>>) -> Rc<T> {
        let name = std::any::type_name::<T>()
            .rsplit("::")
            .next()
            .unwrap_or_default();
        let setup = setup.unwrap_or_else(|| panic!("The window needs a {name}."));
        (setup.clone() as Rc<dyn Any>)
            .downcast::<T>()
            .unwrap_or_else(|_| panic!("Unable to cast the window setup to {name}."))
    }
    pub fn parent(&self) -> Option<Rc<dyn Window3D>> {
        self.base.parent.borrow().as_ref().and_then(Weak::upgrade)
    }
    pub fn set_parent(&self, parent: Option<&Rc<dyn Window3D>>) {
        *self.base.parent.borrow_mut() = parent.map(Rc::downgrade);
    }
    pub fn child(&self) -> Option<Rc<dyn Window3D>> {
        self.base.child.borrow().clone()
    }
    pub fn next(&self) -> Option<Rc<dyn Window3D>> {
        self.base.next.borrow().clone()
    }
    pub fn name(&self) -> Option<String> {
        self.name.borrow().clone()
    }
    pub fn set_name(&self, name: Option<String>) {
        *self.name.borrow_mut() = name;
    }
    pub fn children(&self) -> Vec<Rc<dyn Window3D>> {
        let mut children = Vec::new();
        let mut window = self.child();
        while let Some(current) = window {
            window = current.window3_d_base().next();
            children.push(current);
        }
        children
    }
}

pub fn same_window(a: Option<&Rc<dyn Window3D>>, b: Option<&Rc<dyn Window3D>>) -> bool {
    match (a, b) {
        (Some(a), Some(b)) => std::ptr::addr_eq(Rc::as_ptr(a), Rc::as_ptr(b)),
        (None, None) => true,
        _ => false,
    }
}

pub fn is_window<T: ?Sized>(window: &Rc<dyn Window3D>, other: &T) -> bool {
    std::ptr::addr_eq(Rc::as_ptr(window), other as *const T)
}

pub trait WindowCast {
    fn cast_window(window: &Rc<dyn Window3D>) -> Option<Rc<Self>>;
}

impl<T: Window3D> WindowCast for T {
    fn cast_window(window: &Rc<dyn Window3D>) -> Option<Rc<Self>> {
        (window.clone() as Rc<dyn Any>).downcast::<T>().ok()
    }
}

impl WindowCast for dyn Window3D {
    fn cast_window(window: &Rc<dyn Window3D>) -> Option<Rc<Self>> {
        Some(window.clone())
    }
}

macro_rules! window_cast {
    ($target:ident: $($window:ty),+) => {
        impl $crate::interface::WindowCast for dyn $target {
            fn cast_window(window: &std::rc::Rc<dyn $crate::interface::Window3D>) -> Option<std::rc::Rc<Self>> {
                None$(.or_else(|| <$window as $crate::interface::WindowCast>::cast_window(window).map(|window| window as std::rc::Rc<dyn $target>)))+
            }
        }
    };
}
pub(crate) use window_cast;

impl WindowCast for dyn WindowControl {
    fn cast_window(window: &Rc<dyn Window3D>) -> Option<Rc<Self>> {
        window.as_control()
    }
}

pub trait Window3D: Any {
    fn window3_d_base(&self) -> &Window3DBase;
    fn window3_d_rc(&self) -> Rc<dyn Window3D>;
    fn delete(&self) {
        window3_d_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        window3_d_as_control(self)
    }
    fn anchor(&self) -> Option<Vec2> {
        self.window3_d_base()
            .name
            .borrow()
            .as_deref()
            .and_then(anchor::named)
    }
    fn is_descendant_of(&self, window: Option<&Rc<dyn Window3D>>) -> bool {
        window3_d_is_descendant_of(self, window)
    }
    fn hit_test(&self, mouse: Vec3) -> bool {
        window3_d_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vec3) {
        window3_d_move_to(self, position)
    }
    fn move_to_own(&self, position: Vec3) {
        let mut transform = self.window3_d_base().transform.get();
        transform.translation = position;
        self.window3_d_base().transform.set(transform);
    }
    fn turn_to(&self, orientation: Mat3) {
        window3_d_turn_to(self, orientation)
    }
    fn place(&self, placement: Affine3) {
        window3_d_place(self, placement)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        window3_d_setup(self, parent, setup)
    }
    fn setup_own(&self, parent: Option<&Rc<dyn Window3D>>) -> bool {
        let this = self.window3_d_rc();
        WindowManager::set_parent(Some(&this), parent.cloned());
        WindowManager::open(Some(&this));
        let base = self.window3_d_base();
        base.is_closed.set(false);
        base.active.set(true);
        base.visible.set(true);
        true
    }
    fn on_close(&self) {
        window3_d_on_close(self)
    }
    fn on_close_own(&self) {
        let base = self.window3_d_base();
        base.active.set(false);
        base.visible.set(false);
        let mut window = base.child();
        while let Some(current) = window {
            current.on_close();
            window = current.window3_d_base().next();
        }
        WindowManager::close(&self.window3_d_rc());
    }
    fn update(&self) {
        window3_d_update(self)
    }
    fn update_own(&self) {
        let mut window = self.window3_d_base().child();
        while let Some(current) = window {
            let next = current.window3_d_base().next();
            WindowManager::with_own_anchor(&current, || {
                if current.window3_d_base().active.get() {
                    current.update();
                } else {
                    current.update_disabled();
                }
            });
            window = next;
        }
    }
    fn update_disabled(&self) {
        window3_d_update_disabled(self)
    }
    fn on_mouse_over(&self, mouse: Vec3) {
        window3_d_on_mouse_over(self, mouse)
    }
    fn on_mouse_enter(&self, mouse: Vec3) {
        window3_d_on_mouse_enter(self, mouse)
    }
    fn on_mouse_leave(&self, mouse: Vec3) {
        window3_d_on_mouse_leave(self, mouse)
    }
    fn on_mouse_wheel(&self, source: Option<&Window3DBase>, child_call: bool) -> bool {
        let children = self.window3_d_base().children();
        for child in children {
            if !child.window3_d_base().visible.get()
                || source.is_some_and(|source| std::ptr::eq(source, child.window3_d_base()))
            {
                continue;
            }
            if child.on_mouse_wheel(None, true) {
                return true;
            }
        }
        if child_call {
            return false;
        }

        if let Some(parent) = self.window3_d_base().parent() {
            return parent.on_mouse_wheel(Some(self.window3_d_base()), false);
        }
        false
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        window3_d_on_mouse_button(self, mouse_event)
    }
    fn on_key(&self, key: VirtualKey, state: WindowKey) -> bool {
        window3_d_on_key(self, key, state)
    }
    fn on_character(&self) -> bool {
        window3_d_on_character(self)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        window3_d_handle_command(self, command, sender, value)
    }
    fn get_pick_order(&self) -> i32 {
        window3_d_get_pick_order(self)
    }
    fn show(&self) {
        let base = self.window3_d_base();
        base.active.set(true);
        base.visible.set(true);
    }
    fn hide(&self) {
        let base = self.window3_d_base();
        base.active.set(false);
        base.visible.set(false);
    }
    fn set_shown(&self, shown: bool) {
        if shown {
            self.show();
        } else {
            self.hide();
        }
    }
    fn draw(&self) {
        window3_d_draw(self)
    }
    fn draw_own(&self) {
        let list = WindowManagerDrawList::new();
        let mut window = self.window3_d_base().child();
        while let Some(current) = window {
            if current.window3_d_base().visible.get() {
                list.add(&current);
            }
            window = current.window3_d_base().next();
        }
        let windows = list.windows.borrow().clone();
        for window in windows.iter().take(list.count.get() as usize) {
            WindowManager::draw_anchored(window);
        }
    }
}

pub fn window3_d_delete<This: Window3D + ?Sized>(this: &This) {
    this.on_close_own();
}

pub fn window3_d_as_control<This: Window3D + ?Sized>(
    _this: &This,
) -> Option<Rc<dyn WindowControl>> {
    None
}

pub fn window3_d_is_descendant_of<This: Window3D + ?Sized>(
    this: &This,
    window: Option<&Rc<dyn Window3D>>,
) -> bool {
    let parent = this.window3_d_base().parent();
    if same_window(parent.as_ref(), window) {
        return true;
    }
    if let Some(parent) = parent {
        return parent.is_descendant_of(window);
    }
    false
}

pub fn window3_d_hit_test<This: Window3D + ?Sized>(_this: &This, _mouse: Vec3) -> bool {
    false
}

pub fn window3_d_move_to<This: Window3D + ?Sized>(this: &This, position: Vec3) {
    this.move_to_own(position);
}

pub fn window3_d_turn_to<This: Window3D + ?Sized>(this: &This, orientation: Mat3) {
    let mut transform = this.window3_d_base().transform.get();
    transform.matrix3 = orientation;
    this.window3_d_base().transform.set(transform);
}

pub fn window3_d_place<This: Window3D + ?Sized>(this: &This, placement: Affine3) {
    this.turn_to(placement.matrix3);
    this.move_to(placement.translation);
}

pub fn window3_d_setup<This: Window3D + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    _setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    this.setup_own(parent)
}

pub fn window3_d_on_close<This: Window3D + ?Sized>(this: &This) {
    this.on_close_own();
}

pub fn window3_d_update<This: Window3D + ?Sized>(this: &This) {
    this.update_own();
}

pub fn window3_d_update_disabled<This: Window3D + ?Sized>(this: &This) {
    let mut window = this.window3_d_base().child();
    while let Some(current) = window {
        if !current.window3_d_base().active.get() {
            current.update_disabled();
        }
        window = current.window3_d_base().next();
    }
}

pub fn window3_d_on_mouse_over<This: Window3D + ?Sized>(_this: &This, _mouse: Vec3) {}

pub fn window3_d_on_mouse_enter<This: Window3D + ?Sized>(_this: &This, _mouse: Vec3) {}

pub fn window3_d_on_mouse_leave<This: Window3D + ?Sized>(_this: &This, _mouse: Vec3) {}

pub fn window3_d_on_mouse_button<This: Window3D + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    if let Some(parent) = this.window3_d_base().parent() {
        return parent.on_mouse_button(mouse_event);
    }
    false
}

pub fn window3_d_on_key<This: Window3D + ?Sized>(
    _this: &This,
    _key: VirtualKey,
    _state: WindowKey,
) -> bool {
    false
}

pub fn window3_d_on_character<This: Window3D + ?Sized>(_this: &This) -> bool {
    false
}

pub fn window3_d_handle_command<This: Window3D + ?Sized>(
    _this: &This,
    _command: WindowCommand,
    _sender: Option<&Rc<dyn WindowControl>>,
    _value: i32,
) -> bool {
    false
}

pub fn window3_d_get_pick_order<This: Window3D + ?Sized>(this: &This) -> i32 {
    this.window3_d_base().pick_order.get() as i32
}

pub fn window3_d_draw<This: Window3D + ?Sized>(this: &This) {
    this.draw_own();
}
