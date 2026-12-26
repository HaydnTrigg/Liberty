use crate::common::DisplayManager;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Required;
use crate::common::Rgba;
use crate::common::RichImage;
use crate::common::TextMesh;
use crate::common::text_color;
use crate::interface::IWindowSetup;
use crate::interface::RichTextAlignment;
use crate::interface::UIPageScrollParameters;
use crate::interface::UIScroll;
use crate::interface::Window3D;
use crate::interface::WindowCast;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowManager;
use crate::interface::window_control_delete;
use crate::interface::window_control_handle_command;
use crate::interface::window_control_move_to;
use crate::interface::window3_d_setup;
use crate::interface::window3_d_update;
use crate::interface::window3_d_update_disabled;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use glam::{Affine3, Vec3};
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::RichTextContext;
use liberty_game::common::RichTextItem;
use liberty_game::common::StringId;
use liberty_game::common::TextRenderContext;
use liberty_graphics::CullMode;
use liberty_graphics::TextBlend;
use liberty_platform::FloatConversion;
use liberty_platform::interop::Rect;
use liberty_rendering::PipelineExtensions;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static BASE_RICH_TEXT_WINDOW_DEFAULT_OUTLINE_COLOR: RefCell<Vec<u8>> = RefCell::new(vec![0, 255, 0, 255]);
    static BASE_RICH_TEXT_WINDOW_SCROLL_BAR_COUNT: Cell<i32> = const { Cell::new(1) };
}

pub struct BaseRichTextWindowBase {
    pub base: WindowControlBase,
    pub width: Cell<f32>,
    pub height: Cell<f32>,
    pub left: Cell<f32>,
    pub top: Cell<f32>,
    pub right: Cell<f32>,
    pub bottom: Cell<f32>,
    pub screen_rectangle: Cell<Rect>,
    pub pixel_width: Cell<i32>,
    pub pixel_height: Cell<i32>,
    pub scroll_x: Cell<i32>,
    pub scroll_y: Cell<i32>,
    pub lines: Rc<dyn RenderDisplayList>,
    pub text_height: Cell<i32>,
    pub text_context: Rc<RichTextContext>,
    #[cfg(feature = "testing")]
    pub test_context: RefCell<Option<Rc<dyn TextRenderContext>>>,
    pub surface: Cell<(i32, i32)>,
    pub items: RefCell<Vec<RichTextItem>>,
    pub vertical_scroll_bar: RefCell<Option<Rc<dyn UIScroll>>>,
    pub scroll_size: f32,
    pub margin: Cell<f32>,
    pub dirty_layout: Cell<bool>,
    pub dirty_image: Cell<bool>,
    pub outline: Cell<bool>,
    pub outline_color: RefCell<Vec<u8>>,
    pub auto_scroll_bar: Cell<bool>,
    pub vertical_align: Cell<RichTextAlignment>,
    pub tip: Rc<ToolTipInfo>,
    pub has_tip: Cell<bool>,
    pub no_hit: Cell<bool>,
    pub frozen: Cell<bool>,
    pub follow_end: Cell<bool>,
    pub text_offset: Cell<Vec3>,
}

