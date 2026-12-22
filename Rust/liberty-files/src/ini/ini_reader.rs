use std::cell::RefCell;
use std::rc::Rc;

use liberty_platform::{Log, eq_ignore_case};

use super::ini_document::{IniDocument, IniEntry, IniSection, NONE_ENTRY, NONE_SECTION};
use super::ini_value::{self, IniValue, IniValueKind};
use crate::file_systems::FileSystem;
use crate::text::AsciiCase;

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug)]
pub struct IniPosition {
    pub section: i32,
    pub entry: i32,
    pub at_end: bool,
}

impl IniPosition {
    pub const START: IniPosition = IniPosition {
        section: 0,
        entry: -1,
        at_end: false,
    };

    pub const fn new(section: i32, entry: i32, at_end: bool) -> Self {
        IniPosition {
            section,
            entry,
            at_end,
        }
    }
}

thread_local! {
    static OPENING: RefCell<Option<Rc<dyn Fn()>>> = const { RefCell::new(None) };
}

#[derive(Debug)]
pub struct IniReader {
    document: IniDocument,
    position: IniPosition,
}

impl Default for IniReader {
    fn default() -> Self {
        Self::new()
    }
}

impl IniReader {
    pub fn new() -> Self {
        IniReader {
            document: IniDocument::empty(),
            position: IniPosition::START,
        }
    }

    pub fn position(&self) -> IniPosition {
        self.position
    }

    pub fn set_position(&mut self, position: IniPosition) {
        self.position = position;
    }

    pub fn file_name(&self) -> &str {
        &self.document.file_name
    }

    pub fn is_end(&self) -> bool {
        self.position.at_end
            || if self.position.entry < 0 {
                self.section().ends_file
            } else {
                self.entry().ends_file
            }
    }

    pub fn header(&self) -> &str {
        &self.section().name
    }

    pub fn name(&self) -> &str {
        &self.entry().name
    }

    pub fn value(&self) -> String {
        self.entry().value()
    }

    pub fn line(&self) -> String {
        if self.position.entry < 0 {
            String::new()
        } else {
            format!("{} = {}", self.entry().name, self.entry().value())
        }
    }

    pub fn parameter_count(&self) -> u32 {
        self.entry().values.len() as u32
    }

    fn section(&self) -> &IniSection {
        if (self.position.section as usize) < self.document.sections.len() {
            &self.document.sections[self.position.section as usize]
        } else {
            &NONE_SECTION
        }
    }

    fn entry(&self) -> &IniEntry {
        if self.position.entry >= 0 {
            &self.section().entries[self.position.entry as usize]
        } else {
            &NONE_ENTRY
        }
    }

    pub fn opening() -> Option<Rc<dyn Fn()>> {
        OPENING.with(|opening| opening.borrow().clone())
    }

    pub fn set_opening(opening: Option<Rc<dyn Fn()>>) {
        OPENING.with(|slot| *slot.borrow_mut() = opening);
    }

    pub fn open(&mut self, path: &str) -> bool {
        if let Some(opening) = Self::opening() {
            opening();
        }
        let content = match FileSystem::read_all_bytes(path) {
            Ok(content) => content,
            Err(_) => return false,
        };
        !content.is_empty() && self.load(IniDocument::parse(&content, path))
    }

    pub fn open_text(&mut self, text: &[u8]) -> bool {
        !text.is_empty() && self.load(IniDocument::parse_text(text, ""))
    }

    pub fn close(&mut self) {
        self.load(IniDocument::empty());
    }

    pub fn reset(&mut self) {
        self.position = IniPosition::START;
    }

    pub fn find_header(&mut self, name: &str) -> bool {
        self.reset();
        while self.read_header() {
            if self.is_header(name) {
                return true;
            }
        }
        false
    }

    pub fn is_header(&self, name: &str) -> bool {
        eq_ignore_case(self.header(), name)
    }

    pub fn is_value(&self, name: &str) -> bool {
        eq_ignore_case(self.name(), name)
    }

    pub fn read_header(&mut self) -> bool {
        let count = self.document.sections.len() as i32;
        let found = self.position.section + 1 < count;
        self.position = if found {
            IniPosition::new(self.position.section + 1, -1, false)
        } else {
            IniPosition::new(count, -1, true)
        };
        found
    }

    pub fn read_value(&mut self) -> bool {
        if self.position.entry + 1 < self.section().entries.len() as i32 {
            self.position.entry += 1;
            return true;
        }
        if self.position.section >= self.document.sections.len() as i32 - 1 {
            self.position.at_end = true;
        }
        false
    }

    pub fn is_empty(&self, index: u32) -> bool {
        index >= self.parameter_count()
            || self.document.is_text && self.entry().values[index as usize].text().is_empty()
    }

    pub fn get_bool(&self, index: u32) -> bool {
        let value = self.parameter(index);
        if value.kind() != IniValueKind::Field {
            return value.bool();
        }
        let text = value.text();
        if AsciiCase::equals_ignore_case(text, "true") || AsciiCase::equals_ignore_case(text, "1") {
            return true;
        }
        if !AsciiCase::equals_ignore_case(text, "false")
            && !AsciiCase::equals_ignore_case(text, "0")
        {
            Log::error(&format!(
                "Invalid bool value {text} in .ini file {}",
                self.file_name()
            ));
        }
        false
    }

    pub fn get_int(&self, index: u32) -> i32 {
        self.parameter(index).int()
    }

    pub fn get_float(&self, index: u32) -> f32 {
        self.parameter(index).float()
    }

    pub fn get_string(&self, index: u32) -> String {
        self.parameter(index).string()
    }

    fn load(&mut self, document: IniDocument) -> bool {
        self.document = document;
        self.reset();
        true
    }

    fn parameter(&self, index: u32) -> &IniValue {
        let values = &self.entry().values;
        if (index as usize) < values.len() {
            return &values[index as usize];
        }
        if self.document.is_text {
            return &ini_value::EMPTY_FIELD;
        }
        if self.position.entry >= 0 {
            Log::error(&format!(
                "header [{}] value {} missing parameter {index}",
                self.header(),
                self.name()
            ));
        }
        &ini_value::NONE
    }
}
