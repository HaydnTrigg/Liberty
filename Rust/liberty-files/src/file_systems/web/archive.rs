use std::io::{self, BufWriter, Read, Write};

use js_sys::{Array, Promise, Reflect, Uint8Array};
use ruzstd::decoding::StreamingDecoder;
use wasm_bindgen::JsCast;
use wasm_bindgen::prelude::*;
use wasm_bindgen_futures::JsFuture;
use web_sys::{
    FileSystemDirectoryHandle, FileSystemSyncAccessHandle, ReadableStreamDefaultReader,
    RequestCache, RequestInit, Response, Url, WorkerGlobalScope,
};

use super::opfs;
use super::pack::{self, PackEntry};
use super::provisioning::{self, Progress, STARTED_FILE};

const MANIFEST_FILE: &str = "manifest.json";
const CODEC: &str = "zstd";
const CHECKPOINT_HEADER: &str = "LibertyArchive\t1";
const WRITE_BYTES: usize = 1 << 20;
const ATTEMPTS: u32 = 3;
const SHOWN_BYTES: u64 = 1_000_000;

struct Part {
    url: String,
    bytes: u64,
    sha256: String,
}

pub struct Archive {
    version: String,
    files: u32,
    bytes: u64,
    frames: Vec<u64>,
    parts: Vec<Part>,
}

impl Archive {
    pub fn version(&self) -> &str {
        &self.version
    }

    pub fn download_bytes(&self) -> u64 {
        self.parts.iter().map(|part| part.bytes).sum()
    }
}

struct Downloaded {
    bytes: Uint8Array,
    read: u32,
}

impl Read for Downloaded {
    fn read(&mut self, buffer: &mut [u8]) -> io::Result<usize> {
        let end = self
            .bytes
            .length()
            .min(self.read.saturating_add(buffer.len() as u32));
        let count = (end - self.read) as usize;
        self.bytes
            .subarray(self.read, end)
            .copy_to(&mut buffer[..count]);
        self.read = end;
        Ok(count)
    }
}

struct PackWriter<'a> {
    handle: &'a FileSystemSyncAccessHandle,
    offset: u64,
    failure: Option<JsValue>,
}

impl Write for PackWriter<'_> {
    fn write(&mut self, bytes: &[u8]) -> io::Result<usize> {
        match self
            .handle
            .write_with_u8_array_and_options(bytes, &opfs::at(self.offset))
        {
            Ok(wrote) => {
                self.offset += wrote as u64;
                Ok(wrote as usize)
            }
            Err(error) => {
                self.failure = Some(error);
                Err(io::Error::other(
                    "the browser could not store the game data",
                ))
            }
        }
    }

    fn flush(&mut self) -> io::Result<()> {
        Ok(())
    }
}

pub async fn find_archive(base: &str) -> Result<Option<Archive>, JsValue> {
    if base.is_empty() {
        return Ok(None);
    }
    let address = Url::new_with_base(
        MANIFEST_FILE,
        &if base.ends_with('/') {
            base.to_string()
        } else {
            format!("{base}/")
        },
    )?
    .href();
    let Ok(response) = fetch(&address, RequestCache::NoCache).await else {
        return Ok(None);
    };
    if !response.ok() {
        return Ok(None);
    }
    let text = JsFuture::from(response.text()?)
        .await?
        .as_string()
        .unwrap_or_default();
    Ok(js_sys::JSON::parse(&text)
        .ok()
        .and_then(|manifest| parse(&address, &manifest)))
}

pub async fn installed_version() -> Option<String> {
    provisioning::installed_version(&opfs::storage_folder().await.ok()?).await
}

pub async fn provision_archive(
    archive: &Archive,
    progress: &dyn Fn(&Progress),
) -> Result<(), JsValue> {
    let storage = opfs::storage_folder().await?;
    let handle = provisioning::begin(&storage).await?;
    match unpack(&storage, &handle, archive, progress).await {
        Ok(written) => {
            provisioning::complete(&storage, handle, &written, Some(&archive.version)).await
        }
        Err(error) => {
            handle.close();
            Err(error)
        }
    }
}

