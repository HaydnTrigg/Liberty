use std::any::Any;

pub trait ISave: Any {
    fn file(&self) -> String;
    fn write_header(&self, name: Option<&str>);
    fn write_float(&self, key: Option<&str>, value: f32);
    fn write_uint(&self, key: Option<&str>, value: u32);
    fn write_int(&self, key: Option<&str>, value: i32);
    fn write_string(&self, key: Option<&str>, value: Option<&str>);
    fn write_line(&self, text: Option<&str>);
}
