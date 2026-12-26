use crate::common::DisplayManager;
use crate::common::OpenGl;
use crate::interface::Picture;
use crate::interface::PictureSource;
use liberty_graphics::PixelFormat;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::interop::Rect;
use liberty_video::MovieFrame;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct MoviePicture {
    picture: RefCell<Option<Picture>>,
}

impl MoviePicture {
    pub fn new() -> Rc<Self> {
        Rc::new(Self::default())
    }
    pub fn delete(&self) {
        *self.picture.borrow_mut() = None;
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
        let source = PictureSource {
            bits: frame.pixels(),
            format: PixelFormat::X8R8G8B8,
            width: frame.width() as i32,
            height: frame.height() as i32,
            stride: frame.stride() as i32,
        };
        let mut picture = self.picture.borrow_mut();
        if picture
            .as_ref()
            .is_some_and(|picture| picture.size() != (source.width, source.height))
        {
            *picture = None;
        }
        match picture.as_ref() {
            Some(current) => {
                if !current.update(&source) {
                    return;
                }
            }
            None => {
                let Some(created) = Picture::create(PixelFormat::X8R8G8B8, &source) else {
                    Log::error("Failed to create a picture for a movie!");
                    return;
                };
                *picture = Some(created);
            }
        }
        let Some(picture) = picture.as_ref() else {
            return;
        };

        if !DisplayManager::begin_scene() {
            return;
        }
        OpenGl::set_viewport_to_camera(None);
        OpenGl::clear_color(0.0, 0.0, 0.0, 1.0);
        OpenGl::clear(true, true);
        let (width, height) = picture.size();
        picture.draw(Self::place(width, height));
        DisplayManager::end_scene();
        DisplayManager::swap_buffers();
    }
}
