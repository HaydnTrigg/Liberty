use std::collections::HashMap;
use std::fs::{self, File, OpenOptions};
use std::io::{self, Write};
use std::path::{Path, PathBuf};
use std::sync::RwLock;

use liberty_platform::{IgnoreCase, compare_ignore_case, eq_ignore_case, starts_with_ignore_case};

use super::DataFile;
use super::data_file::Source;

const CASE_SENSITIVE: bool = !cfg!(windows);

struct DataIndex {
    roots: Vec<String>,
    folder: PathBuf,
    entries: HashMap<IgnoreCase, String>,
}

static DATA_INDEX: RwLock<Option<DataIndex>> = RwLock::new(None);

pub(crate) fn mount_data(root: &str) {
    if !CASE_SENSITIVE {
        return;
    }
    unmount_data();
    let folder = resolve(root);
    let mut entries = HashMap::new();
    index_folder(&folder, "", &mut entries);
    let roots = vec![separated(root), separated(&full_path(root))];
    let index = DataIndex {
        roots: roots
            .into_iter()
            .map(|root| root.trim_end_matches('/').to_string())
            .collect(),
        folder,
        entries,
    };
    *DATA_INDEX
        .write()
        .unwrap_or_else(|poisoned| poisoned.into_inner()) = Some(index);
}

pub(crate) fn unmount_data() {
    *DATA_INDEX
        .write()
        .unwrap_or_else(|poisoned| poisoned.into_inner()) = None;
}

fn index_folder(folder: &Path, prefix: &str, entries: &mut HashMap<IgnoreCase, String>) {
    let Ok(listing) = fs::read_dir(folder) else {
        return;
    };
    for entry in listing.flatten() {
        let name = entry.file_name().to_string_lossy().into_owned();
        let relative = if prefix.is_empty() {
            name
        } else {
            format!("{prefix}/{name}")
        };
        entries
            .entry(IgnoreCase(relative.clone()))
            .or_insert_with(|| relative.clone());
        if is_directory(&entry) {
            index_folder(&entry.path(), &relative, entries);
        }
    }
}

fn separated(path: &str) -> String {
    path.replace('\\', "/")
}

fn resolve(path: &str) -> PathBuf {
    if !CASE_SENSITIVE {
        return PathBuf::from(path);
    }
    let path = separated(path);
    if fs::symlink_metadata(&path).is_ok() {
        return PathBuf::from(path);
    }
    if let Some(found) = from_index(&path) {
        return found;
    }
    resolve_components(&path)
}

fn from_index(path: &str) -> Option<PathBuf> {
    let index = DATA_INDEX
        .read()
        .unwrap_or_else(|poisoned| poisoned.into_inner());
    let index = index.as_ref()?;
    let rest = index.roots.iter().find_map(|root| {
        if path.len() > root.len()
            && starts_with_ignore_case(path, root)
            && path.as_bytes().get(root.len()) == Some(&b'/')
        {
            path.get(root.len() + 1..)
        } else {
            None
        }
    })?;
    let components: Vec<&str> = rest
        .split('/')
        .filter(|component| !component.is_empty() && *component != ".")
        .collect();
    if components.contains(&"..") {
        return None;
    }
    if components.is_empty() {
        return Some(index.folder.clone());
    }
    index
        .entries
        .get(&IgnoreCase(components.join("/")))
        .map(|actual| index.folder.join(actual))
}

fn resolve_components(path: &str) -> PathBuf {
    let mut current = if path.starts_with('/') {
        PathBuf::from("/")
    } else {
        PathBuf::new()
    };
    for component in path.split('/') {
        if component.is_empty() || component == "." {
            continue;
        }
        if component == ".." {
            current.push("..");
            continue;
        }
        let candidate = current.join(component);
        if fs::symlink_metadata(&candidate).is_ok() {
            current = candidate;
            continue;
        }
        let folder = if current.as_os_str().is_empty() {
            Path::new(".")
        } else {
            current.as_path()
        };
        let found = fs::read_dir(folder).ok().and_then(|listing| {
            listing
                .flatten()
                .map(|entry| entry.file_name())
                .find(|name| eq_ignore_case(&name.to_string_lossy(), component))
        });
        match found {
            Some(name) => current.push(name),
            None => current.push(component),
        }
    }
    current
}

fn is_directory(entry: &fs::DirEntry) -> bool {
    match entry.file_type() {
        Ok(kind) if kind.is_symlink() => {
            fs::metadata(entry.path()).is_ok_and(|metadata| metadata.is_dir())
        }
        Ok(kind) => kind.is_dir(),
        Err(_) => false,
    }
}