fn parse(address: &str, manifest: &JsValue) -> Option<Archive> {
    let field = |value: &JsValue, name: &str| Reflect::get(value, &name.into()).ok();
    let number = |value: &JsValue| {
        value
            .as_f64()
            .filter(|number| number.fract() == 0.0 && *number >= 0.0)
            .map(|number| number as u64)
    };
    if field(manifest, "codec")?.as_string()? != CODEC {
        return None;
    }
    let mut parts = Vec::new();
    for part in field(manifest, "parts")?.dyn_into::<Array>().ok()?.iter() {
        parts.push(Part {
            url: Url::new_with_base(&field(&part, "name")?.as_string()?, address)
                .ok()?
                .href(),
            bytes: number(&field(&part, "bytes")?)?,
            sha256: field(&part, "sha256")?.as_string()?.to_ascii_lowercase(),
        });
    }
    let frames = field(manifest, "frames")?
        .dyn_into::<Array>()
        .ok()?
        .iter()
        .map(|frame| number(&frame))
        .collect::<Option<Vec<u64>>>()?;
    let archive = Archive {
        version: field(manifest, "version")?.as_string()?,
        files: number(&field(manifest, "files")?)? as u32,
        bytes: number(&field(manifest, "bytes")?)?,
        frames,
        parts,
    };
    (!archive.frames.is_empty() && archive.frames.iter().sum::<u64>() == archive.download_bytes())
        .then_some(archive)
}

async fn unpack(
    storage: &FileSystemDirectoryHandle,
    handle: &FileSystemSyncAccessHandle,
    archive: &Archive,
    progress: &dyn Fn(&Progress),
) -> Result<Vec<PackEntry>, JsValue> {
    let (mut frame, mut written) = resume(storage, archive).await;
    let mut offset = written.iter().map(|entry| entry.length).sum();
    if handle.get_size()? < offset as f64 {
        (frame, written, offset) = (0, Vec::new(), 0);
    }
    handle.truncate_with_f64(offset as f64)?;
    let frame_start = |frame: usize| archive.frames[..frame].iter().sum::<u64>();
    let mut part = 0;
    let mut buffer_start = 0;
    while buffer_start + archive.parts[part].bytes <= frame_start(frame) {
        buffer_start += archive.parts[part].bytes;
        part += 1;
    }
    let mut buffer = Uint8Array::new_with_length(0);
    let mut output = BufWriter::with_capacity(
        WRITE_BYTES,
        PackWriter {
            handle,
            offset,
            failure: None,
        },
    );
    let mut state = Progress {
        done_bytes: buffer_start,
        total_bytes: archive.download_bytes(),
        done_files: written.len() as u32,
        total_files: archive.files,
        path: String::new(),
    };
    progress(&state);
    while frame < archive.frames.len() {
        buffer = download(&archive.parts[part], &buffer, &mut state, progress).await?;
        part += 1;
        while frame < archive.frames.len()
            && frame_start(frame + 1) <= buffer_start + buffer.length() as u64
        {
            let bytes = buffer.subarray(
                (frame_start(frame) - buffer_start) as u32,
                (frame_start(frame + 1) - buffer_start) as u32,
            );
            let unpacked = unpack_frame(
                Downloaded { bytes, read: 0 },
                &mut output,
                &mut written,
                &mut offset,
            )
            .and_then(|()| output.flush());
            if let Err(error) = unpacked {
                return Err(output.get_mut().failure.take().unwrap_or_else(|| {
                    JsValue::from_str(&format!("the game data archive is damaged: {error}"))
                }));
            }
            frame += 1;
        }
        handle.flush()?;
        buffer = buffer.slice((frame_start(frame) - buffer_start) as u32, buffer.length());
        buffer_start = frame_start(frame);
        state.done_files = written.len() as u32;
        state.path = written
            .last()
            .map(|entry| entry.path.clone())
            .unwrap_or_default();
        progress(&state);
        let checkpoint = format!(
            "{CHECKPOINT_HEADER}\t{}\t{frame}\n{}",
            archive.version,
            pack::index_text(&written, offset)
        );
        opfs::write_file(
            &opfs::file(storage, STARTED_FILE, true).await?,
            checkpoint.as_bytes(),
        )
        .await?;
    }
    if written.len() as u32 != archive.files || offset != archive.bytes {
        return Err(JsValue::from_str(
            "the game data archive does not match its manifest",
        ));
    }
    Ok(written)
}

fn unpack_frame(
    frame: Downloaded,
    output: &mut impl Write,
    written: &mut Vec<PackEntry>,
    offset: &mut u64,
) -> io::Result<()> {
    for entry in
        tar::Archive::new(StreamingDecoder::new(frame).map_err(io::Error::other)?).entries()?
    {
        let mut entry = entry?;
        if !entry.header().entry_type().is_file() {
            continue;
        }
        let length = entry.size();
        written.push(PackEntry {
            path: String::from_utf8_lossy(&entry.path_bytes()).into_owned(),
            offset: *offset,
            length,
        });
        if io::copy(&mut entry, output)? != length {
            return Err(io::ErrorKind::UnexpectedEof.into());
        }
        *offset += length;
    }
    Ok(())
}

