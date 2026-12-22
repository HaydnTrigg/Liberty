use js_sys::{Array, Reflect, Uint8Array};
use wasm_bindgen::JsCast;
use wasm_bindgen::prelude::*;
use wasm_bindgen_futures::JsFuture;
use web_sys::{
    Blob, FileSystemDirectoryHandle, FileSystemFileHandle, FileSystemGetDirectoryOptions,
    FileSystemGetFileOptions, FileSystemHandle, FileSystemHandleKind, FileSystemReadWriteOptions,
    FileSystemRemoveOptions, FileSystemSyncAccessHandle, WorkerGlobalScope,
};

pub(crate) const FOLDER: &str = "liberty";

pub(crate) enum Handle {
    File(FileSystemFileHandle),
    Directory(FileSystemDirectoryHandle),
}

pub(crate) async fn storage_folder() -> Result<FileSystemDirectoryHandle, JsValue> {
    let scope: WorkerGlobalScope = js_sys::global().unchecked_into();
    let root: FileSystemDirectoryHandle =
        JsFuture::from(scope.navigator().storage().get_directory())
            .await?
            .unchecked_into();
    directory(&root, FOLDER, true).await
}

pub(crate) async fn directory(
    parent: &FileSystemDirectoryHandle,
    name: &str,
    create: bool,
) -> Result<FileSystemDirectoryHandle, JsValue> {
    let options = FileSystemGetDirectoryOptions::new();
    options.set_create(create);
    Ok(
        JsFuture::from(parent.get_directory_handle_with_options(name, &options))
            .await?
            .unchecked_into(),
    )
}

pub(crate) async fn file(
    parent: &FileSystemDirectoryHandle,
    name: &str,
    create: bool,
) -> Result<FileSystemFileHandle, JsValue> {
    let options = FileSystemGetFileOptions::new();
    options.set_create(create);
    Ok(
        JsFuture::from(parent.get_file_handle_with_options(name, &options))
            .await?
            .unchecked_into(),
    )
}

pub(crate) async fn read_file(handle: &FileSystemFileHandle) -> Result<Vec<u8>, JsValue> {
    let blob: Blob = JsFuture::from(handle.get_file()).await?.unchecked_into();
    Ok(Uint8Array::new(&JsFuture::from(blob.array_buffer()).await?).to_vec())
}

pub(crate) async fn sync_handle(
    handle: &FileSystemFileHandle,
) -> Result<FileSystemSyncAccessHandle, JsValue> {
    Ok(JsFuture::from(handle.create_sync_access_handle())
        .await?
        .unchecked_into())
}

pub(crate) fn at(offset: u64) -> FileSystemReadWriteOptions {
    let options = FileSystemReadWriteOptions::new();
    options.set_at(offset as f64);
    options
}

pub(crate) async fn write_file(handle: &FileSystemFileHandle, bytes: &[u8]) -> Result<(), JsValue> {
    let access = sync_handle(handle).await?;
    let result = access
        .truncate_with_f64(0.0)
        .and_then(|()| access.write_with_u8_array_and_options(bytes, &at(0)))
        .and_then(|_| access.flush());
    access.close();
    result
}

pub(crate) async fn remove(parent: &FileSystemDirectoryHandle, name: &str) -> Result<(), JsValue> {
    let options = FileSystemRemoveOptions::new();
    options.set_recursive(true);
    JsFuture::from(parent.remove_entry_with_options(name, &options)).await?;
    Ok(())
}

pub(crate) async fn entries(
    folder: &FileSystemDirectoryHandle,
) -> Result<Vec<(String, Handle)>, JsValue> {
    let iterator = folder.entries();
    let mut entries = Vec::new();
    loop {
        let next = JsFuture::from(iterator.next()?).await?;
        if Reflect::get(&next, &"done".into())?
            .as_bool()
            .unwrap_or(true)
        {
            break;
        }
        let pair: Array = Reflect::get(&next, &"value".into())?.unchecked_into();
        let name = pair.get(0).as_string().unwrap_or_default();
        let handle: FileSystemHandle = pair.get(1).unchecked_into();
        let handle = if handle.kind() == FileSystemHandleKind::Directory {
            Handle::Directory(handle.unchecked_into())
        } else {
            Handle::File(handle.unchecked_into())
        };
        entries.push((name, handle));
    }
    Ok(entries)
}
