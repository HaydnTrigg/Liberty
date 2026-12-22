use std::time::Duration;

pub struct MovieFrame {
    pixels: Vec<u8>,
    width: usize,
    height: usize,
    time: Duration,
}

impl MovieFrame {
    pub const BYTES_PER_PIXEL: usize = 4;

    pub const NONE: MovieFrame = MovieFrame {
        pixels: Vec::new(),
        width: 0,
        height: 0,
        time: Duration::ZERO,
    };

    pub fn pixels(&self) -> &[u8] {
        &self.pixels
    }

    pub fn width(&self) -> usize {
        self.width
    }

    pub fn height(&self) -> usize {
        self.height
    }

    pub fn stride(&self) -> usize {
        self.width * Self::BYTES_PER_PIXEL
    }

    pub fn time(&self) -> Duration {
        self.time
    }
}
