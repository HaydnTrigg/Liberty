use std::hash::{Hash, Hasher};
use std::sync::Arc;

use bytemuck::Pod;

use super::UtfArchive;
use super::utf_archive::{self, ArchiveData};
use crate::text::AsciiCase;

pub(crate) const RECORD_SIZE: usize = 44;

pub(crate) const NAME_OFFSET_FIELD: usize = 4;

const NEXT_OFFSET_FIELD: usize = 0;
const ATTRIBUTES_FIELD: usize = 8;
const DATA_OFFSET_FIELD: usize = 16;
const SIZE_FIELD: usize = 28;
const DIRECTORY_ATTRIBUTE: u32 = 0x10;

#[derive(Clone, Debug)]
pub struct UtfEntry {
    archive: Arc<ArchiveData>,
    offset: i32,
}

impl UtfEntry {
    pub(crate) fn new(archive: Arc<ArchiveData>, offset: i32) -> Self {
        UtfEntry { archive, offset }
    }

    pub fn offset(&self) -> i32 {
        self.offset
    }

    pub fn name(&self) -> String {
        self.archive
            .name(self.name_offset())
            .iter()
            .map(|&byte| byte as char)
            .collect()
    }

    pub fn attributes(&self) -> u32 {
        self.archive.read_u32(self.offset, ATTRIBUTES_FIELD)
    }

    pub fn is_directory(&self) -> bool {
        self.attributes() & DIRECTORY_ATTRIBUTE != 0
    }

    pub fn size(&self) -> u32 {
        self.archive.read_u32(self.offset, SIZE_FIELD)
    }

    pub fn children(&self) -> UtfChildren {
        UtfChildren {
            archive: self.archive.clone(),
            next: if self.is_directory() {
                self.first_child_offset()
            } else {
                0
            },
        }
    }

    pub fn child(&self, path: &str) -> Option<UtfEntry> {
        utf_archive::find(&self.archive, path, self)
    }

    pub fn directory(&self, name: &str) -> Option<UtfEntry> {
        self.child(name).filter(UtfEntry::is_directory)
    }

    pub fn file(&self, name: &str) -> Option<UtfEntry> {
        self.child(name).filter(|entry| !entry.is_directory())
    }

    pub fn read(&self, buffer: &mut [u8], offset: i64) -> i32 {
        self.archive.read(self, buffer, offset)
    }

    pub fn read_all(&self, name: &str) -> Option<Vec<u8>> {
        let file = self.file(name)?;
        let mut data = vec![0u8; file.size() as usize];
        if file.read(&mut data, 0) == data.len() as i32 {
            Some(data)
        } else {
            None
        }
    }

    pub fn read_value<T: Pod>(&self, name: &str, value: &mut T) -> bool {
        let mut read = T::zeroed();
        let Some(file) = self.file(name) else {
            return false;
        };
        if file.read(bytemuck::bytes_of_mut(&mut read), 0) != size_of::<T>() as i32 {
            return false;
        }
        *value = read;
        true
    }

    pub fn read_array<T: Pod>(&self, name: &str, values: &mut Vec<T>) -> bool {
        values.clear();
        let Some(file) = self.file(name) else {
            return false;
        };
        let count = file.size() / size_of::<T>() as u32;
        if count != 0 {
            *values = vec![T::zeroed(); count as usize];
            let bytes: &mut [u8] = bytemuck::cast_slice_mut(values.as_mut_slice());
            let length = bytes.len() as i32;
            if file.read(bytes, 0) != length {
                values.clear();
                return false;
            }
        }
        true
    }

    pub fn read_string(&self, name: &str, maximum: i32) -> Option<String> {
        let file = self.file(name)?;
        let mut bytes = vec![0u8; file.size().min((maximum as u32).wrapping_sub(1)) as usize];
        if file.read(&mut bytes, 0) == bytes.len() as i32 {
            Some(Self::c_string(&bytes))
        } else {
            None
        }
    }

    pub fn open_directory(&self) -> Option<UtfEntry> {
        if self.is_directory() {
            Some(self.clone())
        } else {
            utf_archive::read_nested(&self.archive, self).map(|archive: UtfArchive| archive.root())
        }
    }

    pub fn c_string(bytes: &[u8]) -> String {
        let end = bytes
            .iter()
            .position(|&byte| byte == 0)
            .unwrap_or(bytes.len());
        bytes[..end].iter().map(|&byte| byte as char).collect()
    }

    pub(crate) fn name_offset(&self) -> i32 {
        self.archive.read_u32(self.offset, NAME_OFFSET_FIELD) as i32
    }

    pub(crate) fn next_offset(&self) -> i32 {
        self.archive.read_u32(self.offset, NEXT_OFFSET_FIELD) as i32
    }

    pub(crate) fn data_offset(&self) -> u32 {
        self.archive.read_u32(self.offset, DATA_OFFSET_FIELD)
    }

    pub(crate) fn first_child_offset(&self) -> i32 {
        self.data_offset() as i32
    }

    pub(crate) fn name_equals(&self, text: &str) -> bool {
        let name = self.archive.name(self.name_offset());
        let mut characters = text.encode_utf16();
        for &byte in name {
            match characters.next() {
                Some(unit) if AsciiCase::to_lower(byte as u16) == AsciiCase::to_lower(unit) => {}
                _ => return false,
            }
        }
        characters.next().is_none()
    }
}

impl PartialEq for UtfEntry {
    fn eq(&self, other: &Self) -> bool {
        Arc::ptr_eq(&self.archive, &other.archive) && self.offset == other.offset
    }
}

impl Eq for UtfEntry {}

impl Hash for UtfEntry {
    fn hash<H: Hasher>(&self, state: &mut H) {
        self.offset.hash(state);
    }
}

pub struct UtfChildren {
    archive: Arc<ArchiveData>,
    next: i32,
}

impl Iterator for UtfChildren {
    type Item = UtfEntry;

    fn next(&mut self) -> Option<UtfEntry> {
        if self.next == 0 {
            return None;
        }
        let entry = UtfEntry::new(self.archive.clone(), self.next);
        self.next = entry.next_offset();
        Some(entry)
    }
}
