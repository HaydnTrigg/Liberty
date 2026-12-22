use crate::common::DisplayManager;
use crate::common::OpenGl;
use crate::common::QuadCache;
use crate::images::BigImage;
use crate::images::BigImageDescription;
use crate::images::BigImageRectangle;
use crate::images::BigImageRenderCallback;
use crate::images::BigImageSource;
use crate::images::BigImageUv;
use crate::images::UpdatableBigImageBase;
use liberty_engine::mathematics::Vector;
use liberty_files::file_systems::GeneralResult;
use liberty_graphics::CompareFunction;
use liberty_graphics::CullMode;
use liberty_graphics::PipelineTexture;
use liberty_graphics::PixelFormat;
use liberty_graphics::ScopedState;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::interop::Rect;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use liberty_video::MovieFrame;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MoviePicture {
    pub this: Weak<Self>,
    pub image: RefCell<Option<Rc<dyn UpdatableBigImageBase>>>,
    pub width: Cell<i32>,
    pub height: Cell<i32>,
}

impl MoviePicture {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            image: RefCell::new(Default::default()),
            width: Cell::new(Default::default()),
            height: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        *self.image.borrow_mut() = None;
    }
    pub fn place(width: i32, height: i32) -> Rect {
        let mut scale = 1.0f32;
        let scale_width = DisplayManager::screen_width() as f32 / width as f32;
        if scale_width < scale {
            scale = scale_width;
        }
        let scale_height = DisplayManager::screen_height() as f32 / height as f32;
        if scale_height < scale {
            scale = scale_height;
        }
        let drawn_width = FloatConversion::float_to_int(width as f32 * scale);
        let drawn_height = FloatConversion::float_to_int(height as f32 * scale);
        let mut destination = Rect::default();
        destination.left = (DisplayManager::screen_width() - drawn_width) / 2;
        destination.top = (DisplayManager::screen_height() - drawn_height) / 2;
        destination.right = destination.left + drawn_width;
        destination.bottom = destination.top + drawn_height;
        destination
    }
    pub fn show(&self, frame: &MovieFrame) {
        let format = PixelFormat::X8R8G8B8;
        let mut pixels = frame.pixels().to_vec();
        let frame_width = frame.width() as i32;
        let frame_height = frame.height() as i32;
        let frame_stride = frame.stride() as i32;
        if self.image.borrow().is_some()
            && (frame_width != self.width.get() || frame_height != self.height.get())
        {
            *self.image.borrow_mut() = None;
        }
        let current = self.image.borrow().clone();
        let image = match current {
            None => {
                let source_format = format;
                let callback: BigImageRenderCallback = Rc::new(
                    |texture: &PipelineTexture,
                     color: u32,
                     rect: &Rc<BigImageRectangle>,
                     tile_uvs: &mut [BigImageUv]| {
                        QuadCache::draw_image(texture.clone(), color, rect, tile_uvs)
                    },
                );
                let image_description = BigImageDescription::new(
                    Some(RenderHost::pipeline()),
                    Some(RenderHost::textures()),
                    format,
                    BigImageSource {
                        bits: &pixels,
                        format: source_format,
                        width: frame_width,
                        height: frame_height,
                        stride: frame_stride,
                    },
                    Some(callback),
                );
                let Some(instance) = BigImage::create(&image_description) else {
                    Log::error("Failed to create a BigImage for a movie!");
                    return;
                };
                let instance: Rc<dyn UpdatableBigImageBase> = instance;
                *self.image.borrow_mut() = Some(instance.clone());
                self.width.set(frame_width);
                self.height.set(frame_height);
                instance
            }
            Some(image) => {
                if image.update_textures(
                    &mut pixels,
                    format,
                    self.width.get() as u32,
                    self.height.get() as u32,
                    frame_stride,
                ) != GeneralResult::Ok
                {
                    return;
                }
                image
            }
        };

        if !DisplayManager::begin_scene() {
            return;
        }
        OpenGl::set_viewport_to_camera(None);
        OpenGl::clear_color(0.0, 0.0, 0.0, 1.0);
        OpenGl::clear(true, true);
        OpenGl::ortho_screen();

        let pipeline = RenderHost::pipeline();
        let _cull = ScopedState::new(&pipeline, |states| &mut states.cull_mode, CullMode::None);
        let _z_function = ScopedState::new(
            &pipeline,
            |states| &mut states.z_function,
            CompareFunction::Always,
        );
        let _z_write = ScopedState::new(&pipeline, |states| &mut states.z_write_enable, false);
        let _z_enable = ScopedState::new(&pipeline, |states| &mut states.z_enable, false);
        let _blend = ScopedState::new(&pipeline, |states| &mut states.alpha_blend_enable, false);
        MaterialStates::modulate(pipeline.borrow_mut().stage(0));
        MaterialStates::disable(pipeline.borrow_mut().stage(1));

        let destination = Self::place(self.width.get(), self.height.get());
        let mut color = Vector::new(1.0, 1.0, 1.0);
        image.set_alpha(1.0);
        image.set_color(&mut color);
        image.render_rects(None, destination);

        DisplayManager::end_scene();
        DisplayManager::swap_buffers();
    }
}