async fn resume(storage: &FileSystemDirectoryHandle, archive: &Archive) -> (usize, Vec<PackEntry>) {
    let Ok(file) = opfs::file(storage, STARTED_FILE, false).await else {
        return (0, Vec::new());
    };
    let text =
        String::from_utf8_lossy(&opfs::read_file(&file).await.unwrap_or_default()).into_owned();
    let parsed = text.split_once('\n').and_then(|(header, index)| {
        let (version, frame) = header
            .strip_prefix(CHECKPOINT_HEADER)?
            .strip_prefix('\t')?
            .split_once('\t')?;
        let frame: usize = frame.parse().ok()?;
        let (entries, _) = pack::parse_index(index)?;
        (version == archive.version && frame < archive.frames.len()).then_some((frame, entries))
    });
    parsed.unwrap_or_default()
}

async fn download(
    part: &Part,
    kept: &Uint8Array,
    state: &mut Progress,
    progress: &dyn Fn(&Progress),
) -> Result<Uint8Array, JsValue> {
    let base = state.done_bytes;
    let mut attempt = 1;
    loop {
        match fetch_part(part, kept, base, state, progress).await {
            Ok(bytes) => {
                state.done_bytes = base + part.bytes;
                return Ok(bytes);
            }
            Err(error) if attempt == ATTEMPTS => return Err(error),
            Err(_) => {
                state.done_bytes = base;
                progress(state);
                sleep(1000 * attempt).await;
                attempt += 1;
            }
        }
    }
}

async fn fetch_part(
    part: &Part,
    kept: &Uint8Array,
    base: u64,
    state: &mut Progress,
    progress: &dyn Fn(&Progress),
) -> Result<Uint8Array, JsValue> {
    let response = fetch(&part.url, RequestCache::NoStore).await?;
    if !response.ok() {
        return Err(JsValue::from_str(&format!(
            "{}: HTTP {}",
            part.url,
            response.status()
        )));
    }
    let Some(body) = response.body() else {
        return Err(JsValue::from_str(&format!("{}: no content", part.url)));
    };
    let reader: ReadableStreamDefaultReader = body.get_reader().unchecked_into();
    let bytes = Uint8Array::new_with_length(kept.length() + part.bytes as u32);
    bytes.set(kept, 0);
    let mut filled = 0;
    loop {
        let chunk = JsFuture::from(reader.read()).await?;
        if Reflect::get(&chunk, &"done".into())?
            .as_bool()
            .unwrap_or(true)
        {
            break;
        }
        let value: Uint8Array = Reflect::get(&chunk, &"value".into())?.unchecked_into();
        if filled + value.length() as u64 > part.bytes {
            return Err(JsValue::from_str(&format!(
                "{}: more than the expected {} bytes",
                part.url, part.bytes
            )));
        }
        bytes.set(&value, kept.length() + filled as u32);
        filled += value.length() as u64;
        let shown = state.done_bytes / SHOWN_BYTES;
        state.done_bytes = base + filled;
        if state.done_bytes / SHOWN_BYTES != shown {
            progress(state);
        }
    }
    if filled != part.bytes {
        return Err(JsValue::from_str(&format!(
            "{}: expected {} bytes, received {filled}",
            part.url, part.bytes
        )));
    }
    if sha256(&bytes.subarray(kept.length(), bytes.length())).await? != part.sha256 {
        return Err(JsValue::from_str(&format!(
            "{}: the content does not match its SHA-256",
            part.url
        )));
    }
    Ok(bytes)
}

async fn fetch(url: &str, cache: RequestCache) -> Result<Response, JsValue> {
    let scope: WorkerGlobalScope = js_sys::global().unchecked_into();
    let init = RequestInit::new();
    init.set_cache(cache);
    Ok(JsFuture::from(scope.fetch_with_str_and_init(url, &init))
        .await?
        .unchecked_into())
}

async fn sha256(bytes: &Uint8Array) -> Result<String, JsValue> {
    let scope: WorkerGlobalScope = js_sys::global().unchecked_into();
    let digest = JsFuture::from(
        scope
            .crypto()?
            .subtle()
            .digest_with_str_and_js_u8_array("SHA-256", bytes)?,
    )
    .await?;
    Ok(Uint8Array::new(&digest)
        .to_vec()
        .iter()
        .map(|byte| format!("{byte:02x}"))
        .collect())
}

async fn sleep(milliseconds: u32) {
    let promise = Promise::new(&mut |resolve, _| {
        let scope: WorkerGlobalScope = js_sys::global().unchecked_into();
        let _ = scope
            .set_timeout_with_callback_and_timeout_and_arguments_0(&resolve, milliseconds as i32);
    });
    let _ = JsFuture::from(promise).await;
}
