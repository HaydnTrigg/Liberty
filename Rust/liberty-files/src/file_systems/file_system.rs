use std::collections::VecDeque;
use std::io;
use std::sync::RwLock;

use liberty_platform::{Host, eq_ignore_case};

use super::DataFile;
use super::file_name_pattern;

#[cfg(not(target_arch = "wasm32"))]
use super::native as backend;

#[cfg(target_arch = "wasm32")]
use super::web as backend;

static PROGRAM_FILES: RwLock<Vec<(String, &'static [u8])>> = RwLock::new(Vec::new());

pub struct FileSystem;

impl FileSystem {
    pub fn join(first: &str, second: &str) -> String {
        if first.is_empty() {
            return second.to_string();
        }
        if second.is_empty() {
            return first.to_string();
        }
        let separated = first.ends_with(['\\', '/']) || second.starts_with(['\\', '/']);
        if separated {
            format!("{first}{second}")
        } else {
            format!("{first}{}{second}", std::path::MAIN_SEPARATOR)
        }
    }

    pub fn full_path(path: &str) -> String {
        if path.is_empty() {
            panic!("The value cannot be an empty string. (Parameter 'path')");
        }
        backend::full_path(path)
    }

    pub fn add_program_file(name: &str, bytes: &'static [u8]) {
        let path = backend::full_path(&Self::join(&Host::base_directory().to_string_lossy(), name));
        PROGRAM_FILES
            .write()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .push((path, bytes));
    }

    pub fn exists(path: &str) -> bool {
        !path.is_empty() && (backend::exists(path) || program_file(path).is_some())
    }

    pub fn file_exists(path: &str) -> bool {
        !path.is_empty() && (backend::file_exists(path) || program_file(path).is_some())
    }

    pub fn directory_exists(path: &str) -> bool {
        !path.is_empty() && backend::directory_exists(path)
    }

    pub fn read_all_bytes(path: &str) -> io::Result<Vec<u8>> {
        backend::read_all_bytes(checked(path)?)
            .or_else(|error| program_file(path).map(<[u8]>::to_vec).ok_or(error))
    }

    pub fn open(path: &str) -> io::Result<DataFile> {
        backend::open(checked(path)?)
    }

    pub fn write_all_bytes(path: &str, bytes: &[u8]) -> io::Result<()> {
        backend::write(checked(path)?, bytes, false)
    }

    pub fn replace_all_bytes(path: &str, bytes: &[u8]) -> io::Result<()> {
        backend::replace(checked(path)?, bytes)
    }

    pub fn append_all_bytes(path: &str, bytes: &[u8]) -> io::Result<()> {
        backend::write(checked(path)?, bytes, true)
    }

    pub fn create_directory(path: &str) -> io::Result<()> {
        backend::create_directory(checked(path)?)
    }

    pub fn delete_file(path: &str) -> io::Result<()> {
        backend::delete_file(checked(path)?)
    }

    pub fn delete_directory(path: &str, recursive: bool) -> io::Result<()> {
        backend::delete_directory(checked(path)?, recursive)
    }

    pub fn move_file(from: &str, to: &str) -> io::Result<()> {
        backend::move_file(checked(from)?, checked(to)?)
    }

    pub fn copy_file(from: &str, to: &str, overwrite: bool) -> io::Result<()> {
        backend::copy_file(checked(from)?, checked(to)?, overwrite)
    }

    pub fn enumerate_file_system_entries(
        directory: &str,
        pattern: &str,
    ) -> io::Result<Vec<String>> {
        Ok(backend::entries(checked(directory)?)?
            .into_iter()
            .filter(|(name, _)| file_name_pattern::matches(pattern, name))
            .map(|(name, _)| Self::join(directory, &name))
            .collect())
    }

    pub fn enumerate_files(
        directory: &str,
        pattern: &str,
        all_directories: bool,
    ) -> io::Result<Vec<String>> {
        let mut files = Vec::new();
        let mut pending = VecDeque::from([directory.to_string()]);
        let mut first = true;
        while let Some(folder) = pending.pop_front() {
            let entries = match backend::entries(checked(&folder)?) {
                Ok(entries) => entries,
                Err(error) if first => return Err(error),
                Err(_) => continue,
            };
            first = false;
            for (name, is_directory) in entries {
                let path = Self::join(&folder, &name);
                if is_directory {
                    if all_directories {
                        pending.push_back(path);
                    }
                } else if file_name_pattern::matches(pattern, &name) {
                    files.push(path);
                }
            }
        }
        Ok(files)
    }

    pub(crate) fn mount_data(root: &str) {
        backend::mount_data(root);
    }

    pub(crate) fn unmount_data() {
        backend::unmount_data();
    }
}

fn program_file(path: &str) -> Option<&'static [u8]> {
    let path = backend::full_path(path);
    PROGRAM_FILES
        .read()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
        .iter()
        .find(|(name, _)| eq_ignore_case(name, &path))
        .map(|(_, bytes)| *bytes)
}

fn checked(path: &str) -> io::Result<&str> {
    if path.is_empty() {
        Err(io::Error::new(
            io::ErrorKind::InvalidInput,
            "The value cannot be an empty string. (Parameter 'path')",
        ))
    } else {
        Ok(path)
    }
}
