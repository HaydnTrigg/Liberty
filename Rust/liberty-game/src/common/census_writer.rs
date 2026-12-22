use crate::common::CensusScope;
use crate::common::Csys;
use crate::common::StringId;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::Numbers;
use liberty_platform::latin1_bytes;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CensusWriter {
    pub this: Weak<Self>,
    file: RefCell<Vec<u8>>,
    failed: Cell<bool>,
    path: RefCell<String>,
    lengths: RefCell<Vec<i32>>,
    file_path: RefCell<String>,
}

impl CensusWriter {
    fn new(file: Vec<u8>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            file: RefCell::new(file),
            failed: Cell::new(Default::default()),
            path: RefCell::new("".to_string()),
            lengths: RefCell::new(Default::default()),
            file_path: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn create(path: &str) -> Option<Rc<CensusWriter>> {
        if path.is_empty() || FileSystem::write_all_bytes(path, &[]).is_err() {
            return None;
        }
        let census = CensusWriter::new(Vec::new());
        *census.file_path.borrow_mut() = path.to_string();
        Some(census)
    }
    pub fn close(&self) -> bool {
        let bytes = std::mem::take(&mut *self.file.borrow_mut());
        if FileSystem::write_all_bytes(&self.file_path.borrow(), &bytes).is_err() {
            self.failed.set(true);
        }
        !self.failed.get()
    }
    pub fn section(&self, name: Option<&str>) {
        self.write(&format!("[{}]", name.unwrap_or("")));
    }
    pub fn push(&self, name: String) {
        let mut path = self.path.borrow_mut();
        self.lengths
            .borrow_mut()
            .push(path.encode_utf16().count() as i32);
        if !path.is_empty() && !name.starts_with('[') {
            path.push('.');
        }
        path.push_str(&name);
    }
    pub fn pop(&self) {
        let length = self.lengths.borrow_mut().pop();
        if let Some(length) = length {
            let mut path = self.path.borrow_mut();
            let units: Vec<u16> = path.encode_utf16().take(length as usize).collect();
            *path = String::from_utf16_lossy(&units);
        }
    }
    fn line(&self, key: Option<&str>, value: &str) {
        let path = self.path.borrow().clone();
        let key = key.unwrap_or("");
        let dot = !path.is_empty() && !key.is_empty() && !key.starts_with('[');
        self.write(&format!(
            "{}{}{} = {}",
            path,
            if dot { "." } else { "" },
            key,
            value
        ));
    }
    fn write(&self, text: &str) {
        let mut file = self.file.borrow_mut();
        file.extend_from_slice(&latin1_bytes(text));
        file.extend_from_slice(b"\r\n");
    }
    pub fn text(&self, key: Option<&str>, value: Option<&str>) {
        let Some(value) = value else {
            self.line(key, "(null)");
            return;
        };
        let mut quoted = String::from("\"");
        for character in latin1_bytes(value) {
            if character == 0 {
                break;
            }
            match character {
                b'"' => quoted.push_str("\\\""),
                b'\\' => quoted.push_str("\\\\"),
                b'\n' => quoted.push_str("\\n"),
                b'\r' => quoted.push_str("\\r"),
                b'\t' => quoted.push_str("\\t"),
                _ => {
                    if !(0x20..0x7F).contains(&character) {
                        quoted.push_str(&format!("\\x{:02x}", character));
                    } else {
                        quoted.push(character as char);
                    }
                }
            }
        }
        quoted.push('"');
        self.line(key, &quoted);
    }
    pub fn wide(&self, key: Option<&str>, value: Option<&str>) {
        let Some(value) = value else {
            self.line(key, "(null)");
            return;
        };
        let mut narrow = String::from("\"");
        for character in value.encode_utf16() {
            if character == 0 {
                break;
            }
            if (0x20..0x7F).contains(&character)
                && character != b'\\' as u16
                && character != b'"' as u16
            {
                narrow.push(character as u8 as char);
            } else {
                narrow.push_str(&format!("\\u{:04x}", character));
            }
        }
        narrow.push('"');
        self.line(key, &narrow);
    }
    pub fn integer(&self, key: Option<&str>, value: i64) {
        self.line(key, &value.to_string());
    }
    pub fn integer_value(&self, key: Option<&str>, value: StringId) {
        self.integer(key, value.0 as i32 as i64);
    }
    pub fn hex(&self, key: Option<&str>, value: u32) {
        self.line(key, &format!("0x{:08x}", value));
    }
    pub fn real(&self, key: Option<&str>, value: f32) {
        self.line(key, &CensusWriter::format_real(value));
    }
    pub fn double(&self, key: Option<&str>, value: f64) {
        self.line(
            key,
            &format!(
                "{} (0x{:016x})",
                CensusWriter::format_float(value, 17),
                value.to_bits()
            ),
        );
    }
    pub fn flag(&self, key: Option<&str>, value: bool) {
        self.line(key, if value { "true" } else { "false" });
    }
    pub fn vector(&self, key: Option<&str>, value: Vector) {
        self.line(
            key,
            &format!(
                "{}, {}, {}",
                CensusWriter::format_real(value.x),
                CensusWriter::format_real(value.y),
                CensusWriter::format_real(value.z)
            ),
        );
    }
    pub fn matrix(&self, key: Option<&str>, value: Matrix3) {
        let mut numbers = Vec::new();
        for row in 0..3 {
            for column in 0..3 {
                numbers.push(CensusWriter::format_real(value.get(row, column)));
            }
        }
        self.line(key, &numbers.join(", "));
    }
    pub fn csys(&self, key: &str, value: &Rc<Csys>) {
        let scope = CensusScope::new(self.rc(), key);
        self.vector(Some("pos"), value.position.get());
        self.matrix(Some("orient"), value.orientation.get());
        drop(scope);
    }
    pub fn format_float(value: f64, digits: i32) -> String {
        if value.is_nan() {
            return "nan".to_string();
        }
        if value.is_infinite() {
            return if value < 0.0 {
                "-inf".to_string()
            } else {
                "inf".to_string()
            };
        }
        Numbers::format_g_with(value, digits, 2)
    }
    pub fn format_real(value: f32) -> String {
        format!(
            "{} (0x{:08x})",
            CensusWriter::format_float(value as f64, 9),
            value.to_bits()
        )
    }
}
