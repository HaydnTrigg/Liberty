use std::cell::RefCell;

use js_sys::Uint8Array;
use liberty_files::file_systems::FileSystem;
use liberty_files::file_systems::web::{self as files, Archive, Progress};
use liberty_platform::web::{post_to_page, provide_settings, set_font_source};
use liberty_platform::{Host, HostKind, HostOptions, Settings};
use wasm_bindgen::JsCast;
use wasm_bindgen::prelude::*;
use wasm_bindgen_futures::JsFuture;
use web_sys::{Response, WorkerGlobalScope};

use crate::page;

const EXE_FILES: [&str; 3] = [Settings::FILE_NAME, "dacom.ini", "newplayer.fl"];

const FONTS: &str = "/data/FONTS";

thread_local! {
    static DATA_ADDRESS: RefCell<String> = const { RefCell::new(String::new()) };
    static HOSTED: RefCell<Option<Archive>> = const { RefCell::new(None) };
}

pub async fn prepare(message: JsValue) {
    DATA_ADDRESS.set(page::text(&message, "data").unwrap_or_default());
    if let Err(error) = read_exe_files(&page::text(&message, "exe").unwrap_or_default()).await {
        return page::show_error(&page::describe(&error));
    }
    let liberty_ini = FileSystem::read_all_bytes(Settings::FILE_NAME).unwrap_or_default();
    provide_settings(
        page::text(&message, "settings").as_deref(),
        Some(&String::from_utf8_lossy(&liberty_ini)),
    );
    let stored = match files::open_storage().await {
        Ok(stored) => stored,
        Err(error) => return page::show_error(&storage_error(&error)),
    };
    Host::start(HostOptions::new("Lancer", HostKind::Client));
    set_font_source(
        Box::new(|| {
            FileSystem::enumerate_file_system_entries(FONTS, "*")
                .unwrap_or_default()
                .iter()
                .map(|path| path.rsplit(['/', '\\']).next().unwrap_or(path).to_string())
                .collect()
        }),
        Box::new(|name| FileSystem::read_all_bytes(&FileSystem::join(FONTS, name)).ok()),
    );
    if stored {
        ready();
        offer_update().await;
    } else {
        offer().await;
    }
}

async fn find_archive() -> Option<Archive> {
    files::find_archive(&DATA_ADDRESS.with_borrow(Clone::clone))
        .await
        .unwrap_or(None)
}

async fn offer_update() {
    let Some(installed) = files::installed_version().await else {
        return;
    };
    let Some(archive) = find_archive()
        .await
        .filter(|archive| archive.version() != installed)
    else {
        return;
    };
    let bytes = archive.download_bytes();
    HOSTED.set(Some(archive));
    post_to_page("dataUpdate", &[("downloadBytes", (bytes as f64).into())]);
}

pub async fn offer() {
    let archive = find_archive().await;
    let download = archive.as_ref().map_or(0, Archive::download_bytes);
    HOSTED.set(archive);
    post_to_page("needData", &[("downloadBytes", (download as f64).into())]);
}

pub async fn download() {
    let Some(archive) = HOSTED.take() else {
        return offer().await;
    };
    finish(files::provision_archive(&archive, &|progress| show_progress(progress)).await).await;
}

async fn finish(result: Result<(), JsValue>) {
    match result {
        Ok(()) => ready(),
        Err(error) => {
            offer().await;
            post_to_page("dataFailed", &[("text", storage_error(&error).into())]);
        }
    }
}

async fn read_exe_files(address: &str) -> Result<(), JsValue> {
    let scope: WorkerGlobalScope = js_sys::global().unchecked_into();
    for name in EXE_FILES {
        let response: Response = JsFuture::from(scope.fetch_with_str(&format!("{address}{name}")))
            .await?
            .unchecked_into();
        if !response.ok() {
            return Err(format!("{}: HTTP {}", response.url(), response.status()).into());
        }
        let bytes = Uint8Array::new(&JsFuture::from(response.array_buffer()?).await?).to_vec();
        FileSystem::write_all_bytes(name, &bytes).map_err(|error| error.to_string())?;
    }
    Ok(())
}

fn ready() {
    post_to_page("dataReady", &[]);
}

fn storage_error(error: &JsValue) -> String {
    match page::text(error, "name").as_deref() {
        Some("NoModificationAllowedError") => "Liberty is already open in another tab of this browser. Close that tab and reload this page.".to_string(),
        Some("QuotaExceededError") => "The browser has no room left for the game data. Free some disk space or allow this site more storage.".to_string(),
        _ => page::describe(error),
    }
}

fn show_progress(progress: &Progress) {
    post_to_page(
        "dataProgress",
        &[
            ("doneBytes", (progress.done_bytes as f64).into()),
            ("totalBytes", (progress.total_bytes as f64).into()),
            ("doneFiles", progress.done_files.into()),
            ("totalFiles", progress.total_files.into()),
        ],
    );
}
