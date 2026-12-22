use std::cell::RefCell;
use std::io;
use std::sync::Arc;

use indexmap::{IndexMap, IndexSet};
use liberty_platform::{IgnoreCase, compare_ignore_case, eq_ignore_case};

use super::super::DataFile;
use super::super::data_file::Source;
use super::{not_found, parent, user_files};

#[derive(Default)]
struct MemoryStore {
    files: IndexMap<IgnoreCase, Arc<Vec<u8>>>,
    directories: IndexSet<IgnoreCase>,
}

pub(crate) enum State {
    File(String, Arc<Vec<u8>>),
    Directory(String),
    Missing,
}

thread_local! {
    static STORE: RefCell<MemoryStore> = RefCell::new(MemoryStore::default());
}

fn key(path: &str) -> IgnoreCase {
    IgnoreCase::new(path)
}

fn denied(path: &str) -> io::Error {
    io::Error::new(
        io::ErrorKind::PermissionDenied,
        format!("Access to the path '{path}' is denied."),
    )
}

fn has_directory(store: &MemoryStore, path: &str) -> bool {
    path == "/" || store.directories.contains(&key(path))
}

pub(crate) fn file(path: &str) -> Option<Arc<Vec<u8>>> {
    STORE.with(|store| store.borrow().files.get(&key(path)).cloned())
}

pub(crate) fn is_directory(path: &str) -> bool {
    STORE.with(|store| has_directory(&store.borrow(), path))
}

pub(crate) fn open(path: &str) -> io::Result<DataFile> {
    match file(path) {
        Some(bytes) => {
            let length = bytes.len() as u64;
            Ok(DataFile::new(Source::Memory(bytes), length))
        }
        None if is_directory(path) => Err(denied(path)),
        None => Err(io::Error::new(
            io::ErrorKind::NotFound,
            format!("Could not find file '{path}'."),
        )),
    }
}

pub(crate) fn write(path: &str, bytes: &[u8], append: bool) -> io::Result<()> {
    STORE.with(|store| {
        let mut store = store.borrow_mut();
        if !has_directory(&store, parent(path)) {
            return Err(not_found(path));
        }
        if has_directory(&store, path) {
            return Err(denied(path));
        }
        match store.files.get_mut(&key(path)) {
            Some(existing) if append => Arc::make_mut(existing).extend_from_slice(bytes),
            Some(existing) => *existing = Arc::new(bytes.to_vec()),
            None => {
                store.files.insert(key(path), Arc::new(bytes.to_vec()));
            }
        }
        Ok(())
    })?;
    user_files::persist(path);
    Ok(())
}

pub(crate) fn create_directory(path: &str) -> io::Result<()> {
    let mut created = Vec::new();
    let result = STORE.with(|store| {
        let mut store = store.borrow_mut();
        let mut current = String::new();
        for part in path.split('/').filter(|part| !part.is_empty()) {
            current.push('/');
            current.push_str(part);
            if store.files.contains_key(&key(&current)) {
                return Err(io::Error::new(io::ErrorKind::AlreadyExists, format!("Cannot create '{current}' because a file or directory with the same name already exists.")));
            }
            if store.directories.insert(key(&current)) {
                created.push(current.clone());
            }
        }
        Ok(())
    });
    for directory in created {
        user_files::persist(&directory);
    }
    result
}

pub(crate) fn delete_file(path: &str) -> io::Result<()> {
    let removed = STORE.with(|store| {
        let mut store = store.borrow_mut();
        if store.files.shift_remove(&key(path)).is_some() {
            return Ok(true);
        }
        if !has_directory(&store, parent(path)) {
            return Err(not_found(path));
        }
        if has_directory(&store, path) {
            return Err(denied(path));
        }
        Ok(false)
    })?;
    if removed {
        user_files::persist(path);
    }
    Ok(())
}

fn is_inside(path: &str, folder: &str) -> bool {
    path.len() > folder.len()
        && path.as_bytes()[folder.len()] == b'/'
        && eq_ignore_case(&path[..folder.len()], folder)
}

