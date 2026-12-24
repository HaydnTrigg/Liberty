use crate::common::TextSize;
use std::any::Any;

pub trait IFont: Any {
    fn get_nickname(&self) -> String;
    fn get_fixed_height(&self) -> f32;
    fn get_font_handle(&self) -> isize;
    fn get_char_width(&self, character: u16) -> f32;
    fn get_height(&self) -> i32;
    fn get_pixel_height(&self) -> i32;
    fn get_size(&self, text: Option<&str>, length: i32) -> TextSize;
    fn get_raster_size(&self, text: Option<&str>, length: i32) -> TextSize;
    fn get_raster_scale(&self) -> f32;
    fn count_fit(&self, width: u32, text: &str, length: i32) -> i32;
    fn get_widths(&self, text: &str, length: i32, widths: &mut [i32]);
}
