mod archive;
mod memory_store;
mod opfs;
mod pack;
mod provisioning;
mod user_files;

use std::io;

use liberty_platform::{eq_ignore_case, starts_with_ignore_case};

use super::DataFile;

pub use archive::{Archive, find_archive, installed_version, provision_archive};
pub use provisioning::{Progress, data_ready, open_storage, pending_writes};

pub(crate) use pack::read as read_pack;

pub const DATA_FOLDER: &str = "/data";

pub const USER_FOLDER: &str = "/user";

const CURRENT_DIRECTORY: &str = "/";

enum Location {
    Data(String),
    Memory(String),
}

pub(crate) fn normalize(path: &str) -> String {
    let path = path.replace('\\', "/");
    let path = if path.len() >= 2 && path.as_bytes()[1] == b':' {
        path[2..].to_string()
    } else {
        path
    };
    let joined = if path.starts_with('/') {
        path
    } else {
        format!("{CURRENT_DIRECTORY}/{path}")
    };
    let mut parts: Vec<&str> = Vec::new();
    for part in joined.split('/') {
        match part {
            "" | "." => {}
            ".." => {
                parts.pop();
            }
            _ => parts.push(part),
        }
    }
    format!("/{}", parts.join("/"))
}

pub(crate) fn parent(path: &str) -> &str {
    match path.rfind('/') {
        Some(0) | None => "/",
        Some(end) => &path[..end],
    }
}

fn locate(path: &str) -> Location {
    let normalized = normalize(path);
    if eq_ignore_case(&normalized, DATA_FOLDER) {
        return Location::Data(String::new());
    }
    if normalized.len() > DATA_FOLDER.len()
        && normalized.as_bytes()[DATA_FOLDER.len()] == b'/'
        && starts_with_ignore_case(&normalized, DATA_FOLDER)
    {
        return Location::Data(normalized[DATA_FOLDER.len() + 1..].to_string());
    }
    Location::Memory(normalized)
}

fn read_only(path: &str) -> io::Error {
    io::Error::new(
        io::ErrorKind::PermissionDenied,
        format!("Access to the path '{path}' is denied."),
    )
}

pub(crate) fn mount_data(_root: &str) {}

pub(crate) fn unmount_data() {}

pub(crate) fn full_path(path: &str) -> String {
    normalize(path)
}

pub(crate) fn exists(path: &str) -> bool {
    file_exists(path) || directory_exists(path)
}

pub(crate) fn file_exists(path: &str) -> bool {
    match locate(path) {
        Location::Data(relative) => pack::file(&relative).is_some(),
        Location::Memory(path) => memory_store::file(&path).is_some(),
    }
}

pub(crate) fn directory_exists(path: &str) -> bool {
    match locate(path) {
        Location::Data(relative) => pack::is_directory(&relative),
        Location::Memory(path) => memory_store::is_directory(&path),
    }
}

pub(crate) fn read_all_bytes(path: &str) -> io::Result<Vec<u8>> {
    let file = open(path)?;
    let mut bytes = vec![0u8; file.length() as usize];
    let read = file.read_at(0, &mut bytes)?;
    bytes.truncate(read);
    Ok(bytes)
}

pub(crate) fn open(path: &str) -> io::Result<DataFile> {
    match locate(path) {
        Location::Data(relative) => pack::open(&relative, path),
        Location::Memory(path) => memory_store::open(&path),
    }
}

pub(crate) fn write(path: &str, bytes: &[u8], append: bool) -> io::Result<()> {
    match locate(path) {
        Location::Data(_) => Err(read_only(path)),
        Location::Memory(path) => memory_store::write(&path, bytes, append),
    }
}

pub(crate) fn create_directory(path: &str) -> io::Result<()> {
    match locate(path) {
        Location::Data(relative) if pack::is_directory(&relative) => Ok(()),
        Location::Data(_) => Err(read_only(path)),
        Location::Memory(path) => memory_store::create_directory(&path),
    }
}

pub(crate) fn delete_file(path: &str) -> io::Result<()> {
    match locate(path) {
        Location::Data(_) => Err(read_only(path)),
        Location::Memory(path) => memory_store::delete_file(&path),
    }
}

pub(crate) fn delete_directory(path: &str, recursive: bool) -> io::Result<()> {
    match locate(path) {
        Location::Data(_) => Err(read_only(path)),
        Location::Memory(path) => memory_store::delete_directory(&path, recursive),
    }
}

pub(crate) fn replace(path: &str, bytes: &[u8]) -> io::Result<()> {
    write(path, bytes, false)
}

pub(crate) fn move_file(from: &str, to: &str) -> io::Result<()> {
    match (locate(from), locate(to)) {
        (Location::Memory(from), Location::Memory(to)) => memory_store::move_file(&from, &to),
        (Location::Data(_), _) => Err(read_only(from)),
        _ => Err(read_only(to)),
    }
}

pub(crate) fn copy_file(from: &str, to: &str, overwrite: bool) -> io::Result<()> {
    match locate(to) {
        Location::Data(_) => Err(read_only(to)),
        Location::Memory(target) => {
            let bytes = read_all_bytes(from)?;
            memory_store::copy_in(&target, bytes, overwrite)
        }
    }
}

pub(crate) fn entries(directory: &str) -> io::Result<Vec<(String, bool)>> {
    match locate(directory) {
        Location::Data(relative) => pack::entries(&relative).ok_or_else(|| not_found(directory)),
        Location::Memory(path) => memory_store::entries(&path).ok_or_else(|| not_found(directory)),
    }
}

pub(crate) fn not_found(path: &str) -> io::Error {
    io::Error::new(
        io::ErrorKind::NotFound,
        format!("Could not find a part of the path '{path}'."),
    )
}
