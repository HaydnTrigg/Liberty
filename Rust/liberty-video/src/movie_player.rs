use std::path::{Path, PathBuf};
use std::time::Duration;

use crate::MovieFrame;

pub struct MoviePlayer {
    path: PathBuf,
    frame: MovieFrame,
}

impl MoviePlayer {
    pub fn open(path: impl AsRef<Path>) -> Self {
        Self {
            path: path.as_ref().to_path_buf(),
            frame: MovieFrame::NONE,
        }
    }

    pub fn path(&self) -> &Path {
        &self.path
    }

    pub fn update(&mut self) -> bool {
        false
    }

    pub fn frame(&self) -> &MovieFrame {
        &self.frame
    }

    pub fn frames_shown(&self) -> u32 {
        0
    }

    pub fn clock(&self) -> Duration {
        Duration::ZERO
    }

    pub fn audio_played(&self) -> u64 {
        0
    }

    pub fn skip(&mut self) {}
}
