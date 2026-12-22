use wasm_bindgen::prelude::*;
use web_sys::{FileSystemDirectoryHandle, FileSystemSyncAccessHandle};

use super::opfs;
use super::pack::{self, PackEntry};
use super::user_files;

const PACK_FILE: &str = "data.pack";
const INDEX_FILE: &str = "data.index";
const VERSION_FILE: &str = "data.version";
pub(super) const STARTED_FILE: &str = "data.started";

#[derive(Clone, Debug, Default)]
pub struct Progress {
    pub done_bytes: u64,
    pub total_bytes: u64,
    pub done_files: u32,
    pub total_files: u32,
    pub path: String,
}

pub fn data_ready() -> bool {
    pack::is_installed()
}

pub fn pending_writes() -> usize {
    user_files::pending_writes()
}

pub async fn open_storage() -> Result<bool, JsValue> {
    let storage = opfs::storage_folder().await?;
    user_files::load(&storage).await?;
    open_pack(&storage).await
}

async fn open_pack(storage: &FileSystemDirectoryHandle) -> Result<bool, JsValue> {
    let Ok(index_file) = opfs::file(storage, INDEX_FILE, false).await else {
        return Ok(false);
    };
    let text = String::from_utf8_lossy(&opfs::read_file(&index_file).await?).into_owned();
    let Some((entries, total)) = pack::parse_index(&text) else {
        return Ok(false);
    };
    let Ok(pack_file) = opfs::file(storage, PACK_FILE, false).await else {
        return Ok(false);
    };
    let handle = opfs::sync_handle(&pack_file).await?;
    if handle.get_size()? != total as f64 {
        handle.close();
        return Ok(false);
    }
    pack::install(handle, &entries);
    Ok(true)
}

pub(super) async fn begin(
    storage: &FileSystemDirectoryHandle,
) -> Result<FileSystemSyncAccessHandle, JsValue> {
    pack::close();
    let _ = opfs::remove(storage, INDEX_FILE).await;
    let _ = opfs::remove(storage, VERSION_FILE).await;
    opfs::sync_handle(&opfs::file(storage, PACK_FILE, true).await?).await
}

pub(super) async fn complete(
    storage: &FileSystemDirectoryHandle,
    handle: FileSystemSyncAccessHandle,
    written: &[PackEntry],
    version: Option<&str>,
) -> Result<(), JsValue> {
    let total = written.iter().map(|entry| entry.length).sum();
    let result: Result<(), JsValue> = async {
        handle.flush()?;
        opfs::write_file(
            &opfs::file(storage, INDEX_FILE, true).await?,
            pack::index_text(written, total).as_bytes(),
        )
        .await?;
        if let Some(version) = version {
            opfs::write_file(
                &opfs::file(storage, VERSION_FILE, true).await?,
                version.as_bytes(),
            )
            .await?;
        }
        let _ = opfs::remove(storage, STARTED_FILE).await;
        Ok(())
    }
    .await;
    match result {
        Ok(()) => {
            pack::install(handle, written);
            Ok(())
        }
        Err(error) => {
            handle.close();
            Err(error)
        }
    }
}

pub(super) async fn installed_version(storage: &FileSystemDirectoryHandle) -> Option<String> {
    let file = opfs::file(storage, VERSION_FILE, false).await.ok()?;
    String::from_utf8(opfs::read_file(&file).await.ok()?).ok()
}
