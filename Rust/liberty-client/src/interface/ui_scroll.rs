use crate::ClientCensus;
use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::FrameTiming;
use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Rgba;
use crate::common::Shape;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::ScrollArrow;
use crate::interface::ScrollRectangle;
use crate::interface::UIPageScrollParameters;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::interface::same_window;
use crate::interface::window_cast;
use crate::interface::window_control_move_to;
use crate::interface::window_control_on_mouse_button;
use crate::interface::window3_d_setup;
use crate::interface::window3_d_update;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::CensusWriter;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static UI_SCROLL_SHAPES: RefCell<Option<Rc<UIScrollScrollShapes>>> = RefCell::new(Default::default());
}

pub struct UIScrollBase {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub enabled: Cell<bool>,
    pub use_color: Cell<bool>,
    pub color: Rgba,
    pub width: Cell<f32>,
    pub height: Cell<f32>,
    pub up_arrow: Rc<ScrollRectangle>,
    pub down: Rc<ScrollRectangle>,
    pub before: Rc<ScrollRectangle>,
    pub after: Rc<ScrollRectangle>,
    pub thumb: Rc<ScrollRectangle>,
    pub parts: Vec<Rc<ScrollRectangle>>,
    pub arrow: Cell<f32>,
    pub discrete: Cell<bool>,
    pub repeat: Cell<ScrollArrow>,
    pub repeat_delay: Cell<f32>,
    pub minimum: Cell<f32>,
    pub maximum: Cell<f32>,
    pub scroll_position: Cell<f32>,
    pub page: Cell<f32>,
    pub step: Cell<f32>,
    pub dragging: Cell<bool>,
    pub drag_offset: Cell<f32>,
    pub inverse: Cell<Transform>,
    pub frame_color: RefCell<Vec<u8>>,
    pub fill_color: RefCell<Vec<u8>>,
    pub hot_frame_color: RefCell<Vec<u8>>,
    pub hot_fill_color: RefCell<Vec<u8>>,
    pub origin: Cell<Vector>,
    pub saved_page: Cell<f32>,
    pub horizontal: Cell<bool>,
}

