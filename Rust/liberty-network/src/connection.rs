use std::hash::{Hash, Hasher};
use std::io;
use std::mem;
use std::sync::Mutex;
use std::sync::atomic::{AtomicI32, AtomicI64, AtomicU32, Ordering};

use liberty_platform::Log;

use crate::frame_codec::FrameCodec;
use crate::frame_kind::FrameKind;
use crate::network_trace::NetworkTrace;
use crate::runtime::{self, Cancellation, Shared, tick_count64};
use crate::transport::{FrameReader, FrameWriter, NetError, Transport};
use crate::{ConnectionStatistics, Protocol};

struct Outgoing {
    bytes: Vec<u8>,
    is_message: bool,
}

const SAMPLE_INTERVAL_MILLISECONDS: i64 = 1000;
const QUEUE_SAMPLES: i64 = 3;
const INITIAL_QUEUE_SAMPLE: i64 = 1000;
const SATURATION_PER_QUEUED_BYTE: f64 = 0.0005;

#[cfg(not(target_arch = "wasm32"))]
pub(crate) type ReceivedCallback = Shared<dyn Fn(&Connection, FrameKind, Vec<u8>) + Send + Sync>;

#[cfg(target_arch = "wasm32")]
pub(crate) type ReceivedCallback = Shared<dyn Fn(&Connection, FrameKind, Vec<u8>)>;

#[cfg(not(target_arch = "wasm32"))]
pub(crate) type ClosedCallback = Box<dyn FnOnce(&Connection) + Send>;

#[cfg(target_arch = "wasm32")]
pub(crate) type ClosedCallback = Box<dyn FnOnce(&Connection)>;

struct State {
    queue: Vec<Outgoing>,
    queue_history: [i64; 3],
    writing: bool,
    closing: bool,
    queued_bytes: i64,
    close_start_time: i64,
    last_sample_time: i64,
    bytes_sent_at_last_sample: i64,
    throughput: i64,
    link_saturation: f64,
}

struct Inner {
    sync: Mutex<State>,
    reader: Mutex<Option<Box<dyn FrameReader>>>,
    writer: Mutex<Option<Box<dyn FrameWriter>>>,
    stopping: Cancellation,
    closed: Mutex<Option<ClosedCallback>>,
    peer: String,
    id: AtomicU32,
    is_closed: AtomicI32,
    bytes_sent: AtomicI64,
    bytes_received: AtomicI64,
    messages_sent: AtomicI64,
    messages_received: AtomicI64,
    frames_sent: AtomicI64,
    frames_received: AtomicI64,
    last_send_time: AtomicI64,
    last_receive_time: AtomicI64,
}

#[derive(Clone)]
pub struct Connection {
    inner: Shared<Inner>,
}

impl PartialEq for Connection {
    fn eq(&self, other: &Connection) -> bool {
        Shared::ptr_eq(&self.inner, &other.inner)
    }
}

impl Eq for Connection {}

impl Hash for Connection {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (Shared::as_ptr(&self.inner) as usize).hash(state);
    }
}

impl std::fmt::Debug for Connection {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        write!(formatter, "Connection {} ({})", self.id(), self.inner.peer)
    }
}

fn closed_error() -> NetError {
    NetError::Io(io::Error::new(
        io::ErrorKind::NotConnected,
        "the connection is closed",
    ))
}

