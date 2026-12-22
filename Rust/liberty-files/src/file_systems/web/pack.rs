use std::cell::RefCell;
use std::collections::HashMap;
use std::io;

use indexmap::IndexMap;
use liberty_platform::{IgnoreCase, compare_ignore_case};
use web_sys::{FileSystemReadWriteOptions, FileSystemSyncAccessHandle};

use super::super::DataFile;
use super::super::data_file::Source;
use super::not_found;

const INDEX_HEADER: &str = "LibertyPack\t1";

#[derive(Clone)]
pub(crate) struct PackEntry {
    pub(crate) path: String,
    pub(crate) offset: u64,
    pub(crate) length: u64,
}

struct Pack {
    handle: FileSystemSyncAccessHandle,
    files: HashMap<IgnoreCase, (u64, u64)>,
    directories: HashMap<IgnoreCase, IndexMap<IgnoreCase, bool>>,
}

thread_local! {
    static PACK: RefCell<Option<Pack>> = const { RefCell::new(None) };
}

pub(crate) fn install(handle: FileSystemSyncAccessHandle, entries: &[PackEntry]) {
    let mut files = HashMap::new();
    let mut directories: HashMap<IgnoreCase, IndexMap<IgnoreCase, bool>> = HashMap::new();
    directories.insert(IgnoreCase::new(""), IndexMap::new());
    for entry in entries {
        files.insert(IgnoreCase::new(&entry.path), (entry.offset, entry.length));
        let parts: Vec<&str> = entry.path.split('/').collect();
        let mut folder = String::new();
        for (index, part) in parts.iter().enumerate() {
            let is_directory = index + 1 < parts.len();
            directories
                .entry(IgnoreCase::new(&folder))
                .or_default()
                .entry(IgnoreCase::new(part))
                .or_insert(is_directory);
            if is_directory {
                if !folder.is_empty() {
                    folder.push('/');
                }
                folder.push_str(part);
                directories.entry(IgnoreCase::new(&folder)).or_default();
            }
        }
    }
    close();
    PACK.with(|pack| {
        *pack.borrow_mut() = Some(Pack {
            handle,
            files,
            directories,
        })
    });
}

pub(crate) fn close() {
    if let Some(pack) = PACK.with(|pack| pack.borrow_mut().take()) {
        pack.handle.close();
    }
}

pub(crate) fn is_installed() -> bool {
    PACK.with(|pack| pack.borrow().is_some())
}

pub(crate) fn file(relative: &str) -> Option<(u64, u64)> {
    PACK.with(|pack| {
        pack.borrow()
            .as_ref()?
            .files
            .get(&IgnoreCase::new(relative))
            .copied()
    })
}

pub(crate) fn is_directory(relative: &str) -> bool {
    PACK.with(|pack| {
        pack.borrow()
            .as_ref()
            .is_some_and(|pack| pack.directories.contains_key(&IgnoreCase::new(relative)))
    })
}

pub(crate) fn open(relative: &str, path: &str) -> io::Result<DataFile> {
    match file(relative) {
        Some((offset, length)) => Ok(DataFile::new(Source::Pack(offset), length)),
        None if is_directory(relative) => Err(io::Error::new(
            io::ErrorKind::PermissionDenied,
            format!("Access to the path '{path}' is denied."),
        )),
        None => Err(io::Error::new(
            io::ErrorKind::NotFound,
            format!("Could not find file '{path}'."),
        )),
    }
}

pub(crate) fn entries(relative: &str) -> Option<Vec<(String, bool)>> {
    PACK.with(|pack| {
        let pack = pack.borrow();
        let children = pack.as_ref()?.directories.get(&IgnoreCase::new(relative))?;
        let mut entries: Vec<(String, bool)> = children
            .iter()
            .map(|(name, &is_directory)| (name.0.clone(), is_directory))
            .collect();
        entries.sort_by(|left, right| compare_ignore_case(&left.0, &right.0));
        Some(entries)
    })
}

pub(crate) fn read(offset: u64, buffer: &mut [u8]) -> io::Result<usize> {
    PACK.with(|pack| {
        let pack = pack.borrow();
        let Some(pack) = pack.as_ref() else {
            return Err(not_found("/data"));
        };
        let options = FileSystemReadWriteOptions::new();
        options.set_at(offset as f64);
        pack.handle
            .read_with_u8_array_and_options(buffer, &options)
            .map(|read| read as usize)
            .map_err(|error| io::Error::other(format!("{error:?}")))
    })
}

pub(crate) fn index_text(entries: &[PackEntry], total: u64) -> String {
    let mut text = format!("{INDEX_HEADER}\t{}\t{total}\n", entries.len());
    for entry in entries {
        text.push_str(&format!(
            "{}\t{}\t{}\n",
            entry.offset, entry.length, entry.path
        ));
    }
    text
}

pub(crate) fn parse_index(text: &str) -> Option<(Vec<PackEntry>, u64)> {
    let mut lines = text.lines();
    let header = lines.next()?;
    let rest = header.strip_prefix(INDEX_HEADER)?.strip_prefix('\t')?;
    let (count, total) = rest.split_once('\t')?;
    let count: usize = count.parse().ok()?;
    let total: u64 = total.parse().ok()?;
    let mut entries = Vec::with_capacity(count);
    for line in lines {
        let mut fields = line.splitn(3, '\t');
        let offset = fields.next()?.parse().ok()?;
        let length = fields.next()?.parse().ok()?;
        let path = fields.next()?.to_string();
        entries.push(PackEntry {
            path,
            offset,
            length,
        });
    }
    if entries.len() != count {
        return None;
    }
    Some((entries, total))
}