impl BaseRichTextWindowBase {
    pub fn with_default_outline_color<R>(f: impl FnOnce(&RefCell<Vec<u8>>) -> R) -> R {
        BASE_RICH_TEXT_WINDOW_DEFAULT_OUTLINE_COLOR.with(f)
    }
    pub fn scroll_bar_count() -> i32 {
        BASE_RICH_TEXT_WINDOW_SCROLL_BAR_COUNT.with(Cell::get)
    }
    pub fn set_scroll_bar_count(value: i32) {
        BASE_RICH_TEXT_WINDOW_SCROLL_BAR_COUNT.with(|cell| cell.set(value));
    }
    pub fn new() -> Self {
        let base = WindowControlBase::new();
        let outline_color = Self::with_default_outline_color(|color| color.borrow().clone());
        let tip = ToolTipInfo::new();
        tip.clear();
        tip.text_id.set(StringId::None);
        let value = Self {
            base,
            width: Cell::new(0.0),
            height: Cell::new(0.0),
            left: Cell::new(0.0),
            top: Cell::new(0.0),
            right: Cell::new(0.0),
            bottom: Cell::new(0.0),
            screen_rectangle: Cell::new(Rect::default()),
            pixel_width: Cell::new(0),
            pixel_height: Cell::new(0),
            scroll_x: Cell::new(0),
            scroll_y: Cell::new(0),
            lines: RenderDisplayListBase::new_rc(),
            text_height: Cell::new(0),
            text_context: RichTextContext::new(),
            #[cfg(feature = "testing")]
            test_context: RefCell::new(None),
            surface: Cell::new((0, 0)),
            items: RefCell::new(Vec::new()),
            vertical_scroll_bar: RefCell::new(None),
            scroll_size: 0.02,
            margin: Cell::new(0.002),
            dirty_layout: Cell::new(true),
            dirty_image: Cell::new(true),
            outline: Cell::new(false),
            outline_color: RefCell::new(outline_color),
            auto_scroll_bar: Cell::new(false),
            vertical_align: Cell::new(RichTextAlignment::Scroll),
            tip,
            has_tip: Cell::new(false),
            no_hit: Cell::new(false),
            frozen: Cell::new(false),
            follow_end: Cell::new(false),
            text_offset: Cell::new(Vec3::default()),
        };
        value.text_context.base.origin_y.set(0);
        value.text_context.base.origin_x.set(0);
        value
    }
    pub fn initialize_tip(&self, this: Rc<dyn Any>) {
        self.tip
            .id
            .set(WindowControlBase::tool_tip_object_id(&this, 0));
    }
    pub fn power_of_two(size: i32) -> i32 {
        let mut size = size;
        let mut result = 1;
        if size < 0 {
            return result;
        }
        let exact = (size & (size.wrapping_sub(1))) == 0;
        while size != 0 {
            size >>= 1;
            result <<= 1;
        }
        if exact { result >> 1 } else { result }
    }
    pub fn request_tool_tip(window: &Rc<dyn BaseRichTextWindow>) {
        if window.base_rich_text_window_base().has_tip.get() {
            let tool_tip = window.get_tool_tip();
            if let Some(tool_tip) = tool_tip
                && window.hit_test(WindowManager::mouse_position())
            {
                ToolTip::request_tip(&tool_tip);
            }
        }
    }
    pub fn context(&self) -> Rc<dyn TextRenderContext> {
        #[cfg(feature = "testing")]
        if let Some(context) = self.test_context.borrow().as_ref() {
            return context.clone();
        }
        self.text_context.clone()
    }
    fn vertical_scroll_bar(&self) -> Option<Rc<dyn UIScroll>> {
        self.vertical_scroll_bar.borrow().clone()
    }
}