impl Connection {
    pub(crate) fn new(transport: Transport) -> Connection {
        let now = tick_count64();
        Connection {
            inner: Shared::new(Inner {
                sync: Mutex::new(State {
                    queue: Vec::new(),
                    queue_history: [INITIAL_QUEUE_SAMPLE; 3],
                    writing: false,
                    closing: false,
                    queued_bytes: 0,
                    close_start_time: 0,
                    last_sample_time: now,
                    bytes_sent_at_last_sample: 0,
                    throughput: 0,
                    link_saturation: 0.0,
                }),
                reader: Mutex::new(Some(transport.reader)),
                writer: Mutex::new(Some(transport.writer)),
                stopping: Cancellation::new(),
                closed: Mutex::new(None),
                peer: transport.peer,
                id: AtomicU32::new(0),
                is_closed: AtomicI32::new(0),
                bytes_sent: AtomicI64::new(0),
                bytes_received: AtomicI64::new(0),
                messages_sent: AtomicI64::new(0),
                messages_received: AtomicI64::new(0),
                frames_sent: AtomicI64::new(0),
                frames_received: AtomicI64::new(0),
                last_send_time: AtomicI64::new(now),
                last_receive_time: AtomicI64::new(now),
            }),
        }
    }

    pub(crate) fn id(&self) -> u32 {
        self.inner.id.load(Ordering::SeqCst)
    }

    pub(crate) fn set_id(&self, id: u32) {
        self.inner.id.store(id, Ordering::SeqCst);
    }

    pub(crate) fn peer(&self) -> &str {
        &self.inner.peer
    }

    pub fn is_open(&self) -> bool {
        self.inner.is_closed.load(Ordering::SeqCst) == 0
    }

    pub fn link_saturation(&self) -> f64 {
        let state = self.inner.sync.lock().unwrap();
        if self.is_open() {
            state.link_saturation
        } else {
            0.0
        }
    }

    pub fn statistics(&self) -> ConnectionStatistics {
        let state = self.inner.sync.lock().unwrap();
        ConnectionStatistics {
            bytes_sent: self.inner.bytes_sent.load(Ordering::SeqCst),
            bytes_received: self.inner.bytes_received.load(Ordering::SeqCst),
            messages_sent: self.inner.messages_sent.load(Ordering::SeqCst),
            messages_received: self.inner.messages_received.load(Ordering::SeqCst),
            frames_sent: self.inner.frames_sent.load(Ordering::SeqCst),
            frames_received: self.inner.frames_received.load(Ordering::SeqCst),
            throughput: state.throughput,
            queued_bytes: state.queued_bytes,
        }
    }

    pub(crate) async fn write_async(&self, frame: Vec<u8>) -> Result<(), NetError> {
        let length = frame.len() as i64;
        let Some(mut writer) = self.inner.writer.lock().unwrap().take() else {
            return Err(closed_error());
        };
        let written = self.inner.stopping.run(writer.write(frame)).await;
        self.restore_writer(writer);
        written.unwrap_or(Err(NetError::Cancelled))?;
        self.inner.bytes_sent.fetch_add(length, Ordering::SeqCst);
        self.inner.frames_sent.fetch_add(1, Ordering::SeqCst);
        self.inner
            .last_send_time
            .store(tick_count64(), Ordering::SeqCst);
        Ok(())
    }

    pub(crate) async fn shutdown_send(&self) {
        let Some(mut writer) = self.inner.writer.lock().unwrap().take() else {
            return;
        };
        self.inner.stopping.run(writer.shutdown_send()).await;
        self.restore_writer(writer);
    }

    fn restore_writer(&self, writer: Box<dyn FrameWriter>) {
        let mut slot = self.inner.writer.lock().unwrap();
        if !self.inner.stopping.is_cancelled() {
            *slot = Some(writer);
        }
    }

    pub(crate) async fn read_frame_async(&self) -> Result<(FrameKind, Vec<u8>), NetError> {
        let Some(mut reader) = self.inner.reader.lock().unwrap().take() else {
            return Err(closed_error());
        };
        let read = self.inner.stopping.run(reader.read_frame()).await;
        {
            let mut slot = self.inner.reader.lock().unwrap();
            if !self.inner.stopping.is_cancelled() {
                *slot = Some(reader);
            }
        }
        let (kind, body) = read.unwrap_or(Err(NetError::Cancelled))?;
        self.inner.bytes_received.fetch_add(
            Protocol::FRAME_HEADER_SIZE as i64 + body.len() as i64,
            Ordering::SeqCst,
        );
        self.inner.frames_received.fetch_add(1, Ordering::SeqCst);
        self.inner
            .last_receive_time
            .store(tick_count64(), Ordering::SeqCst);
        Ok((kind, body))
    }