impl UIScrollBase {
    pub const FIRST_REPEAT_DELAY: f32 = 0.3;
    pub fn with_static_shapes<R>(
        f: impl FnOnce(&RefCell<Option<Rc<UIScrollScrollShapes>>>) -> R,
    ) -> R {
        UI_SCROLL_SHAPES.with(f)
    }
    pub const REPEAT_INTERVAL: f32 = 0.1;
    pub const THUMB_END: f32 = 0.002;
    pub fn new() -> Self {
        let base = WindowControlBase::new();
        let up_arrow = ScrollRectangle::new();
        let down = ScrollRectangle::new();
        let before = ScrollRectangle::new();
        let after = ScrollRectangle::new();
        let thumb = ScrollRectangle::new();

        Self::shapes().initialize();

        let light_blue = InterfaceColors::light_blue();
        let bytes = |color: Rgba| RefCell::new(vec![color.r, color.g, color.b, color.a]);
        let parts = vec![up_arrow.clone(), down.clone(), thumb.clone()];
        Self {
            this: Weak::new(),
            base,
            enabled: Cell::new(true),
            use_color: Cell::new(false),
            color: InterfaceColors::gray(),
            width: Cell::new(0.0),
            height: Cell::new(0.0),
            up_arrow,
            down,
            before,
            after,
            thumb,
            parts,
            arrow: Cell::new(0.0),
            discrete: Cell::new(false),
            repeat: Cell::new(ScrollArrow::None),
            repeat_delay: Cell::new(0.0),
            minimum: Cell::new(0.0),
            maximum: Cell::new(0.0),
            scroll_position: Cell::new(0.0),
            page: Cell::new(0.0),
            step: Cell::new(0.0),
            dragging: Cell::new(false),
            drag_offset: Cell::new(0.0),
            inverse: Cell::new(Transform::identity()),
            frame_color: bytes(light_blue),
            fill_color: bytes(light_blue),
            hot_frame_color: bytes(light_blue),
            hot_fill_color: bytes(light_blue),
            origin: Cell::new(Vector::default()),
            saved_page: Cell::new(0.0),
            horizontal: Cell::new(false),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn free_shapes() {
        let shapes = Self::shapes();
        if shapes.loaded.get() {
            shapes.unload();
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        let shapes = Self::shapes();
        shapes.initialize();
        census.section(Some("client.scroll"));
        ClientCensus::write_shape_map(census, "scroll.shape", &(shapes as Rc<dyn ShapeMap>));
    }
    pub fn shapes() -> Rc<UIScrollScrollShapes> {
        Self::with_static_shapes(|shapes| {
            shapes
                .borrow_mut()
                .get_or_insert_with(UIScrollScrollShapes::new)
                .clone()
        })
    }
    pub fn is_click(mouse_event: &Rc<WindowEvent>) -> bool {
        mouse_event.r#type.get() == WindowEventType::Pressed
            || mouse_event.r#type.get() == WindowEventType::DoubleClicked
    }
    pub fn set_fill_color(fill: &[u8], hot_fill: &[u8], hot: bool) {
        if hot {
            let blink = InterfaceColors::blink_color(Rgba {
                r: hot_fill[0],
                g: hot_fill[1],
                b: hot_fill[2],
                a: hot_fill[3],
            });
            let blink_bytes = [blink.r, blink.g, blink.b, blink.a];
            OpenGl::color4ubv(&blink_bytes);
        } else {
            OpenGl::color4ubv(fill);
        }
    }
    fn draw_fill_color(&self, hot: bool) {
        Self::set_fill_color(
            &self.fill_color.borrow(),
            &self.hot_fill_color.borrow(),
            hot,
        );
    }
    fn draw_frame_color(&self, hot: bool) {
        if hot {
            OpenGl::color4ubv(&self.hot_frame_color.borrow());
        } else {
            OpenGl::color4ubv(&self.frame_color.borrow());
        }
    }
}

impl Default for UIScrollBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait UIScroll: WindowControl {
    fn ui_scroll_base(&self) -> &UIScrollBase;
    fn ui_scroll_rc(&self) -> Rc<dyn UIScroll>;
    fn to_plane(&self, mouse: Vector) -> Vector {
        let mut plane_point = mouse;
        plane_point *= self.window3_d_base().transform.get().translation.z / plane_point.z;
        self.ui_scroll_base()
            .inverse
            .get()
            .rotate_translate(plane_point)
    }
    fn on_bar(&self, point: Vector) -> bool {
        let base = self.ui_scroll_base();
        point.x >= 0.0
            && point.x < base.width.get()
            && point.y <= 0.0
            && point.y > -base.height.get()
    }
    fn tell_parent(&self, message: ControlNotification) {
        if let Some(parent) = self.window3_d_base().parent() {
            let control = parent.as_control();
            if let Some(control) = control {
                control.handle_message(message, self.as_control().as_ref(), 0);
            }
        }
    }
    fn notify(&self) {
        if let Some(parent) = self.window3_d_base().parent() {
            let this = self.window_control_rc();
            parent.handle_command(WindowCommand::ScrollMoved, Some(&this), 0);
            if let Some(control) = parent.as_control() {
                control.handle_message(
                    ControlNotification::ScrollChanged,
                    Some(&this),
                    FloatConversion::float_to_int(self.ui_scroll_base().scroll_position.get()),
                );
            }
        }
    }
    fn layout(&self) {
        let base = self.ui_scroll_base();
        let horizontal = base.horizontal.get();
        let width = base.width.get();
        let height = base.height.get();
        let arrow = base.arrow.get();
        let breadth = if horizontal { height } else { width };
        let extent = if horizontal { width } else { height };

        let start = breadth + arrow;
        let end = extent - breadth - arrow;

        let length = if base.discrete.get() {
            base.maximum.set(base.maximum.get() - 1.0);
            extent - breadth * 4.0 - arrow * 2.0
        } else {
            extent - breadth * 2.0 - arrow * 2.0
        };

        let mut thumb_offset;
        let mut size;
        let maximum = base.maximum.get();
        let minimum = base.minimum.get();
        if maximum != minimum {
            thumb_offset = (base.scroll_position.get() - minimum) * length / (maximum - minimum);
            size = length * base.page.get() / (maximum - minimum);
            if size < 0.01 {
                size = 0.01;
            }
            if base.discrete.get() {
                size = 0.0;
            }
            if size + thumb_offset > length {
                thumb_offset = length - size;
            }
        } else {
            thumb_offset = 0.0;
            size = length;
        }

        let thumb_end = if base.discrete.get() {
            breadth * 2.0 + thumb_offset + start
        } else {
            size + thumb_offset + start
        };
        let thumb = &base.thumb;
        if horizontal {
            thumb.set(thumb_offset + start, 0.0, thumb_end, -height);
            base.up_arrow.set(0.0, 0.0, height, -height);
            base.down.set(width - height, 0.0, width, -height);
            base.before.set(start, 0.0, thumb.left.get(), -height);
            base.after.set(thumb.right.get(), 0.0, end, -height);
        } else {
            thumb.set(0.0, -(thumb_offset + start), width, -thumb_end);
            base.up_arrow.set(0.0, 0.0, width, -width);
            base.down.set(0.0, -(height - width), width, -height);
            base.before.set(0.0, -start, width, thumb.top.get());
            base.after.set(0.0, thumb.bottom.get(), width, -end);
        }

        if base.discrete.get() {
            base.maximum.set(base.maximum.get() + 1.0);
        }
    }
    fn clamp(&self) {
        let base = self.ui_scroll_base();
        if base.minimum.get() > base.maximum.get() {
            base.minimum.set(base.maximum.get());
        }

        let range = base.maximum.get() - base.minimum.get();
        if range < base.page.get() {
            base.page.set(if base.discrete.get() { 1.0 } else { range });
        }
        if base.page.get() < 0.0 {
            base.page.set(0.0);
        }

        if base.scroll_position.get() < base.minimum.get() {
            base.scroll_position.set(base.minimum.get());
        }
        let last = base.maximum.get() - base.page.get();
        if last < base.scroll_position.get() {
            base.scroll_position.set(last);
        }
    }
    fn set_range(&self, first: f32, last: f32) {
        self.ui_scroll_base().minimum.set(first);
        self.ui_scroll_base().maximum.set(last);
        self.clamp();
        self.layout();
    }
    fn get_range(&self, first: &mut f32, last: &mut f32) {
        *first = self.ui_scroll_base().minimum.get();
        *last = self.ui_scroll_base().maximum.get();
    }
    fn set_scroll_value(&self, value: f32) {
        self.ui_scroll_base().scroll_position.set(value);
        self.clamp();
        self.layout();
    }
    fn set_page(&self, size: f32) {
        self.ui_scroll_base().page.set(size);
        self.ui_scroll_base().saved_page.set(size);
        self.clamp();
        self.layout();
    }
    fn set_step(&self, size: f32) {
        self.ui_scroll_base().step.set(size);
        self.clamp();
        self.layout();
    }
    fn set_size(&self, width: f32, height: f32) {
        let base = self.ui_scroll_base();
        base.width.set(width);
        base.height.set(height);
        base.arrow
            .set((if height < width { height } else { width }) * 0.2);
        self.layout();
    }
    fn set_colors(&self, frame: Rgba, fill: Rgba) {
        let base = self.ui_scroll_base();
        *base.frame_color.borrow_mut() = vec![frame.r, frame.g, frame.b, frame.a];
        *base.fill_color.borrow_mut() = vec![fill.r, fill.g, fill.b, fill.a];
    }
    fn set_hot_colors(&self, frame: Rgba, fill: Rgba) {
        let base = self.ui_scroll_base();
        *base.hot_frame_color.borrow_mut() = vec![frame.r, frame.g, frame.b, frame.a];
        *base.hot_fill_color.borrow_mut() = vec![fill.r, fill.g, fill.b, fill.a];
    }
    fn draw_arrow(&self, part: &Rc<ScrollRectangle>, fill: bool, first: bool) {
        let base = self.ui_scroll_base();
        OpenGl::bind_texture(UIScrollBase::shapes().arrow().get_pipeline_handle(0));
        if fill {
            base.draw_fill_color(part.hot.get());

            OpenGl::begin(PrimitiveMode::Triangles);
            if first {
                OpenGl::tex_coord2f(1.0, 1.0);
                OpenGl::vertex3f(part.right.get(), part.bottom.get(), 0.0);
                OpenGl::tex_coord2f(0.0, 1.0);
                OpenGl::vertex3f(part.left.get(), part.bottom.get(), 0.0);
                OpenGl::tex_coord2f(1.0, 0.0);
                OpenGl::vertex3f(
                    (part.right.get() + part.left.get()) * 0.5,
                    part.top.get(),
                    0.0,
                );
            } else {
                OpenGl::tex_coord2f(0.0, 1.0);
                OpenGl::vertex3f(part.left.get(), part.top.get(), 0.0);
                OpenGl::tex_coord2f(1.0, 0.0);
                OpenGl::vertex3f(part.right.get(), part.top.get(), 0.0);
                OpenGl::tex_coord2f(1.0, 1.0);
                OpenGl::vertex3f(
                    (part.right.get() + part.left.get()) * 0.5,
                    part.bottom.get(),
                    0.0,
                );
            }
            OpenGl::end();
        }

        base.draw_frame_color(part.hot.get());
    }
    fn draw_side_arrow(&self, part: &Rc<ScrollRectangle>, fill: bool, first: bool) {
        let base = self.ui_scroll_base();
        OpenGl::bind_texture(UIScrollBase::shapes().arrow().get_pipeline_handle(0));
        if fill {
            base.draw_fill_color(part.hot.get());

            OpenGl::begin(PrimitiveMode::Triangles);
            if first {
                OpenGl::tex_coord2f(1.0, 1.0);
                OpenGl::vertex3f(part.right.get(), part.top.get(), 0.0);
                OpenGl::tex_coord2f(0.0, 1.0);
                OpenGl::vertex3f(part.right.get(), part.bottom.get(), 0.0);
                OpenGl::tex_coord2f(1.0, 0.0);
                OpenGl::vertex3f(
                    part.left.get(),
                    (part.top.get() + part.bottom.get()) * 0.5,
                    0.0,
                );
            } else {
                OpenGl::tex_coord2f(1.0, 0.0);
                OpenGl::vertex3f(part.left.get(), part.top.get(), 0.0);
                OpenGl::tex_coord2f(1.0, 1.0);
                OpenGl::vertex3f(part.left.get(), part.bottom.get(), 0.0);
                OpenGl::tex_coord2f(0.0, 1.0);
                OpenGl::vertex3f(
                    part.right.get(),
                    (part.top.get() + part.bottom.get()) * 0.5,
                    0.0,
                );
            }
            OpenGl::end();
        }

        base.draw_frame_color(part.hot.get());
    }
    fn set_origin(&self, position: Vector) {
        let base = self.ui_scroll_base();
        let old = base.origin.get();
        base.origin.set(position);
        window_control_move_to(
            self,
            self.window3_d_base().transform.get().translation - old + base.origin.get(),
        );
    }
}

pub fn ui_scroll_setup<This: UIScroll + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    let description = setup.map(|setup| {
        (setup.clone() as Rc<dyn Any>)
            .downcast::<UIPageScrollParameters>()
            .unwrap_or_else(|_| panic!("Unable to cast the window setup to ScrollParameters."))
    });

    let result = window3_d_setup(this, parent, None);
    let base = this.ui_scroll_base();
    if let Some(description) = description {
        base.width.set(description.base.width.get());
        base.height.set(description.base.height.get());
        base.minimum.set(description.first.get());
        base.maximum.set(description.last.get());
        base.page.set(description.page.get());
        base.step.set(description.step.get());
        base.horizontal.set(description.horizontal.get());
        base.saved_page.set(base.page.get());
    }
    base.arrow.set(
        (if base.height.get() < base.width.get() {
            base.height.get()
        } else {
            base.width.get()
        }) * 0.2,
    );
    this.layout();
    result
}

pub fn ui_scroll_move_to<This: UIScroll + ?Sized>(this: &This, position: Vector) {
    let base = this.ui_scroll_base();
    window_control_move_to(
        this,
        position + this.window_control_base().offset.get() + base.origin.get(),
    );

    base.inverse
        .set(this.window3_d_base().transform.get().general_inverse());
}

pub fn ui_scroll_update<This: UIScroll + ?Sized>(this: &This) {
    window3_d_update(this);

    let base = this.ui_scroll_base();
    let point = this.to_plane(WindowManager::mouse_position());
    for part in &base.parts {
        part.hot.set(part.contains(point));
    }
    if base.dragging.get() {
        base.thumb.hot.set(true);
    }
}

pub fn ui_scroll_draw<This: UIScroll + ?Sized>(this: &This) {
    if !ClientConfig::is_option_on(ConfigOption::DrawScrollBarControls) {
        return;
    }

    let base = this.ui_scroll_base();
    if base.use_color.get() {
        this.set_colors(base.color, base.color);
        this.set_hot_colors(base.color, base.color);
    } else {
        this.set_colors(InterfaceColors::light_blue(), InterfaceColors::light_blue());
        this.set_hot_colors(InterfaceColors::light_blue(), InterfaceColors::light_blue());
    }

    OpenGl::begin_flat_draw(this.window3_d_base().transform.get());

    let shapes = UIScrollBase::shapes();
    let thumb = &base.thumb;
    let (left, top, right, bottom) = (
        thumb.left.get(),
        thumb.top.get(),
        thumb.right.get(),
        thumb.bottom.get(),
    );
    if base.horizontal.get() {
        this.draw_side_arrow(&base.down, true, false);
        this.draw_side_arrow(&base.up_arrow, true, true);

        base.draw_fill_color(base.thumb.hot.get() && base.enabled.get());

        let middle_left = left + UIScrollBase::THUMB_END;
        let middle_right = right - UIScrollBase::THUMB_END;

        OpenGl::bind_texture(shapes.middle().get_pipeline_handle(0));
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::tex_coord2f(1.0, 0.0);
        OpenGl::vertex3f(middle_left, top, 0.0);
        OpenGl::tex_coord2f(1.0, 1.0);
        OpenGl::vertex3f(middle_right, top, 0.0);
        OpenGl::tex_coord2f(0.0, 1.0);
        OpenGl::vertex3f(middle_right, bottom, 0.0);
        OpenGl::tex_coord2f(0.0, 0.0);
        OpenGl::vertex3f(middle_left, bottom, 0.0);
        OpenGl::end();

        OpenGl::bind_texture(shapes.ends().get_pipeline_handle(0));
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::tex_coord2f(1.0, 1.0);
        OpenGl::vertex3f(middle_left, top, 0.0);
        OpenGl::tex_coord2f(1.0, 1.0);
        OpenGl::vertex3f(left, top, 0.0);
        OpenGl::tex_coord2f(1.0, 0.75);
        OpenGl::vertex3f(left, bottom, 0.0);
        OpenGl::tex_coord2f(1.0, 0.75);
        OpenGl::vertex3f(middle_left, bottom, 0.0);
        OpenGl::end();

        OpenGl::bind_texture(shapes.ends().get_pipeline_handle(0));
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::tex_coord2f(0.0, 0.25);
        OpenGl::vertex3f(middle_right, top, 0.0);
        OpenGl::tex_coord2f(1.0, 0.25);
        OpenGl::vertex3f(right, top, 0.0);
        OpenGl::tex_coord2f(1.0, 0.0);
        OpenGl::vertex3f(right, bottom, 0.0);
        OpenGl::tex_coord2f(0.0, 0.0);
        OpenGl::vertex3f(middle_right, bottom, 0.0);
        OpenGl::end();

        base.draw_frame_color(false);
        OpenGl::begin(PrimitiveMode::LineLoop);
        OpenGl::vertex3f(base.before.left.get(), base.after.top.get(), 0.0);
        OpenGl::vertex3f(base.after.right.get(), base.after.top.get(), 0.0);
        OpenGl::vertex3f(base.after.right.get(), base.after.bottom.get(), 0.0);
        OpenGl::vertex3f(base.before.left.get(), base.after.bottom.get(), 0.0);
        OpenGl::end();
    } else {
        this.draw_arrow(&base.down, true, false);
        this.draw_arrow(&base.up_arrow, true, true);

        base.draw_frame_color(false);
        OpenGl::begin(PrimitiveMode::LineLoop);
        OpenGl::vertex3f(base.after.left.get(), base.before.top.get(), 0.0);
        OpenGl::vertex3f(base.after.right.get(), base.before.top.get(), 0.0);
        OpenGl::vertex3f(base.after.right.get(), base.after.bottom.get(), 0.0);
        OpenGl::vertex3f(base.after.left.get(), base.after.bottom.get(), 0.0);
        OpenGl::end();

        base.draw_fill_color(base.thumb.hot.get() && base.enabled.get());

        let middle_top = top - UIScrollBase::THUMB_END;
        let middle_bottom = bottom + UIScrollBase::THUMB_END;

        OpenGl::bind_texture(shapes.middle().get_pipeline_handle(0));
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::tex_coord2f(0.0, 0.0);
        OpenGl::vertex3f(left, middle_top, 0.0);
        OpenGl::tex_coord2f(1.0, 0.0);
        OpenGl::vertex3f(right, middle_top, 0.0);
        OpenGl::tex_coord2f(1.0, 1.0);
        OpenGl::vertex3f(right, middle_bottom, 0.0);
        OpenGl::tex_coord2f(0.0, 1.0);
        OpenGl::vertex3f(left, middle_bottom, 0.0);
        OpenGl::end();

        OpenGl::bind_texture(shapes.ends().get_pipeline_handle(0));
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::tex_coord2f(1.0, 1.0);
        OpenGl::vertex3f(left, middle_top, 0.0);
        OpenGl::tex_coord2f(1.0, 1.0);
        OpenGl::vertex3f(right, middle_top, 0.0);
        OpenGl::tex_coord2f(1.0, 0.75);
        OpenGl::vertex3f(right, top, 0.0);
        OpenGl::tex_coord2f(1.0, 0.75);
        OpenGl::vertex3f(left, top, 0.0);
        OpenGl::end();

        OpenGl::bind_texture(shapes.ends().get_pipeline_handle(0));
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::tex_coord2f(0.0, 0.25);
        OpenGl::vertex3f(left, bottom, 0.0);
        OpenGl::tex_coord2f(1.0, 0.25);
        OpenGl::vertex3f(right, bottom, 0.0);
        OpenGl::tex_coord2f(1.0, 0.0);
        OpenGl::vertex3f(right, middle_bottom, 0.0);
        OpenGl::tex_coord2f(0.0, 0.0);
        OpenGl::vertex3f(left, middle_bottom, 0.0);
        OpenGl::end();
    }

    let repeat = base.repeat.get();
    if repeat != ScrollArrow::None {
        if base.repeat_delay.get() < 0.0
            && (repeat == ScrollArrow::Up || repeat == ScrollArrow::Down)
        {
            let step = if repeat == ScrollArrow::Down {
                base.step.get()
            } else {
                -base.step.get()
            };
            base.scroll_position.set(base.scroll_position.get() + step);
            this.clamp();
            this.layout();
            this.notify();
            base.repeat_delay.set(UIScrollBase::REPEAT_INTERVAL);
        } else {
            base.repeat_delay
                .set(base.repeat_delay.get() - FrameTiming::get_delta() as f32);
        }
    }
}

pub fn ui_scroll_on_mouse_over<This: UIScroll + ?Sized>(this: &This, mouse: Vector) {
    let base = this.ui_scroll_base();
    if !base.dragging.get() || !base.enabled.get() {
        return;
    }

    let point = this.to_plane(mouse);

    let thumb_edge;
    let mut scroll_value;
    let range = base.maximum.get() - base.minimum.get();
    if base.horizontal.get() {
        thumb_edge = if base.discrete.get() {
            point.x
        } else {
            point.x + base.drag_offset.get()
        };
        scroll_value = range * (base.before.left.get() - thumb_edge)
            / (base.before.left.get() - base.after.right.get())
            + base.minimum.get();
    } else {
        thumb_edge = if base.discrete.get() {
            point.y
        } else {
            point.y + base.drag_offset.get()
        };
        scroll_value = range * (base.before.top.get() - thumb_edge)
            / (base.before.top.get() - base.after.bottom.get())
            + base.minimum.get();
    }
    if base.discrete.get() {
        scroll_value = FloatConversion::float_to_int(scroll_value) as f32;
    }

    if scroll_value != base.scroll_position.get() {
        this.set_scroll_value(scroll_value);
        this.notify();
    }
}

pub fn ui_scroll_on_mouse_leave<This: UIScroll + ?Sized>(this: &This, _mouse: Vector) {
    this.ui_scroll_base().repeat.set(ScrollArrow::None);
}

pub fn ui_scroll_on_mouse_button<This: UIScroll + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    let base = this.ui_scroll_base();
    if !base.enabled.get() || mouse_event.key.get() != KeyMap::KEY_BUTTON0 {
        return false;
    }

    let mut handled = false;
    let point = this.to_plane(WindowManager::mouse_position());

    base.repeat.set(ScrollArrow::None);
    if !UIScrollBase::is_click(mouse_event) {
        this.tell_parent(ControlNotification::ReleasedOutside);
    }

    if this.on_bar(point) {
        if base.thumb.contains(point) {
            if UIScrollBase::is_click(mouse_event) {
                base.dragging.set(true);
                base.drag_offset.set(if base.horizontal.get() {
                    base.thumb.left.get() - point.x
                } else {
                    base.thumb.top.get() - point.y
                });
                let window = this.window3_d_rc();
                if !same_window(WindowManager::capture().as_ref(), Some(&window)) {
                    WindowManager::set_capture_window3_d(window);
                }
            }
        } else if UIScrollBase::is_click(mouse_event) {
            let mut hit = true;
            let mut scroll_value = 0.0f32;
            let scroll_position = base.scroll_position.get();
            if base.up_arrow.contains(point) {
                base.repeat.set(ScrollArrow::Up);
                base.repeat_delay.set(UIScrollBase::FIRST_REPEAT_DELAY);
                scroll_value = scroll_position - base.step.get();
            } else if base.down.contains(point) {
                base.repeat.set(ScrollArrow::Down);
                base.repeat_delay.set(UIScrollBase::FIRST_REPEAT_DELAY);
                scroll_value = scroll_position + base.step.get();
            } else if base.before.contains(point) {
                if base.discrete.get() {
                    scroll_value = FloatConversion::float_to_int(
                        scroll_position - (base.maximum.get() - base.minimum.get()) * 0.1,
                    ) as f32;
                    if scroll_value == scroll_position {
                        scroll_value = scroll_position - 1.0;
                    }
                } else {
                    scroll_value = scroll_position - base.page.get();
                }
            } else if base.after.contains(point) {
                if base.discrete.get() {
                    scroll_value = FloatConversion::float_to_int(
                        scroll_position + (base.maximum.get() - base.minimum.get()) * 0.1,
                    ) as f32;
                    if scroll_value == scroll_position {
                        scroll_value = scroll_position + 1.0;
                    }
                } else {
                    scroll_value = scroll_position + base.page.get();
                }
            } else {
                hit = false;
            }

            if hit {
                this.set_scroll_value(scroll_value);
                this.notify();
            }
        }
        handled = true;
    }

    if !UIScrollBase::is_click(mouse_event) && base.dragging.get() {
        base.dragging.set(false);
        let window = this.window3_d_rc();
        if same_window(WindowManager::capture().as_ref(), Some(&window)) {
            WindowManager::release_capture(Some(&window));
        }
        handled = true;
    }

    if !handled {
        return window_control_on_mouse_button(this, mouse_event);
    }
    true
}

pub fn ui_scroll_hit_test<This: UIScroll + ?Sized>(this: &This, mouse: Vector) -> bool {
    if !this.on_bar(this.to_plane(mouse)) {
        return false;
    }

    this.tell_parent(ControlNotification::MouseOver);
    true
}

pub fn ui_scroll_set_model_offset<This: UIScroll + ?Sized>(this: &This, offset: Vector) {
    this.set_origin(offset);
    this.ui_scroll_base()
        .inverse
        .set(this.window3_d_base().transform.get().general_inverse());
}

pub fn ui_scroll_set_scroll_range<This: UIScroll + ?Sized>(this: &This, first: i32, last: i32) {
    let base = this.ui_scroll_base();
    let mut last = last;
    base.page.set(base.saved_page.get());
    if ((last - first) as f32) < base.page.get() {
        this.hide();
    } else {
        this.show();
        last = FloatConversion::float_to_int(last as f32 + 1.0);
    }
    this.set_range(first as f32, last as f32);
}

pub fn ui_scroll_set_scroll_position<This: UIScroll + ?Sized>(this: &This, position: i32) {
    this.set_scroll_value(position as f32);
}

pub fn ui_scroll_get_scroll_position<This: UIScroll + ?Sized>(this: &This) -> i32 {
    FloatConversion::float_to_int(this.ui_scroll_base().scroll_position.get())
}

impl LinkTree<dyn Window3D> for UIScrollBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UIScrollBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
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
        ui_scroll_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        ui_scroll_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        ui_scroll_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        ui_scroll_update(self)
    }
    fn on_mouse_over(&self, mouse: Vector) {
        ui_scroll_on_mouse_over(self, mouse)
    }
    fn on_mouse_leave(&self, mouse: Vector) {
        ui_scroll_on_mouse_leave(self, mouse)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        ui_scroll_on_mouse_button(self, mouse_event)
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
        ui_scroll_draw(self)
    }
}