impl Default for BaseRichTextWindowBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait BaseRichTextWindow: WindowControl {
    fn base_rich_text_window_base(&self) -> &BaseRichTextWindowBase;
    fn base_rich_text_window_rc(&self) -> Rc<dyn BaseRichTextWindow>;
    fn layout_lines(&self) {
        base_rich_text_window_layout_lines(self)
    }
    fn set_origin(&self, vertical: i32, horizontal: i32) {
        let context = self.base_rich_text_window_base().context();
        let context = context.text_render_context_base();
        context.origin_y.set(vertical);
        context.origin_x.set(horizontal);
    }
    fn set_outline_color(&self, color: Rgba) {
        *self.base_rich_text_window_base().outline_color.borrow_mut() =
            vec![color.r, color.g, color.b, color.a];
    }
    fn get_tool_tip(&self) -> Option<Rc<ToolTipInfo>> {
        base_rich_text_window_get_tool_tip(self)
    }
    fn set_scroll(&self, scroll_x: i32, scroll_y: i32) {
        let base = self.base_rich_text_window_base();
        let mut changed = false;
        if scroll_x != base.scroll_x.get() && scroll_x >= 0 {
            base.scroll_x.set(scroll_x);
            changed = true;
        }
        if scroll_y != base.scroll_y.get() && scroll_y >= 0 {
            base.scroll_y.set(scroll_y);
            changed = true;
        }
        if changed {
            self.set_origin(-base.scroll_y.get(), -base.scroll_x.get());
            self.invalidate(true, false);
            if let Some(scroll_bar) = base.vertical_scroll_bar() {
                scroll_bar.set_scroll_value(base.scroll_y.get() as f32);
            }
        }
    }
    fn get_scroll(&self, scroll_x: &mut i32, scroll_y: &mut i32) {
        let base = self.base_rich_text_window_base();
        *scroll_x = base.scroll_x.get();
        *scroll_y = match base.vertical_align.get() {
            RichTextAlignment::Scroll => base.scroll_y.get(),
            RichTextAlignment::Top => 0,
            RichTextAlignment::Center => -((base.pixel_height.get() - base.text_height.get()) / 2),
            RichTextAlignment::Bottom => base.text_height.get() - base.pixel_height.get(),
        };
    }
    fn set_auto_scroll_bar(&self, value: bool) {
        self.base_rich_text_window_base().auto_scroll_bar.set(value);
        self.invalidate(true, true);
    }
    fn scroll_to_end(&self) {
        let base = self.base_rich_text_window_base();
        let text_height = base.text_height.get();
        let pixel_height = base.pixel_height.get();
        self.set_scroll(
            base.scroll_x.get(),
            if text_height > pixel_height {
                text_height - pixel_height
            } else {
                0
            },
        );
    }
    fn scroll_to_start(&self) {
        self.set_scroll(self.base_rich_text_window_base().scroll_x.get(), 0);
    }
    fn set_vertical_align(&self, value: RichTextAlignment) {
        self.base_rich_text_window_base().vertical_align.set(value);
        self.invalidate(true, false);
    }
    fn create_scroll_bar(&self) -> Option<Rc<dyn UIScroll>> {
        let base = self.base_rich_text_window_base();
        let scroll_parameters = UIPageScrollParameters::new();
        scroll_parameters.base.height.set(base.height.get());
        scroll_parameters.base.width.set(base.scroll_size);
        scroll_parameters.first.set(0.0);
        let text_height = base.text_height.get();
        let pixel_height = base.pixel_height.get();
        scroll_parameters.last.set(
            (if text_height < pixel_height {
                pixel_height
            } else {
                text_height
            }) as f32,
        );
        scroll_parameters.step.set((pixel_height / 10) as f32);
        scroll_parameters.page.set(pixel_height as f32);
        scroll_parameters.horizontal.set(false);

        let count = BaseRichTextWindowBase::scroll_bar_count();
        BaseRichTextWindowBase::set_scroll_bar_count(count + 1);
        let setup = scroll_parameters as Rc<dyn IWindowSetup>;
        let window = WindowManager::create_window(
            Some(format!("ScrollV_{}", count)),
            Some("UIScroll".to_string()),
            Some(&self.window3_d_rc()),
            Some(&setup),
        );
        let scroll = window.map(|window| {
            <dyn UIScroll>::cast_window(&window)
                .unwrap_or_else(|| panic!("Unable to cast the window to UIScroll."))
        });
        if let Some(scroll) = &scroll {
            let transform = self.window3_d_base().transform.get();
            scroll.set_offset(
                transform.matrix3 * Vec3::new(base.margin.get() + base.width.get(), 0.0, 0.0),
            );
            scroll.place(transform);
        }
        scroll
    }
    fn show_scroll_bar(&self, value: bool) {
        let base = self.base_rich_text_window_base();
        if value {
            if base.vertical_scroll_bar().is_none() {
                let scroll_bar = self.create_scroll_bar();
                *base.vertical_scroll_bar.borrow_mut() = scroll_bar.clone();
                if let Some(scroll_bar) = scroll_bar {
                    scroll_bar.set_scroll_value(base.scroll_y.get() as f32);
                }
            }
        } else if let Some(scroll_bar) = base.vertical_scroll_bar() {
            scroll_bar.delete();
            *base.vertical_scroll_bar.borrow_mut() = None;
        }
    }
    fn set_position(&self, position: Vec3) {
        let base = self.base_rich_text_window_base();
        let old = base.text_offset.get();
        base.text_offset.set(position);
        window_control_move_to(
            self,
            self.window3_d_base().transform.get().translation - old + base.text_offset.get(),
        );
    }
    fn set_size(&self, width: f32, height: f32) {
        let base = self.base_rich_text_window_base();
        base.width.set(width);
        base.height.set(height);
        if let Some(scroll_bar) = base.vertical_scroll_bar() {
            scroll_bar.set_size(base.scroll_size, height);
            let mut right_edge = Affine3::IDENTITY;
            right_edge.translation = Vec3::new(base.width.get(), 0.0, 0.0);
            scroll_bar.place(self.window3_d_base().transform.get() * right_edge);
        }
    }
    fn update_screen_rectangle(&self) {
        let base = self.base_rich_text_window_base();
        let pipeline = RenderHost::pipeline();
        let (mut viewport_x, mut viewport_y, mut viewport_width, mut viewport_height) =
            (0, 0, 0, 0);
        pipeline.borrow().get_viewport(
            &mut viewport_x,
            &mut viewport_y,
            &mut viewport_width,
            &mut viewport_height,
        );

        let transform = self.window3_d_base().transform.get();
        let corner = transform.transform_point3(Vec3::new(0.0, 0.0, 0.0));
        let mut projected_corner = pipeline.borrow().project(corner);
        if projected_corner.w == 0.0 {
            return;
        }
        let scale = 1.0 / projected_corner.w;
        projected_corner.x *= scale;
        projected_corner.y *= scale;
        projected_corner.z *= scale;
        projected_corner.w *= scale;

        let opposite_corner =
            transform.transform_point3(Vec3::new(base.width.get(), -base.height.get(), 0.0));
        let mut projected_opposite_corner = pipeline.borrow().project(opposite_corner);
        if projected_opposite_corner.w == 0.0 {
            return;
        }
        base.left.set(corner.x);
        base.right.set(opposite_corner.x);
        base.top.set(corner.y);
        base.bottom.set(opposite_corner.y);
        let scale = 1.0 / projected_opposite_corner.w;
        projected_opposite_corner.x *= scale;
        projected_opposite_corner.y *= scale;
        projected_opposite_corner.z *= scale;
        projected_opposite_corner.w *= scale;

        let mut screen_rectangle = base.screen_rectangle.get();
        screen_rectangle.left = FloatConversion::float_to_int(
            (1.0 - projected_corner.x) * viewport_width as f32 * 0.5 + viewport_x as f32,
        );
        screen_rectangle.top = FloatConversion::float_to_int(
            (projected_corner.y + 1.0) * viewport_height as f32 * 0.5 + viewport_y as f32,
        );
        screen_rectangle.right = FloatConversion::float_to_int(
            (1.0 - projected_opposite_corner.x) * viewport_width as f32 * 0.5 + viewport_x as f32,
        );
        screen_rectangle.bottom = FloatConversion::float_to_int(
            (projected_opposite_corner.y + 1.0) * viewport_height as f32 * 0.5 + viewport_y as f32,
        );
        base.screen_rectangle.set(screen_rectangle);

        let old_width = base.pixel_width.get();
        let old_height = base.pixel_height.get();
        base.pixel_width
            .set(screen_rectangle.right - screen_rectangle.left);
        base.pixel_height
            .set(screen_rectangle.bottom - screen_rectangle.top);
        let surface = (
            BaseRichTextWindowBase::power_of_two(base.pixel_width.get()),
            BaseRichTextWindowBase::power_of_two(base.pixel_height.get()),
        );
        if surface.0 > 0 && surface.1 > 0 && base.surface.get() != surface {
            base.surface.set(surface);
            base.dirty_image.set(true);
        }
        if old_width != base.pixel_width.get() || old_height != base.pixel_height.get() {
            self.invalidate(true, true);
        }
        base.text_context.set_bound(base.surface.get().0 > 0);
    }
    fn invalidate(&self, image: bool, layout: bool) {
        let base = self.base_rich_text_window_base();
        base.dirty_layout.set(base.dirty_layout.get() || layout);
        if base.dirty_layout.get() {
            base.dirty_image.set(true);
        } else {
            base.dirty_image.set(base.dirty_image.get() || image);
        }
    }
    fn layout(&self) {
        let base = self.base_rich_text_window_base();
        if base.surface.get().0 == 0 || !base.dirty_layout.get() {
            return;
        }

        base.context().reset_to_default();
        base.context().set_position_y(0);
        base.context().set_position_x(0);
        base.lines
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        base.text_height.set(base.pixel_height.get());
        self.layout_lines();
        if base.auto_scroll_bar.get() {
            if base.vertical_scroll_bar().is_some() {
                if base.text_height.get() <= base.pixel_height.get() {
                    self.show_scroll_bar(false);
                }
            } else if base.text_height.get() > base.pixel_height.get() {
                self.show_scroll_bar(true);
            }
        }
        if let Some(scroll_bar) = base.vertical_scroll_bar() {
            let text_height = base.text_height.get();
            let pixel_height = base.pixel_height.get();
            scroll_bar.set_range(
                0.0,
                (if text_height > pixel_height {
                    text_height
                } else {
                    pixel_height
                }) as f32,
            );
        }
        if base.follow_end.get()
            && (base.text_height.get() - base.pixel_height.get()) as f32
                - base.scroll_y.get() as f32
                <= 60.0
        {
            self.scroll_to_end();
        }
        base.dirty_layout.set(false);
    }
}