    pub(crate) fn start(&self, on_received: ReceivedCallback, on_closed: ClosedCallback) {
        *self.inner.closed.lock().unwrap() = Some(on_closed);
        runtime::spawn(self.clone().receive_loop(on_received));
        runtime::spawn(self.clone().keep_alive_loop());
    }

    pub fn send(&self, message: &[u8]) -> bool {
        if message.len() > Protocol::MAX_MESSAGE_SIZE as usize {
            Log::error(&format!(
                "A message of {} bytes is too big to send.",
                message.len()
            ));
            return false;
        }
        if !self.enqueue(
            Outgoing {
                bytes: message.to_vec(),
                is_message: true,
            },
            false,
        ) {
            return false;
        }
        if NetworkTrace::enabled() {
            NetworkTrace::message("send", self.id(), message);
        }
        true
    }

    pub(crate) fn send_frame(&self, frame: Vec<u8>) -> bool {
        self.enqueue(
            Outgoing {
                bytes: frame,
                is_message: false,
            },
            false,
        )
    }

    pub fn disconnect(&self) {
        self.enqueue(
            Outgoing {
                bytes: FrameCodec::frame_empty(FrameKind::Goodbye),
                is_message: false,
            },
            true,
        );
    }

    pub(crate) fn abort(&self) {
        if self.inner.is_closed.swap(1, Ordering::SeqCst) != 0 {
            return;
        }
        self.inner.stopping.cancel();
        drop(self.inner.reader.lock().unwrap().take());
        drop(self.inner.writer.lock().unwrap().take());
        let closed = self.inner.closed.lock().unwrap().take();
        if let Some(closed) = closed {
            closed(self);
        }
    }

    pub(crate) fn update_queue_history(&self, now: i64) -> bool {
        let mut state = self.inner.sync.lock().unwrap();
        let elapsed = now - state.last_sample_time;
        if elapsed <= SAMPLE_INTERVAL_MILLISECONDS {
            return false;
        }
        state.last_sample_time = now;

        let total = state.queued_bytes + state.queue_history[0] + state.queue_history[1];
        state.queue_history[2] = state.queue_history[1];
        state.queue_history[1] = state.queue_history[0];
        state.queue_history[0] = state.queued_bytes;
        state.link_saturation = (total / QUEUE_SAMPLES) as f64 * SATURATION_PER_QUEUED_BYTE;

        let sent = self.inner.bytes_sent.load(Ordering::SeqCst);
        state.throughput = (sent - state.bytes_sent_at_last_sample) * 1000 / elapsed;
        state.bytes_sent_at_last_sample = sent;
        true
    }

    fn enqueue(&self, entry: Outgoing, is_last: bool) -> bool {
        {
            let mut state = self.inner.sync.lock().unwrap();
            if state.closing || self.inner.is_closed.load(Ordering::SeqCst) != 0 {
                return false;
            }
            if is_last {
                state.closing = true;
                state.close_start_time = tick_count64();
            }
            if entry.is_message {
                state.queued_bytes += entry.bytes.len() as i64;
            }
            state.queue.push(entry);
            if state.writing {
                return true;
            }
            state.writing = true;
        }
        runtime::spawn(self.clone().write_loop());
        true
    }

    async fn write_loop(self) {
        if self.write_entries().await.is_err() {
            self.abort();
        }
    }