pub(crate) fn delete_directory(path: &str, recursive: bool) -> io::Result<()> {
    STORE.with(|store| {
        let mut store = store.borrow_mut();
        if path == "/" || !store.directories.contains(&key(path)) {
            return Err(not_found(path));
        }
        let occupied = store.files.keys().any(|file| is_inside(&file.0, path))
            || store
                .directories
                .iter()
                .any(|folder| is_inside(&folder.0, path));
        if occupied && !recursive {
            return Err(io::Error::other(format!(
                "The directory is not empty. : '{path}'"
            )));
        }
        store.files.retain(|file, _| !is_inside(&file.0, path));
        store
            .directories
            .retain(|folder| !is_inside(&folder.0, path) && !eq_ignore_case(&folder.0, path));
        Ok(())
    })?;
    user_files::persist(path);
    Ok(())
}

pub(crate) fn move_file(from: &str, to: &str) -> io::Result<()> {
    STORE.with(|store| {
        let mut store = store.borrow_mut();
        if !store.files.contains_key(&key(from)) {
            return Err(io::Error::new(
                io::ErrorKind::NotFound,
                format!("Could not find file '{from}'."),
            ));
        }
        if store.files.contains_key(&key(to)) || has_directory(&store, to) {
            return Err(io::Error::new(
                io::ErrorKind::AlreadyExists,
                format!("Cannot create a file when that file already exists. : '{to}'"),
            ));
        }
        if !has_directory(&store, parent(to)) {
            return Err(not_found(to));
        }
        if let Some(bytes) = store.files.shift_remove(&key(from)) {
            store.files.insert(key(to), bytes);
        }
        Ok(())
    })?;
    user_files::persist(from);
    user_files::persist(to);
    Ok(())
}

pub(crate) fn copy_in(to: &str, bytes: Vec<u8>, overwrite: bool) -> io::Result<()> {
    if !overwrite && file(to).is_some() {
        return Err(io::Error::new(
            io::ErrorKind::AlreadyExists,
            format!("The file '{to}' already exists."),
        ));
    }
    write(to, &bytes, false)
}

pub(crate) fn entries(path: &str) -> Option<Vec<(String, bool)>> {
    STORE.with(|store| {
        let store = store.borrow();
        if !has_directory(&store, path) {
            return None;
        }
        let mut entries: Vec<(String, bool)> = Vec::new();
        for folder in &store.directories {
            if eq_ignore_case(parent(&folder.0), path) && folder.0 != "/" {
                entries.push((name_of(&folder.0).to_string(), true));
            }
        }
        for file in store.files.keys() {
            if eq_ignore_case(parent(&file.0), path) {
                entries.push((name_of(&file.0).to_string(), false));
            }
        }
        entries.sort_by(|left, right| compare_ignore_case(&left.0, &right.0));
        Some(entries)
    })
}

fn name_of(path: &str) -> &str {
    path.rsplit('/').next().unwrap_or(path)
}

pub(crate) fn load_directory(path: &str) {
    STORE.with(|store| {
        let mut store = store.borrow_mut();
        let mut current = String::new();
        for part in path.split('/').filter(|part| !part.is_empty()) {
            current.push('/');
            current.push_str(part);
            store.directories.insert(key(&current));
        }
    });
}

pub(crate) fn load_file(path: &str, bytes: Vec<u8>) {
    load_directory(parent(path));
    STORE.with(|store| {
        store.borrow_mut().files.insert(key(path), Arc::new(bytes));
    });
}

pub(crate) fn state(path: &str) -> State {
    STORE.with(|store| {
        let store = store.borrow();
        if let Some((stored, bytes)) = store.files.get_key_value(&key(path)) {
            return State::File(stored.0.clone(), bytes.clone());
        }
        match store.directories.get(&key(path)) {
            Some(stored) => State::Directory(stored.0.clone()),
            None => State::Missing,
        }
    })
}
