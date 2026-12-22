use std::sync::RwLock;

use liberty_platform::Host;

use crate::file_systems::FileSystem;
use crate::utf::UtfArchive;

static ROOT: RwLock<String> = RwLock::new(String::new());

const VARIABLE: &str = "LIBERTY_DATA";

const FOLDER_NAME: &str = "DATA";

pub struct DataFolder;

impl DataFolder {
    pub fn root() -> String {
        ROOT.read()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clone()
    }

    pub fn find(configured: &str) -> String {
        if let Some(path) = std::env::var(VARIABLE).ok().filter(|path| !path.is_empty()) {
            return path;
        }
        if !configured.is_empty() {
            return configured.to_string();
        }
        Host::base_directory()
            .ancestors()
            .map(|folder| folder.join(FOLDER_NAME).to_string_lossy().into_owned())
            .find(|path| FileSystem::directory_exists(path))
            .unwrap_or_default()
    }

    pub fn open(path: &str) {
        let root = if FileSystem::directory_exists(path) {
            path.strip_suffix('\\').unwrap_or(path).to_string()
        } else {
            String::new()
        };
        if root.is_empty() {
            FileSystem::unmount_data();
        } else {
            FileSystem::mount_data(&root);
        }
        *ROOT
            .write()
            .unwrap_or_else(|poisoned| poisoned.into_inner()) = root;
    }

    pub fn close() {
        FileSystem::unmount_data();
        ROOT.write()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clear();
    }

    pub fn path(name: &str) -> String {
        if name.starts_with('\\')
            || name.chars().nth(1) == Some(':')
            || cfg!(not(windows)) && name.starts_with('/')
        {
            return name.to_string();
        }
        let root = Self::root();
        if root.is_empty() {
            String::new()
        } else {
            FileSystem::join(&root, name)
        }
    }

    pub fn full_path(name: &str) -> String {
        FileSystem::full_path(&FileSystem::join(&Self::root(), name))
    }

    pub fn exists(name: &str) -> bool {
        FileSystem::exists(&Self::path(name))
    }

    pub fn read_all_bytes(name: &str) -> Option<Vec<u8>> {
        FileSystem::read_all_bytes(&Self::path(name)).ok()
    }

    pub fn open_archive(name: &str) -> Option<UtfArchive> {
        UtfArchive::open(&Self::path(name))
    }
}
