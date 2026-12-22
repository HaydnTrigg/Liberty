use crate::common::ISave;
use crate::server::players::PlayerFiles;
use liberty_files::file_systems::FileSystem;
use liberty_platform::latin1_bytes;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SaveGameWriter {
    pub this: Weak<Self>,
    stream: RefCell<Vec<u8>>,
    closed: Cell<bool>,
    flush_failed: Cell<bool>,
    path: String,
}

impl SaveGameWriter {
    const SAVE_BUFFER_SIZE: i32 = 1048576;
    fn new(path: String) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            stream: RefCell::new(Vec::with_capacity(Self::SAVE_BUFFER_SIZE as usize)),
            closed: Cell::new(false),
            flush_failed: Cell::new(false),
            path,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn open(path: &str) -> Option<Rc<SaveGameWriter>> {
        if FileSystem::write_all_bytes(path, &[]).is_err() {
            return None;
        }
        Some(SaveGameWriter::new(path.to_string()))
    }
    pub fn dispose(&self) {
        self.close();
    }
    pub fn close(&self) {
        if !self.closed.get() {
            self.failed();
            self.closed.set(true);
        }
    }
    pub fn failed(&self) -> bool {
        if self.closed.get() {
            return false;
        }
        let pending = std::mem::take(&mut *self.stream.borrow_mut());
        if !pending.is_empty() && FileSystem::append_all_bytes(&self.path, &pending).is_err() {
            self.flush_failed.set(true);
        }
        self.flush_failed.get()
    }
    pub fn write_data(&self, data: &[u8], size: i32) {
        let mut stream = self.stream.borrow_mut();
        for &byte in &data[..size as usize] {
            if byte == b'\n' {
                stream.extend_from_slice(b"\r\n");
            } else {
                stream.push(byte);
            }
        }
    }
    pub fn write_text(&self, text: &str) {
        self.stream.borrow_mut().extend(latin1_bytes(text));
    }
    fn write_text_line(&self, text: &str) {
        let mut stream = self.stream.borrow_mut();
        stream.extend(latin1_bytes(text));
        stream.extend_from_slice(b"\r\n");
    }
}

impl Drop for SaveGameWriter {
    fn drop(&mut self) {
        self.close();
    }
}

impl ISave for SaveGameWriter {
    fn file(&self) -> String {
        self.stream
            .borrow()
            .iter()
            .map(|&byte| byte as char)
            .collect()
    }
    fn write_header(&self, name: Option<&str>) {
        self.write_text_line("");
        self.write_text_line(&format!("[{}]", name.unwrap_or("")));
    }
    fn write_float(&self, key: Option<&str>, value: f32) {
        self.write_text_line(&format!(
            "{} = {}",
            key.unwrap_or(""),
            PlayerFiles::save_number(value as f64)
        ));
    }
    fn write_uint(&self, key: Option<&str>, value: u32) {
        self.write_text_line(&format!("{} = {}", key.unwrap_or(""), value));
    }
    fn write_int(&self, key: Option<&str>, value: i32) {
        self.write_text_line(&format!("{} = {}", key.unwrap_or(""), value));
    }
    fn write_string(&self, key: Option<&str>, value: Option<&str>) {
        self.write_text_line(&format!("{} = {}", key.unwrap_or(""), value.unwrap_or("")));
    }
    fn write_line(&self, text: Option<&str>) {
        self.write_text_line(
            &text
                .map(|text| text.replace('\n', "\r\n"))
                .unwrap_or_default(),
        );
    }
}
