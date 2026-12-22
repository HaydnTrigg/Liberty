use std::sync::{Arc, Mutex};

use liberty_platform::Log;

use super::text_module::TextModule;
use crate::file_systems::FileSystem;

static MODULES: Mutex<Vec<Arc<TextModule>>> = Mutex::new(Vec::new());

pub struct TextLibrary;

impl TextLibrary {
    pub fn add_module(path: &str) {
        let module = match read(path) {
            Ok(module) => module,
            Err(message) => {
                Log::error(&format!("Text: {path} could not be read: {message}"));
                TextModule::empty()
            }
        };
        MODULES
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .push(Arc::new(module));
    }

    pub fn try_find_string(ids: u32) -> Option<String> {
        module(ids)?.find_string(ids as u16)
    }

    pub fn try_find_infocard(ids: u32) -> Option<String> {
        module(ids)?.find_infocard(ids as u16)
    }
}

fn read(path: &str) -> Result<TextModule, String> {
    let embedded = ["Text\\", "Text/"].iter().find_map(|folder| {
        let prefix = path.get(..folder.len())?;
        if prefix.eq_ignore_ascii_case(folder) {
            liberty_text::table(&path[folder.len()..])
        } else {
            None
        }
    });
    match embedded {
        Some(content) => TextModule::read(content, path),
        None => TextModule::read(
            &FileSystem::read_all_bytes(path).map_err(|error| error.to_string())?,
            path,
        ),
    }
}

fn module(ids: u32) -> Option<Arc<TextModule>> {
    let index = (ids >> 16) as usize;
    MODULES
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
        .get(index)
        .cloned()
}