    async fn write_entries(&self) -> Result<(), NetError> {
        loop {
            let entries = {
                let mut state = self.inner.sync.lock().unwrap();
                if state.queue.is_empty() {
                    state.writing = false;
                    return Ok(());
                }
                mem::take(&mut state.queue)
            };

            let mut batch: Vec<Vec<u8>> = Vec::new();
            let mut batch_content = 0i32;
            let mut message_bytes = 0i64;
            let mut goodbye = false;
            for entry in entries {
                if entry.is_message {
                    let length = entry.bytes.len() as i32;
                    if !batch.is_empty()
                        && batch_content + size_of::<u32>() as i32 + length
                            > Protocol::MAX_BATCH_CONTENT
                    {
                        self.write_batch(&mut batch).await?;
                        batch_content = 0;
                    }
                    batch.push(entry.bytes);
                    batch_content += size_of::<u32>() as i32 + length;
                    message_bytes += length as i64;
                    continue;
                }
                self.write_batch(&mut batch).await?;
                batch_content = 0;
                goodbye = entry.bytes[Protocol::FRAME_KIND_OFFSET as usize] == FrameKind::Goodbye.0;
                self.write_async(entry.bytes).await?;
            }
            self.write_batch(&mut batch).await?;

            self.inner.sync.lock().unwrap().queued_bytes -= message_bytes;
            if goodbye {
                self.shutdown_send().await;
                return Ok(());
            }
        }
    }

    async fn write_batch(&self, batch: &mut Vec<Vec<u8>>) -> Result<(), NetError> {
        if batch.is_empty() {
            return Ok(());
        }
        self.write_async(FrameCodec::batch(batch)).await?;
        self.inner
            .messages_sent
            .fetch_add(batch.len() as i64, Ordering::SeqCst);
        batch.clear();
        Ok(())
    }

    async fn receive_loop(self, on_received: ReceivedCallback) {
        loop {
            let error = match self.read_frame_async().await {
                Ok((FrameKind::Batch, body)) => match FrameCodec::read_batch(&body) {
                    Ok(messages) => {
                        for message in messages {
                            self.inner.messages_received.fetch_add(1, Ordering::SeqCst);
                            if NetworkTrace::enabled() {
                                NetworkTrace::message("receive", self.id(), &message);
                            }
                            on_received(&self, FrameKind::Batch, message);
                        }
                        continue;
                    }
                    Err(error) => error,
                },
                Ok((FrameKind::KeepAlive, _)) => continue,
                Ok((FrameKind::Goodbye, _)) => {
                    self.abort();
                    return;
                }
                Ok((kind, body)) => {
                    on_received(&self, kind, body);
                    continue;
                }
                Err(error) => error,
            };
            if let NetError::InvalidData(message) = error {
                Log::warning(&format!("Connection {}: {message}; closed.", self.id()));
            }
            break;
        }
        self.abort();
    }

    async fn keep_alive_loop(self) {
        loop {
            if self
                .inner
                .stopping
                .run(runtime::sleep(Protocol::KEEP_ALIVE_CHECK_INTERVAL))
                .await
                .is_none()
            {
                return;
            }
            let now = tick_count64();
            let idle;
            {
                let state = self.inner.sync.lock().unwrap();
                if state.closing {
                    if now - state.close_start_time > Protocol::CLOSE_TIMEOUT as i64 {
                        break;
                    }
                    continue;
                }
                idle = !state.writing;
            }
            if now - self.inner.last_receive_time.load(Ordering::SeqCst)
                > Protocol::DEAD_TIMEOUT as i64
            {
                Log::warning(&format!(
                    "Connection {}: nothing arrived for {} seconds; closed.",
                    self.id(),
                    Protocol::DEAD_TIMEOUT / 1000
                ));
                break;
            }
            if idle
                && now - self.inner.last_send_time.load(Ordering::SeqCst)
                    >= Protocol::KEEP_ALIVE_INTERVAL as i64
            {
                self.send_frame(FrameCodec::frame_empty(FrameKind::KeepAlive));
            }
        }
        self.abort();
    }
}