pub fn base_rich_text_window_layout_lines<This: BaseRichTextWindow + ?Sized>(_this: &This) {}

pub fn base_rich_text_window_delete<This: BaseRichTextWindow + ?Sized>(this: &This) {
    let base = this.base_rich_text_window_base();
    base.tip.delete();
    base.items.borrow_mut().clear();
    base.text_context.delete();
    base.lines.delete();
    window_control_delete(this);
}

pub fn base_rich_text_window_get_tool_tip<This: BaseRichTextWindow + ?Sized>(
    this: &This,
) -> Option<Rc<ToolTipInfo>> {
    Some(this.base_rich_text_window_base().tip.clone())
}

pub fn base_rich_text_window_setup<This: BaseRichTextWindow + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    _setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    let result = window3_d_setup(this, parent, None);
    let base = this.base_rich_text_window_base();
    base.left.set(0.0);
    base.top.set(0.0);
    base.right.set(0.0);
    base.bottom.set(0.0);
    base.screen_rectangle.set(Rect::default());
    base.pixel_width.set(0);
    base.pixel_height.set(0);
    base.text_offset.set(Vec3::default());
    this.invalidate(true, true);
    base.width.set(0.4);
    base.height.set(0.3);
    this.update_screen_rectangle();
    result
}

pub fn base_rich_text_window_hit_test<This: BaseRichTextWindow + ?Sized>(
    this: &This,
    mouse: Vec3,
) -> bool {
    let base = this.base_rich_text_window_base();
    if base.no_hit.get() {
        return false;
    }

    let transform = this.window3_d_base().transform.get();
    let plane_point = mouse * (transform.translation.z / mouse.z);
    let distance_from_left = plane_point.x - transform.translation.x;
    if distance_from_left < 0.0 || distance_from_left > base.right.get() - base.left.get() {
        return false;
    }
    let distance_from_top = transform.translation.y - plane_point.y;
    distance_from_top >= 0.0 && distance_from_top <= base.top.get() - base.bottom.get()
}

