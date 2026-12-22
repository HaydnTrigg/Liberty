use liberty_audio::AudioStreamRef;
use liberty_audio::Streamer;
use liberty_files::DataFolder;
use std::cell::Cell;

thread_local! {
    static CLIENT_STREAMER_STARTED: Cell<bool> = Cell::new(Default::default());
}

pub struct ClientStreamer;

impl ClientStreamer {
    pub fn started() -> bool {
        CLIENT_STREAMER_STARTED.with(Cell::get)
    }
    pub fn set_started(value: bool) {
        CLIENT_STREAMER_STARTED.with(|cell| cell.set(value));
    }
    pub fn open(filename: &str, play: bool, r#loop: bool) -> Option<AudioStreamRef> {
        if !Self::started() {
            return None;
        }
        let contents = DataFolder::read_all_bytes(filename)?;
        if contents.is_empty() {
            return None;
        }
        Streamer::open(contents, play, r#loop, filename)
    }
}
