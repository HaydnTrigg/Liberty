use std::sync::Arc;

use super::UtfEntry;
use super::utf_entry::{NAME_OFFSET_FIELD, RECORD_SIZE};
use crate::file_systems::{DataFile, FileSystem};

const SIGNATURE: u32 = b'U' as u32 | (b'T' as u32) << 8 | (b'F' as u32) << 16 | (b' ' as u32) << 24;
const VERSION: u32 = 0x101;
const HEADER_SIZE: usize = 56;
const VERSION_FIELD: usize = 4;
const DIRECTORY_OFFSET_FIELD: usize = 8;
const DIRECTORY_SIZE_FIELD: usize = 12;
const NAMES_OFFSET_FIELD: usize = 24;
const NAMES_SIZE_FIELD: usize = 28;
const DATA_START_FIELD: usize = 36;
const ROOT_NAME_OFFSET: u32 = 1;

#[derive(Debug)]
pub(crate) struct ArchiveData {
    handle: Arc<DataFile>,
    start: i64,
    length: i64,
    directory: Vec<u8>,
    names: Vec<u8>,
    data_start: u32,
}

#[derive(Debug)]
pub struct UtfArchive {
    data: Arc<ArchiveData>,
}

impl UtfArchive {
    pub fn root(&self) -> UtfEntry {
        UtfEntry::new(self.data.clone(), 0)
    }

    pub fn open(path: &str) -> Option<UtfArchive> {
        let handle = FileSystem::open(path).ok()?;
        let length = handle.length() as i64;
        read_directory(Arc::new(handle), 0, length)
    }
}

pub(crate) fn read_nested(archive: &Arc<ArchiveData>, entry: &UtfEntry) -> Option<UtfArchive> {
    read_directory(
        archive.handle.clone(),
        archive.start + archive.data_offset(entry),
        entry.size() as i64,
    )
}

fn read_directory(handle: Arc<DataFile>, start: i64, length: i64) -> Option<UtfArchive> {
    let mut archive = ArchiveData {
        handle,
        start,
        length,
        directory: Vec::new(),
        names: Vec::new(),
        data_start: 0,
    };
    let mut header = [0u8; HEADER_SIZE];
    if archive.read_at(0, &mut header) != HEADER_SIZE as i32
        || u32_at(&header, 0) != SIGNATURE
        || u32_at(&header, VERSION_FIELD) != VERSION
    {
        return None;
    }
    let directory_offset = u32_at(&header, DIRECTORY_OFFSET_FIELD);
    let directory_size = u32_at(&header, DIRECTORY_SIZE_FIELD);
    let names_offset = u32_at(&header, NAMES_OFFSET_FIELD);
    let names_size = u32_at(&header, NAMES_SIZE_FIELD);
    let data_start = u32_at(&header, DATA_START_FIELD);

    if directory_size as i64 > length {
        return None;
    }
    let mut directory = vec![0u8; directory_size as usize];
    if archive.read_at(directory_offset as i64, &mut directory) != directory.len() as i32
        || directory.len() < RECORD_SIZE
        || u32_at(&directory, NAME_OFFSET_FIELD) != ROOT_NAME_OFFSET
    {
        return None;
    }
    archive.directory = directory;
    if names_size as i64 > length {
        return None;
    }
    let mut names = vec![0u8; names_size as usize];
    archive.data_start = data_start;
    if archive.read_at(names_offset as i64, &mut names) != names.len() as i32 {
        return None;
    }
    archive.names = names;
    Some(UtfArchive {
        data: Arc::new(archive),
    })
}

impl ArchiveData {
    pub(crate) fn read(&self, entry: &UtfEntry, buffer: &mut [u8], offset: i64) -> i32 {
        let count = (entry.size() as i64 - offset).clamp(0, buffer.len() as i64);
        if count == 0 {
            0
        } else {
            self.read_at(
                self.data_offset(entry) + offset,
                &mut buffer[..count as usize],
            )
        }
    }

    pub(crate) fn read_at(&self, offset: i64, buffer: &mut [u8]) -> i32 {
        let count = (self.length - offset).clamp(0, buffer.len() as i64) as usize;
        match self
            .handle
            .read_at((self.start + offset) as u64, &mut buffer[..count])
        {
            Ok(read) => read as i32,
            Err(_) => -1,
        }
    }

    pub(crate) fn data_offset(&self, entry: &UtfEntry) -> i64 {
        entry.data_offset() as i64 + self.data_start as i64
    }

    pub(crate) fn read_u32(&self, entry: i32, field_offset: usize) -> u32 {
        u32_at(&self.directory, entry as usize + field_offset)
    }

    pub(crate) fn name(&self, name_offset: i32) -> &[u8] {
        let name = &self.names[name_offset.min(self.names.len() as i32) as usize..];
        match name.iter().position(|&byte| byte == 0) {
            Some(end) => &name[..end],
            None => name,
        }
    }
}

pub(crate) fn find(archive: &Arc<ArchiveData>, path: &str, from: &UtfEntry) -> Option<UtfEntry> {
    let mut rest = path;
    if let Some(stripped) = rest.strip_prefix('\\') {
        rest = stripped;
        if rest.is_empty() {
            return Some(from.clone());
        }
    }
    if !from.is_directory() {
        return None;
    }
    let mut entry = from.first_child_offset();
    let mut separator = rest.find('\\');
    let mut name = &rest[..separator.unwrap_or(rest.len())];
    while entry != 0 {
        let candidate = UtfEntry::new(archive.clone(), entry);
        if !candidate.name_equals(name) {
            entry = candidate.next_offset();
            continue;
        }
        let Some(found) = separator.filter(|&found| found != rest.len() - 1) else {
            return Some(candidate);
        };
        rest = &rest[found + 1..];
        if !candidate.is_directory() {
            return None;
        }
        entry = candidate.first_child_offset();
        separator = rest.find('\\');
        name = &rest[..separator.unwrap_or(rest.len())];
    }
    None
}

fn u32_at(bytes: &[u8], offset: usize) -> u32 {
    u32::from_le_bytes([
        bytes[offset],
        bytes[offset + 1],
        bytes[offset + 2],
        bytes[offset + 3],
    ])
}
