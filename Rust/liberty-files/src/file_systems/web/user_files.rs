use std::cell::{Cell, RefCell};

use indexmap::IndexSet;
use liberty_platform::{IgnoreCase, Log, starts_with_ignore_case};
use wasm_bindgen::prelude::*;
use web_sys::FileSystemDirectoryHandle;

use super::USER_FOLDER;
use super::memory_store::{self, State};
use super::opfs::{self, Handle};

const OPFS_FOLDER: &str = "user";

thread_local! {
    static PENDING: RefCell<IndexSet<IgnoreCase>> = RefCell::new(IndexSet::new());
    static WRITING: Cell<bool> = const { Cell::new(false) };
}

fn is_user_path(path: &str) -> bool {
    path.len() > USER_FOLDER.len()
        && path.as_bytes()[USER_FOLDER.len()] == b'/'
        && starts_with_ignore_case(path, USER_FOLDER)
}

pub(crate) fn persist(path: &str) {
    if !is_user_path(path) {
        return;
    }
    PENDING.with(|pending| pending.borrow_mut().insert(IgnoreCase::new(path)));
    if !WRITING.replace(true) {
        wasm_bindgen_futures::spawn_local(write_pending());
    }
}

pub(crate) fn pending_writes() -> usize {
    PENDING.with(|pending| pending.borrow().len()) + WRITING.get() as usize
}

async fn write_pending() {
    while let Some(path) = PENDING.with(|pending| pending.borrow_mut().shift_remove_index(0)) {
        if let Err(error) = write_back(&path.0).await {
            Log::error(&format!(
                "could not save {} to browser storage: {error:?}",
                path.0
            ));
        }
    }
    WRITING.set(false);
}

async fn write_back(path: &str) -> Result<(), JsValue> {
    let state = memory_store::state(path);
    let (stored, create) = match &state {
        State::File(stored, _) | State::Directory(stored) => (stored.clone(), true),
        State::Missing => (path.to_string(), false),
    };
    let parts: Vec<&str> = stored[USER_FOLDER.len() + 1..]
        .split('/')
        .filter(|part| !part.is_empty())
        .collect();
    let Some((name, folders)) = parts.split_last() else {
        return Ok(());
    };
    let mut folder = opfs::directory(&opfs::storage_folder().await?, OPFS_FOLDER, true).await?;
    for part in folders {
        folder = match opfs::directory(&folder, part, create).await {
            Ok(next) => next,
            Err(_) if !create => return Ok(()),
            Err(error) => return Err(error),
        };
    }
    match state {
        State::File(_, bytes) => {
            let handle = match opfs::file(&folder, name, true).await {
                Ok(handle) => handle,
                Err(_) => {
                    let _ = opfs::remove(&folder, name).await;
                    opfs::file(&folder, name, true).await?
                }
            };
            opfs::write_file(&handle, &bytes).await
        }
        State::Directory(_) => opfs::directory(&folder, name, true).await.map(|_| ()),
        State::Missing => {
            let _ = opfs::remove(&folder, name).await;
            Ok(())
        }
    }
}

pub(crate) async fn load(storage: &FileSystemDirectoryHandle) -> Result<usize, JsValue> {
    let folder = opfs::directory(storage, OPFS_FOLDER, true).await?;
    memory_store::load_directory(USER_FOLDER);
    let mut pending = vec![(folder, USER_FOLDER.to_string())];
    let mut count = 0;
    while let Some((folder, path)) = pending.pop() {
        for (name, handle) in opfs::entries(&folder).await? {
            let child = format!("{path}/{name}");
            match handle {
                Handle::Directory(directory) => {
                    memory_store::load_directory(&child);
                    pending.push((directory, child));
                }
                Handle::File(file) => {
                    memory_store::load_file(&child, opfs::read_file(&file).await?);
                    count += 1;
                }
            }
        }
    }
    Ok(count)
}
