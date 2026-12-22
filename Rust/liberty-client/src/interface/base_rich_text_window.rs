use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::QuadCache;
use crate::common::Required;
use crate::common::Rgba;
use crate::images::BigImage;
use crate::images::BigImageDescription;
use crate::images::BigImageSource;
use crate::images::UpdatableBigImageBase;
use crate::interface::IWindowSetup;
use crate::interface::RichTextAlignment;
use crate::interface::RichTextDeviceContext;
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
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::file_systems::GeneralResult;
use liberty_game::common::GdiTextContext;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::TextRenderContext;
use liberty_graphics::CullMode;
use liberty_graphics::PipelineTexture;
use liberty_graphics::PixelFormat;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::interop::Rect;
use liberty_platform::interop::gdi;
use liberty_platform::interop::gdi::BitmapInfo;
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
    pub text_context: Rc<GdiTextContext>,
    #[cfg(feature = "testing")]
    pub test_context: RefCell<Option<Rc<dyn TextRenderContext>>>,
    pub text_bitmap: Rc<RichTextDeviceContext>,
    pub pitch: Cell<i32>,
    pub image: RefCell<Option<Rc<dyn UpdatableBigImageBase>>>,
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
    pub text_offset: Cell<Vector>,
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
            text_context: GdiTextContext::new(),
            #[cfg(feature = "testing")]
            test_context: RefCell::new(None),
            text_bitmap: RichTextDeviceContext::new(),
            pitch: Cell::new(0),
            image: RefCell::new(None),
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
            text_offset: Cell::new(Vector::default()),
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
                transform.orientation * Vector::new(base.margin.get() + base.width.get(), 0.0, 0.0),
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
    fn set_position(&self, position: Vector) {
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
            let mut right_edge = Transform::identity();
            right_edge.translation = Vector::new(base.width.get(), 0.0, 0.0);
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
        let corner = transform.rotate_translate(Vector::new(0.0, 0.0, 0.0));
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
            transform.rotate_translate(Vector::new(base.width.get(), -base.height.get(), 0.0));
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
        let bitmap_width = BaseRichTextWindowBase::power_of_two(base.pixel_width.get());
        let bitmap_height = BaseRichTextWindowBase::power_of_two(base.pixel_height.get());
        let bitmap = &base.text_bitmap;
        if bitmap_height > 0
            && bitmap_width > 0
            && (bitmap.height.get() != bitmap_height || bitmap.width.get() != bitmap_width)
        {
            bitmap.release();
            bitmap.create(bitmap_width, bitmap_height);
            base.dirty_image.set(true);
            base.pitch.set(bitmap.width.get() * 2);
            if (base.pitch.get() & 3) != 0 {
                base.pitch
                    .set(base.pitch.get() - (base.pitch.get() & 3) + 4);
            }

            let pixels = vec![0u8; (base.pitch.get() * bitmap.height.get()) as usize];
            let source_format = PixelFormat::A1R5G5B5;
            let texture_format = PixelFormat::A1R5G5B5;
            let callback = Rc::new(
                |texture: &PipelineTexture,
                 color: u32,
                 rectangle: &Rc<crate::images::BigImageRectangle>,
                 uvs: &mut [crate::images::BigImageUv]| {
                    QuadCache::draw_image(texture.clone(), color, rectangle, uvs)
                },
            );
            let image_description = BigImageDescription::new(
                Some(RenderHost::pipeline()),
                Some(RenderHost::textures()),
                texture_format,
                BigImageSource {
                    bits: &pixels,
                    format: source_format,
                    width: bitmap.width.get(),
                    height: bitmap.height.get(),
                    stride: base.pitch.get(),
                },
                Some(callback),
            );
            if let Some(instance) = BigImage::create(&image_description) {
                *base.image.borrow_mut() = Some(instance);
            } else {
                Log::error("Failed to create BigImage instance.");
            }
        }
        if old_width != base.pixel_width.get() || old_height != base.pixel_height.get() {
            self.invalidate(true, true);
        }
        base.text_context.bind_to_dc(bitmap.device_context.get());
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
        if base.text_bitmap.device_context.get() == 0 || !base.dirty_layout.get() {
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
    *base.image.borrow_mut() = None;
    base.text_bitmap.delete();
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
    base.text_offset.set(Vector::default());
    this.invalidate(true, true);
    base.width.set(0.4);
    base.height.set(0.3);
    this.update_screen_rectangle();
    result
}

pub fn base_rich_text_window_hit_test<This: BaseRichTextWindow + ?Sized>(
    this: &This,
    mouse: Vector,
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
        let bitmap = &base.text_bitmap;
        gdi::select_clip_rgn(bitmap.device_context.get(), 0);
        let all = Rect {
            left: 0,
            top: 0,
            right: bitmap.width.get(),
            bottom: bitmap.height.get(),
        };
        let brush = gdi::create_solid_brush(0x000000);
        gdi::fill_rect(bitmap.device_context.get(), &all, brush);
        if brush != 0 {
            gdi::delete_object(brush);
        }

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

        let rows = bitmap.height.get();
        let size = rows * base.pitch.get();
        let mut pixels = vec![0u8; size as usize];
        let mut bitmap_info = BitmapInfo::default();
        bitmap_info.bmi_header.bi_size = 40;
        bitmap_info.bmi_header.bi_width = bitmap.width.get();
        bitmap_info.bmi_header.bi_height = -rows;
        bitmap_info.bmi_header.bi_planes = 1;
        bitmap_info.bmi_header.bi_bit_count = 16;
        bitmap_info.bmi_header.bi_size_image = size as u32;
        gdi::select_object(bitmap.device_context.get(), bitmap.previous_object.get());
        let copied = gdi::get_dib_bits(
            bitmap.device_context.get(),
            bitmap.bitmap.get(),
            0,
            rows as u32,
            &mut pixels,
            &mut bitmap_info,
        );
        gdi::select_object(bitmap.device_context.get(), bitmap.bitmap.get());
        if copied != 0 {
            let pitch = base.pitch.get() as usize;
            for row_index in 0..rows as usize {
                for column_index in 0..bitmap.width.get() as usize {
                    let offset = row_index * pitch + column_index * 2;
                    let value = u16::from_le_bytes([pixels[offset], pixels[offset + 1]]);
                    if value != 0 {
                        let value = value | 0x8000;
                        pixels[offset..offset + 2].copy_from_slice(&value.to_le_bytes());
                    }
                }
            }
        }

        let image = base.image.borrow().clone();
        if !base.frozen.get()
            && let Some(image) = image
        {
            if image.update_textures(
                &mut pixels,
                PixelFormat::A1R5G5B5,
                bitmap.width.get() as u32,
                bitmap.height.get() as u32,
                base.pitch.get(),
            ) == GeneralResult::Ok
            {
                base.dirty_image.set(false);
            } else {
                Log::error("Failed to set BigImage from a buffer.");
            }
        }
    }

    this.draw_model();
    let image = base.image.borrow().clone();
    if let Some(image) = image {
        let mut white = Vector::new(1.0, 1.0, 1.0);
        image.set_alpha(1.0);
        image.set_color(&mut white);

        let screen_rectangle = base.screen_rectangle.get();
        let destination = Rect {
            top: screen_rectangle.top,
            left: screen_rectangle.left,
            bottom: screen_rectangle.bottom + 1,
            right: screen_rectangle.right + 1,
        };
        let source = Rect {
            top: 0,
            left: 0,
            bottom: screen_rectangle.bottom - screen_rectangle.top + 1,
            right: screen_rectangle.right - screen_rectangle.left + 1,
        };
        image.render_rects(Some(source), destination);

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
    position: Vector,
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
    offset: Vector,
) {
    this.set_position(offset);
}
