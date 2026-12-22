use std::cell::RefCell;
use std::rc::Rc;

use indexmap::IndexMap;

use super::ProfileSection;
use crate::file_systems::FileSystem;
use crate::text::AsciiLowerCaseKey;

const LINE_LENGTH: usize = 1023;

#[derive(Debug)]
pub struct ProfileFile {
    sections: IndexMap<AsciiLowerCaseKey, ProfileSection>,
}

thread_local! {
    static NONE: Rc<ProfileFile> = Rc::new(ProfileFile::new(""));
    static DACOM: RefCell<Rc<ProfileFile>> = RefCell::new(ProfileFile::none());
}

impl ProfileFile {
    fn new(text: &str) -> Self {
        let mut file = ProfileFile {
            sections: IndexMap::new(),
        };
        let lines: Vec<&str> = text.split('\n').collect();
        let mut name: Option<String> = None;
        let mut section: Vec<String> = Vec::new();
        for index in 0..lines.len() {
            let raw = if index > 0 && lines[index].starts_with('\r') {
                &lines[index][1..]
            } else {
                lines[index]
            };
            let mut line = raw.trim_start_matches(' ');
            if is_header(line) {
                file.add(name.take(), std::mem::take(&mut section));
                name = Some(line[1..line.find(']').unwrap_or(0)].to_string());
                continue;
            }
            if index < lines.len() - 1 && !is_header(lines[index + 1]) {
                line = line.strip_suffix('\r').unwrap_or(line);
            } else if line.is_empty() {
                continue;
            }
            if let Some((end, _)) = line.char_indices().nth(LINE_LENGTH) {
                line = &line[..end];
            }
            section.push(if line.is_empty() {
                " ".to_string()
            } else {
                line.trim_end_matches('\r').to_string()
            });
        }
        file.add(name, section);
        file
    }

    pub fn none() -> Rc<ProfileFile> {
        NONE.with(Rc::clone)
    }

    pub fn dacom() -> Rc<ProfileFile> {
        DACOM.with(|dacom| dacom.borrow().clone())
    }

    pub fn open_dacom(path: &str) -> bool {
        let Ok(bytes) = FileSystem::read_all_bytes(path) else {
            return false;
        };
        let file = Rc::new(ProfileFile::new(
            &bytes.iter().map(|&byte| byte as char).collect::<String>(),
        ));
        DACOM.with(|dacom| *dacom.borrow_mut() = file);
        true
    }

    pub fn section(&self, name: &str) -> &ProfileSection {
        self.sections
            .get(&AsciiLowerCaseKey::new(name))
            .unwrap_or(ProfileSection::none())
    }

    fn add(&mut self, name: Option<String>, mut lines: Vec<String>) {
        if let Some(name) = name {
            lines.push(String::new());
            self.sections
                .entry(AsciiLowerCaseKey(name))
                .or_insert_with(|| ProfileSection::new(lines));
        }
    }
}

fn is_header(line: &str) -> bool {
    line.starts_with('[') && line.find(']').is_some_and(|end| end > 0)
}