pub fn base_rich_text_window_draw<This: BaseRichTextWindow + ?Sized>(this: &This) {
    if !this.window3_d_base().visible.get() {
        return;
    }

    let base = this.base_rich_text_window_base();
    this.update_screen_rectangle();
    if (base.dirty_image.get() || base.dirty_layout.get())
        && base.pixel_width.get() > 0
        && base.pixel_height.get() > 0
    {
        base.text_context.begin_items();
        if let Some(scroll_bar) = base.vertical_scroll_bar() {
            scroll_bar.set_page(base.pixel_height.get() as f32);
            scroll_bar.set_step((base.pixel_height.get() / 10) as f32);
        }
        this.layout();
        match base.vertical_align.get() {
            RichTextAlignment::Bottom => this.set_origin(
                base.pixel_height.get() - base.text_height.get(),
                -base.scroll_x.get(),
            ),
            RichTextAlignment::Center => this.set_origin(
                (base.pixel_height.get() - base.text_height.get()) / 2,
                -base.scroll_x.get(),
            ),
            RichTextAlignment::Top => this.set_origin(0, -base.scroll_x.get()),
            RichTextAlignment::Scroll => {}
        }
        base.context().reset_to_default();
        base.context().set_position_y(0);
        base.context().set_position_x(0);
        base.lines.execute(&base.context(), true);
        let items = base.text_context.take_items();
        if !base.frozen.get() && base.surface.get().0 > 0 {
            *base.items.borrow_mut() = items;
            base.dirty_image.set(false);
        }
    }

    this.draw_model();
    if base.surface.get().0 > 0 {
        draw_items(base);
        if base.outline.get() {
            OpenGl::disable(GlCapability::DepthTest);
            OpenGl::disable(GlCapability::CullFace);
            let pipeline = RenderHost::pipeline();
            pipeline.borrow_mut().states().z_enable = false;
            pipeline.borrow_mut().states().z_write_enable = false;
            pipeline.borrow_mut().states().cull_mode = CullMode::None;
            OpenGl::world_transform(None, this.window3_d_base().transform.get());
            OpenGl::color4ubv(&base.outline_color.borrow());
            OpenGl::disable(GlCapability::Texture2D);
            OpenGl::begin(PrimitiveMode::LineLoop);
            OpenGl::vertex3f(0.0, 0.0, 0.0);
            OpenGl::vertex3f(base.width.get(), 0.0, 0.0);
            OpenGl::vertex3f(base.width.get(), -base.height.get(), 0.0);
            OpenGl::vertex3f(0.0, -base.height.get(), 0.0);
            OpenGl::end();
            OpenGl::enable(GlCapability::DepthTest);
            OpenGl::depth_mask(true);
        }
    }
    this.draw_own();
}