#[cfg(windows)]
pub(crate) fn read_at(file: &File, buffer: &mut [u8], offset: u64) -> io::Result<usize> {
    std::os::windows::fs::FileExt::seek_read(file, buffer, offset)
}

#[cfg(unix)]
pub(crate) fn read_at(file: &File, buffer: &mut [u8], offset: u64) -> io::Result<usize> {
    std::os::unix::fs::FileExt::read_at(file, buffer, offset)
}

pub(crate) fn full_path(path: &str) -> String {
    if !CASE_SENSITIVE {
        return std::path::absolute(path)
            .map(|full| full.to_string_lossy().into_owned())
            .unwrap_or_else(|_| path.to_string());
    }
    let path = separated(path);
    let joined = if path.starts_with('/') {
        path
    } else {
        let current = std::env::current_dir()
            .map(|folder| folder.to_string_lossy().into_owned())
            .unwrap_or_default();
        format!("{current}/{path}")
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
    let mut full = format!("/{}", parts.join("/"));
    if joined.ends_with('/') && full.len() > 1 {
        full.push('/');
    }
    full
}

pub(crate) fn exists(path: &str) -> bool {
    fs::metadata(resolve(path)).is_ok()
}

pub(crate) fn file_exists(path: &str) -> bool {
    fs::metadata(resolve(path)).is_ok_and(|metadata| !metadata.is_dir())
}

pub(crate) fn directory_exists(path: &str) -> bool {
    fs::metadata(resolve(path)).is_ok_and(|metadata| metadata.is_dir())
}

pub(crate) fn read_all_bytes(path: &str) -> io::Result<Vec<u8>> {
    fs::read(resolve(path))
}

pub(crate) fn open(path: &str) -> io::Result<DataFile> {
    let file = File::open(resolve(path))?;
    let length = file.metadata()?.len();
    Ok(DataFile::new(Source::Native(file), length))
}

pub(crate) fn write(path: &str, bytes: &[u8], append: bool) -> io::Result<()> {
    let path = resolve(path);
    if append {
        OpenOptions::new()
            .append(true)
            .create(true)
            .open(path)?
            .write_all(bytes)
    } else {
        fs::write(path, bytes)
    }
}

pub(crate) fn create_directory(path: &str) -> io::Result<()> {
    fs::create_dir_all(resolve(path))
}

pub(crate) fn delete_file(path: &str) -> io::Result<()> {
    let path = resolve(path);
    match fs::remove_file(&path) {
        Err(error) if error.kind() == io::ErrorKind::NotFound && parent_exists(&path) => Ok(()),
        result => result,
    }
}

fn parent_exists(path: &Path) -> bool {
    match path.parent() {
        Some(parent) if !parent.as_os_str().is_empty() => parent.is_dir(),
        _ => true,
    }
}

pub(crate) fn delete_directory(path: &str, recursive: bool) -> io::Result<()> {
    let path = resolve(path);
    if recursive {
        fs::remove_dir_all(path)
    } else {
        fs::remove_dir(path)
    }
}

pub(crate) fn replace(path: &str, bytes: &[u8]) -> io::Result<()> {
    let target = resolve(path);
    let temporary = target.with_added_extension(format!("{}.tmp", std::process::id()));
    let result = fs::write(&temporary, bytes).and_then(|()| fs::rename(&temporary, &target));
    if result.is_err() {
        let _ = fs::remove_file(&temporary);
    }
    result
}

pub(crate) fn move_file(from: &str, to: &str) -> io::Result<()> {
    let from = resolve(from);
    let to = resolve(to);
    if fs::symlink_metadata(&to).is_ok() {
        return Err(io::Error::new(
            io::ErrorKind::AlreadyExists,
            format!(
                "Cannot create a file when that file already exists. : '{}'",
                to.display()
            ),
        ));
    }
    fs::rename(from, to)
}

pub(crate) fn copy_file(from: &str, to: &str, overwrite: bool) -> io::Result<()> {
    let from = resolve(from);
    let to = resolve(to);
    if !overwrite && fs::symlink_metadata(&to).is_ok() {
        return Err(io::Error::new(
            io::ErrorKind::AlreadyExists,
            format!("The file '{}' already exists.", to.display()),
        ));
    }
    fs::copy(from, to).map(|_| ())
}

pub(crate) fn entries(directory: &str) -> io::Result<Vec<(String, bool)>> {
    let mut entries: Vec<(String, bool)> = fs::read_dir(resolve(directory))?
        .flatten()
        .map(|entry| {
            (
                entry.file_name().to_string_lossy().into_owned(),
                is_directory(&entry),
            )
        })
        .collect();
    if CASE_SENSITIVE {
        entries.sort_by(|left, right| compare_ignore_case(&left.0, &right.0));
    }
    Ok(entries)
}
