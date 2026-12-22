use crate::ClientConfig;
use crate::interface::MoviePicture;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_platform::VirtualKey;
use liberty_video::MovieFrame;
use liberty_video::MoviePlayer;
use std::cell::Cell;
use std::cell::RefCell;
use std::path::PathBuf;
use std::time::Duration;

#[derive(Default)]
struct Playing {
    path: PathBuf,
    reported: bool,
    skip_posted: bool,
    last_compared: u32,
    step_start: u64,
    mismatch: String,
}

enum Match {
    Yes(i32),
    No(String),
    Untold,
}

thread_local! {
    static MOVIES_ROUTE_CONFIGURED_MOVIES: Cell<i32> = const { Cell::new(0) };
    static MOVIES_ROUTE_STARTED_MOVIES: Cell<i32> = const { Cell::new(0) };
    static MOVIES_ROUTE_SKIPPED_MOVIES: Cell<i32> = const { Cell::new(0) };
    static MOVIES_ROUTE_PLAYING: RefCell<Option<Playing>> = const { RefCell::new(None) };
}

pub struct MoviesRoute;

impl MoviesRoute {
    pub const ROUTE: TestRoute = TestRoute {
        prepare: Some(Self::prepare),
        movie: Some(Self::movie),
        ..TestRoute::new("movies", || Box::pin(Self::run()))
    };
    const SHIPPED_MOVIES: [&str; 3] = [
        "movies\\MGS_Logo_Final.wmv",
        "movies\\DA_Logo_Final.wmv",
        "movies\\FL_Intro.wmv",
    ];
    const SKIP_KEYS: [VirtualKey; 2] = [VirtualKey::Escape, VirtualKey::Shift];
    pub const MIN_FRAMES: u32 = 15;
    pub const MIN_CLOCK: Duration = Duration::from_millis(500);
    pub const MIN_AUDIO_SAMPLE_FRAMES: u64 = 17640;
    pub const CHECK_TIME: u64 = 10000;
    pub const SKIP_TIME: u64 = 2000;
    pub const GRID_COLUMNS: i32 = 8;
    pub const GRID_ROWS: i32 = 6;
    pub const CHANNEL_TOLERANCE: i32 = 16;
    fn difference(first_pixel: u32, second_pixel: u32) -> i32 {
        let channel = |pixel: u32, shift: u32| ((pixel >> shift) & 0xFF) as i32;
        [0, 8, 16]
            .iter()
            .map(|&shift| (channel(first_pixel, shift) - channel(second_pixel, shift)).abs())
            .max()
            .unwrap_or(0)
    }
    fn compare_picture(frame: &MovieFrame) -> Match {
        let Some((window, width, height)) = TestDriver::capture_pixels() else {
            return Match::No("the window could not be captured".to_string());
        };
        let (frame_width, frame_height) = (frame.width() as i32, frame.height() as i32);
        let place = MoviePicture::place(frame_width, frame_height);
        if place.right > width || place.bottom > height {
            return Match::No(format!(
                "the window ({width} x {height}) is smaller than the screen"
            ));
        }

        let pixels = frame.pixels();
        let movie_pixel = |x: i32, y: i32| {
            let offset = y as usize * frame.stride() + x as usize * 4;
            u32::from_le_bytes([
                pixels[offset],
                pixels[offset + 1],
                pixels[offset + 2],
                pixels[offset + 3],
            ])
        };
        let window_pixel = |x: i32, y: i32| window[(y * width + x) as usize];
        let (mut flip_shows, mut mirror_shows, mut color_shows) = (false, false, false);
        let mut largest = 0;
        for row in 0..Self::GRID_ROWS {
            for column in 0..Self::GRID_COLUMNS {
                let frame_x = frame_width * (2 * column + 1) / (2 * Self::GRID_COLUMNS);
                let frame_y = frame_height * (2 * row + 1) / (2 * Self::GRID_ROWS);
                let window_x = place.left + frame_x * (place.right - place.left) / frame_width;
                let window_y = place.top + frame_y * (place.bottom - place.top) / frame_height;
                let movie = movie_pixel(frame_x, frame_y);
                let shown = window_pixel(window_x, window_y);
                let difference = Self::difference(movie, shown);
                largest = largest.max(difference);
                if difference > Self::CHANNEL_TOLERANCE {
                    return Match::No(format!(
                        "at {window_x}, {window_y} the window shows {:06X}, the movie {:06X}",
                        shown & 0xFFFFFF,
                        movie & 0xFFFFFF
                    ));
                }
                flip_shows |=
                    Self::difference(movie, movie_pixel(frame_x, frame_height - 1 - frame_y))
                        > Self::CHANNEL_TOLERANCE;
                mirror_shows |=
                    Self::difference(movie, movie_pixel(frame_width - 1 - frame_x, frame_y))
                        > Self::CHANNEL_TOLERANCE;
                color_shows |= (((movie >> 16) & 0xFF) as i32 - (movie & 0xFF) as i32).abs()
                    > Self::CHANNEL_TOLERANCE;
            }
        }
        let middle_x = (place.left + place.right) / 2;
        let middle_y = (place.top + place.bottom) / 2;
        let edges = [
            (place.left, middle_y, place.left - 1, middle_y),
            (place.right - 1, middle_y, place.right, middle_y),
            (middle_x, place.top, middle_x, place.top - 1),
            (middle_x, place.bottom - 1, middle_x, place.bottom),
        ];
        for (inside_x, inside_y, beside_x, beside_y) in edges {
            let frame_x = (inside_x - place.left) * frame_width / (place.right - place.left);
            let frame_y = (inside_y - place.top) * frame_height / (place.bottom - place.top);
            let movie = movie_pixel(frame_x, frame_y);
            let shown = window_pixel(inside_x, inside_y);
            if Self::difference(movie, shown) > Self::CHANNEL_TOLERANCE {
                return Match::No(format!(
                    "at the edge {inside_x}, {inside_y} the window shows {:06X}, the movie {:06X}",
                    shown & 0xFFFFFF,
                    movie & 0xFFFFFF
                ));
            }
            if beside_x >= 0
                && beside_x < width
                && beside_y >= 0
                && beside_y < height
                && Self::difference(window_pixel(beside_x, beside_y), 0) > Self::CHANNEL_TOLERANCE
            {
                return Match::No(format!(
                    "at {beside_x}, {beside_y}, beside the picture, the window shows {:06X}",
                    window_pixel(beside_x, beside_y) & 0xFFFFFF
                ));
            }
        }
        if flip_shows && mirror_shows && color_shows {
            Match::Yes(largest)
        } else {
            Match::Untold
        }
    }
    fn skip_key() -> VirtualKey {
        Self::SKIP_KEYS[(MOVIES_ROUTE_STARTED_MOVIES.get() - 1) as usize % Self::SKIP_KEYS.len()]
    }
    fn fail(why: &str) {
        TestDriver::finish(false, Some(why));
    }
    fn prepare() {
        let config = ClientConfig::current();
        let mut movies = config.movie_files.borrow_mut();
        let mut configured = movies.iter().filter(|movie| !movie.is_empty()).count();
        if configured == 0 {
            for (place, movie) in movies.iter_mut().zip(Self::SHIPPED_MOVIES) {
                *place = movie.to_string();
                configured += 1;
            }
            TestDriver::report("no movie_file: the shipped movies");
        }
        MOVIES_ROUTE_CONFIGURED_MOVIES.set(configured as i32);
    }
    fn movie(movie: &MoviePlayer) {
        let playing = MOVIES_ROUTE_PLAYING.with(|cell| cell.borrow_mut().take());
        let playing = Self::check_movie(movie, playing);
        MOVIES_ROUTE_PLAYING.with(|cell| *cell.borrow_mut() = playing);
    }
    fn check_movie(movie: &MoviePlayer, before: Option<Playing>) -> Option<Playing> {
        let now = TestDriver::milliseconds();
        let mut playing = match before {
            Some(playing) if playing.path == movie.path() => playing,
            before => {
                let late = before
                    .filter(|before| before.skip_posted)
                    .map_or(0, |before| now - before.step_start);
                if late > Self::SKIP_TIME {
                    Self::fail(&format!(
                        "movie {} started {late} ms after the skip",
                        MOVIES_ROUTE_STARTED_MOVIES.get() + 1
                    ));
                    return None;
                }
                MOVIES_ROUTE_STARTED_MOVIES.set(MOVIES_ROUTE_STARTED_MOVIES.get() + 1);
                Playing {
                    path: movie.path().to_path_buf(),
                    step_start: now,
                    ..Default::default()
                }
            }
        };
        let started = MOVIES_ROUTE_STARTED_MOVIES.get();
        let waited = now - playing.step_start;

        if playing.skip_posted {
            if waited > Self::SKIP_TIME {
                Self::fail(&format!(
                    "{:?} did not skip movie {started}",
                    Self::skip_key()
                ));
            }
            return Some(playing);
        }

        if movie.frames_shown() < Self::MIN_FRAMES
            || movie.clock() < Self::MIN_CLOCK
            || movie.audio_played() < Self::MIN_AUDIO_SAMPLE_FRAMES
        {
            if waited > Self::CHECK_TIME {
                Self::fail(&format!(
                    "movie {started} did not play: {} pictures, {:.2} s, {} sound frames",
                    movie.frames_shown(),
                    movie.clock().as_secs_f64(),
                    movie.audio_played()
                ));
            }
            return Some(playing);
        }
        if !playing.reported {
            TestDriver::report(&format!(
                "movie {started} playing ({} x {})",
                movie.frame().width(),
                movie.frame().height()
            ));
            playing.reported = true;
        }

        if movie.frames_shown() == playing.last_compared {
            return Some(playing);
        }
        playing.last_compared = movie.frames_shown();
        match Self::compare_picture(movie.frame()) {
            Match::Yes(largest) => {
                TestDriver::report(&format!(
                    "movie {started} picture matches the window (largest difference {largest})"
                ));
                TestDriver::post_key(Self::skip_key());
                TestDriver::report(&format!(
                    "movie {started} skipped with {:?}",
                    Self::skip_key()
                ));
                playing.skip_posted = true;
                MOVIES_ROUTE_SKIPPED_MOVIES.set(MOVIES_ROUTE_SKIPPED_MOVIES.get() + 1);
                playing.step_start = now;
                return Some(playing);
            }
            Match::No(mismatch) => playing.mismatch = mismatch,
            Match::Untold => {}
        }
        if waited > Self::CHECK_TIME {
            let mismatch = if playing.mismatch.is_empty() {
                "no picture could show a flip or a colour swap"
            } else {
                &playing.mismatch
            };
            Self::fail(&format!("movie {started}: {mismatch}"));
        }
        Some(playing)
    }
    async fn run() {
        let (configured, started, skipped) = (
            MOVIES_ROUTE_CONFIGURED_MOVIES.get(),
            MOVIES_ROUTE_STARTED_MOVIES.get(),
            MOVIES_ROUTE_SKIPPED_MOVIES.get(),
        );
        if started != configured || skipped != configured {
            Self::fail(&format!(
                "{started} of {configured} movies seen, {skipped} skipped"
            ));
            return;
        }
        TestDriver::finish(true, None);
    }
}