impl WindowControl for UIScrollBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        ui_scroll_set_model_offset(self, offset)
    }
    fn set_scroll_range(&self, first: i32, last: i32) {
        ui_scroll_set_scroll_range(self, first, last)
    }
    fn set_scroll_position(&self, position: i32) {
        ui_scroll_set_scroll_position(self, position)
    }
    fn get_scroll_position(&self) -> i32 {
        ui_scroll_get_scroll_position(self)
    }
}

impl UIScroll for UIScrollBase {
    fn ui_scroll_base(&self) -> &UIScrollBase {
        self
    }
    fn ui_scroll_rc(&self) -> Rc<dyn UIScroll> {
        self.rc()
    }
}

impl IDataViewOwner for UIScrollBase {}

pub struct UIScrollScrollShapes {
    pub this: Weak<Self>,
    pub base: ShapeMapBase,
    pub loaded: Cell<bool>,
    pub arrow: RefCell<Option<Rc<Shape>>>,
    pub ends: RefCell<Option<Rc<Shape>>>,
    pub middle: RefCell<Option<Rc<Shape>>>,
}

impl UIScrollScrollShapes {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShapeMapBase::new(),
            loaded: Cell::new(false),
            arrow: RefCell::new(None),
            ends: RefCell::new(None),
            middle: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn initialize(&self) {
        if self.loaded.get() {
            return;
        }
        self.loaded.set(true);
        self.load("Interface\\UI\\UITextures.ini");
        self.set_arrow(self.find_shape(Some("HUD_sliderarrow")));
        self.set_ends(self.find_shape(Some("HUD_slidertextopbottom")));
        self.set_middle(self.find_shape(Some("HUD_slidertexmid")));
    }
    pub fn arrow(&self) -> Rc<Shape> {
        self.arrow
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The scroll bar has no arrow shape."))
    }
    fn set_arrow(&self, value: Option<Rc<Shape>>) {
        *self.arrow.borrow_mut() = value;
    }
    pub fn ends(&self) -> Rc<Shape> {
        self.ends
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The scroll bar has no ends shape."))
    }
    fn set_ends(&self, value: Option<Rc<Shape>>) {
        *self.ends.borrow_mut() = value;
    }
    pub fn middle(&self) -> Rc<Shape> {
        self.middle
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The scroll bar has no middle shape."))
    }
    fn set_middle(&self, value: Option<Rc<Shape>>) {
        *self.middle.borrow_mut() = value;
    }
}

impl ShapeMap for UIScrollScrollShapes {
    fn shape_map_base(&self) -> &ShapeMapBase {
        &self.base
    }
    fn shape_map_rc(&self) -> Rc<dyn ShapeMap> {
        self.rc()
    }
}

window_cast!(UIScroll: UIScrollBase, crate::interface::UICycle);