fn draw_items(base: &BaseRichTextWindowBase) {
    let screen = base.screen_rectangle.get();
    let pane = DisplayManager::window_pane();
    let (width, height) = base.surface.get();
    let bounds = Rect {
        left: screen.left,
        top: screen.top,
        right: screen.left + width.min(base.pixel_width.get() + 1),
        bottom: screen.top + height.min(base.pixel_height.get() + 1),
    };
    let bounds = intersect(
        bounds,
        Rect {
            left: pane.left,
            top: pane.top,
            right: pane.right,
            bottom: pane.bottom,
        },
    );
    let clip_of = |clip: &Option<Rect>| {
        clip.map_or(bounds, |clip| {
            intersect(
                bounds,
                Rect {
                    left: clip.left + screen.left,
                    top: clip.top + screen.top,
                    right: clip.right + screen.left,
                    bottom: clip.bottom + screen.top,
                },
            )
        })
    };
    let mut mesh = TextMesh::default();
    for item in base.items.borrow().iter() {
        match item {
            RichTextItem::Text {
                font,
                x,
                y,
                color,
                units,
                clip,
            } => mesh.text(
                font,
                screen.left + x,
                screen.top + y,
                units,
                text_color(*color as u8, (*color >> 8) as u8, (*color >> 16) as u8, 255),
                clip_of(clip),
            ),
            RichTextItem::Image { image, area, clip } => mesh.image(
                &RichImage {
                    id: image.id,
                    width: image.base.width.get() as i32,
                    height: image.base.height.get() as i32,
                    pixels: &image.pixels,
                },
                Rect {
                    left: area.left + screen.left,
                    top: area.top + screen.top,
                    right: area.right + screen.left,
                    bottom: area.bottom + screen.top,
                },
                clip_of(clip),
            ),
        }
    }
    mesh.draw(TextBlend::Rich);
}

fn intersect(left: Rect, right: Rect) -> Rect {
    Rect {
        left: left.left.max(right.left),
        top: left.top.max(right.top),
        right: left.right.min(right.right),
        bottom: left.bottom.min(right.bottom),
    }
}

pub fn base_rich_text_window_handle_command<This: BaseRichTextWindow + ?Sized>(
    this: &This,
    command: WindowCommand,
    sender: Option<&Rc<dyn WindowControl>>,
    value: i32,
) -> bool {
    if command == WindowCommand::ScrollMoved {
        let base = this.base_rich_text_window_base();
        let sender_scroll = sender
            .and_then(|sender| <dyn UIScroll>::cast_window(&(sender.clone() as Rc<dyn Window3D>)));
        let vertical_scroll_bar = base.vertical_scroll_bar();
        let same = match (&sender_scroll, &vertical_scroll_bar) {
            (Some(a), Some(b)) => std::ptr::addr_eq(Rc::as_ptr(a), Rc::as_ptr(b)),
            (None, None) => true,
            _ => false,
        };
        if same {
            let mut scroll_x = 0;
            let mut scroll_y = 0;
            this.get_scroll(&mut scroll_x, &mut scroll_y);
            scroll_y = FloatConversion::float_to_int(
                Required::require(vertical_scroll_bar.as_ref())
                    .ui_scroll_base()
                    .scroll_position
                    .get(),
            );
            this.set_scroll(scroll_x, scroll_y);
            return true;
        }
    }
    window_control_handle_command(this, command, sender, value)
}

pub fn base_rich_text_window_move_to<This: BaseRichTextWindow + ?Sized>(
    this: &This,
    position: Vec3,
) {
    window_control_move_to(
        this,
        this.base_rich_text_window_base().text_offset.get() + position,
    );
}

pub fn base_rich_text_window_update<This: BaseRichTextWindow + ?Sized>(this: &This) {
    BaseRichTextWindowBase::request_tool_tip(&this.base_rich_text_window_rc());
    window3_d_update(this);
}

pub fn base_rich_text_window_update_disabled<This: BaseRichTextWindow + ?Sized>(this: &This) {
    BaseRichTextWindowBase::request_tool_tip(&this.base_rich_text_window_rc());
    window3_d_update_disabled(this);
}

pub fn base_rich_text_window_set_model_offset<This: BaseRichTextWindow + ?Sized>(
    this: &This,
    offset: Vec3,
) {
    this.set_position(offset);
}
