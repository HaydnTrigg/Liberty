use web_sys::MessagePort;

use crate::Streamer;
use crate::interop::output::web;

pub use crate::interop::output::web::WebAudioCounters;

pub fn attach_port(port: MessagePort, sample_rate: u32, channels: u32) {
    web::attach(port, sample_rate, channels);
}

pub fn pump() {
    Streamer::pump();
    web::pump();
}

pub fn counters() -> WebAudioCounters {
    web::counters()
}
