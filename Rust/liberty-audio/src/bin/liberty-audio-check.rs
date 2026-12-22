#[cfg(not(target_arch = "wasm32"))]
mod check {
    use std::cell::{Cell, RefCell};
    use std::fs;
    use std::path::{Path, PathBuf};
    use std::rc::Rc;
    use std::time::{Duration, Instant};

    use liberty_audio::testing::{self, DecodedPcm};
    use liberty_audio::{
        ArchetypeOptions, AudioEngine, AudioSource, AudioSourceBase, AudioSourceRef,
        AudioStatistics, ReverbSettings, SoundArchetypeRef, SoundCone, SoundManager,
        SoundManagerOptions, SoundSourceState, Streamer, Vector3,
    };
    use liberty_platform::EaxEnvironment;

    const CHUNK_BYTES: usize = 16384;
    const STEP_MILLISECONDS: u32 = 16;

    fn fnv(bytes: &[u8]) -> u64 {
        let mut hash: u64 = 14695981039346656037;
        for &value in bytes {
            hash ^= value as u64;
            hash = hash.wrapping_mul(1099511628211);
        }
        hash
    }

    fn describe(kind: &str, decoded: &Option<DecodedPcm>) -> String {
        match decoded {
            Some(value) => format!(
                "{kind} {} {} {} {} {:016x}",
                value.channels,
                value.bits_per_sample,
                value.samples_per_second,
                value.bytes.len(),
                fnv(&value.bytes)
            ),
            None => format!("{kind} none"),
        }
    }

    fn wave_files(root: &Path, folder: &Path, files: &mut Vec<String>) {
        let Ok(entries) = fs::read_dir(folder) else {
            return;
        };
        for entry in entries.flatten() {
            let path = entry.path();
            if path.is_dir() {
                wave_files(root, &path, files);
            } else if path
                .extension()
                .is_some_and(|extension| extension.eq_ignore_ascii_case("wav"))
            {
                let relative = path
                    .strip_prefix(root)
                    .unwrap_or(&path)
                    .to_string_lossy()
                    .replace('\\', "/");
                files.push(relative);
            }
        }
    }

    fn decode(arguments: &[String]) -> i32 {
        let root = PathBuf::from(&arguments[0]);
        let mut files = Vec::new();
        wave_files(&root, &root, &mut files);
        files.sort();
        let mut manifest = String::new();
        for relative in &files {
            let file = fs::read(root.join(relative)).unwrap_or_default();
            let archetype = testing::decode_archetype(&file, relative);
            let stream = testing::decode_stream(file, relative, CHUNK_BYTES);
            manifest.push_str(&format!(
                "{relative}\t{}\t{}\n",
                describe("A", &archetype),
                describe("S", &stream)
            ));
        }
        if fs::write(&arguments[1], manifest).is_err() {
            eprintln!("cannot write {}", arguments[1]);
            return 1;
        }
        if arguments.len() > 2 {
            let _ = fs::create_dir_all(&arguments[2]);
            for relative in &arguments[3..] {
                let file = fs::read(root.join(relative)).unwrap_or_default();
                let stem = relative.replace('/', "_");
                if let Some(archetype) = testing::decode_archetype(&file, relative) {
                    let _ = fs::write(
                        Path::new(&arguments[2]).join(format!("{stem}.archetype.pcm")),
                        &archetype.bytes,
                    );
                }
                if let Some(stream) = testing::decode_stream(file, relative, CHUNK_BYTES) {
                    let _ = fs::write(
                        Path::new(&arguments[2]).join(format!("{stem}.stream.pcm")),
                        &stream.bytes,
                    );
                }
            }
        }
        println!("{} files", files.len());
        0
    }

    struct TestSource {
        base: AudioSourceBase,
        archetype: Option<SoundArchetypeRef>,
        on: bool,
        is_3d: bool,
        looping: bool,
        start_time: u32,
        position: Vector3,
        velocity: Vector3,
        pan: f32,
        pitch: f32,
        attenuation: f32,
        started: Cell<u32>,
        released: Cell<u32>,
    }

    impl TestSource {
        fn new(archetype: Option<SoundArchetypeRef>, start_time: u32) -> TestSource {
            TestSource {
                base: AudioSourceBase::default(),
                archetype,
                on: true,
                is_3d: false,
                looping: false,
                start_time,
                position: Vector3::ZERO,
                velocity: Vector3::ZERO,
                pan: 0.0,
                pitch: 0.0,
                attenuation: 0.0,
                started: Cell::new(0),
                released: Cell::new(0),
            }
        }
    }

    impl AudioSource for TestSource {
        fn audio_source(&self) -> &AudioSourceBase {
            &self.base
        }

        fn audio_source_mut(&mut self) -> &mut AudioSourceBase {
            &mut self.base
        }

        fn describe(&mut self, state: &mut SoundSourceState) {
            state.archetype = self.archetype.clone();
            state.is_on = self.on;
            state.start_time = self.start_time;
            state.is_3d = self.is_3d;
            state.is_looping = self.looping;
            state.attenuation = self.attenuation;
            state.position = self.position;
            state.velocity = self.velocity;
            state.min_distance = 10.0;
            state.max_distance = 400.0;
            state.cone = SoundCone::OPEN;
            state.pan = self.pan;
            state.pitch = self.pitch;
        }

        fn instance_started(&self) {
            self.started.set(self.started.get() + 1);
        }

        fn instance_released(&self) {
            self.released.set(self.released.get() + 1);
        }
    }

    fn write_wave(path: &str, samples: &[f32], channels: u32, rate: u32) -> std::io::Result<()> {
        let data_bytes = (samples.len() * 2) as u32;
        let mut bytes = Vec::with_capacity(44 + data_bytes as usize);
        bytes.extend_from_slice(b"RIFF");
        bytes.extend_from_slice(&(36 + data_bytes).to_le_bytes());
        bytes.extend_from_slice(b"WAVEfmt ");
        bytes.extend_from_slice(&16u32.to_le_bytes());
        bytes.extend_from_slice(&1u16.to_le_bytes());
        bytes.extend_from_slice(&(channels as u16).to_le_bytes());
        bytes.extend_from_slice(&rate.to_le_bytes());
        bytes.extend_from_slice(&(rate * channels * 2).to_le_bytes());
        bytes.extend_from_slice(&((channels * 2) as u16).to_le_bytes());
        bytes.extend_from_slice(&16u16.to_le_bytes());
        bytes.extend_from_slice(b"data");
        bytes.extend_from_slice(&data_bytes.to_le_bytes());
        for &sample in samples {
            bytes.extend_from_slice(
                &((sample.clamp(-1.0, 1.0) * 32767.0).round() as i16).to_le_bytes(),
            );
        }
        fs::write(path, bytes)
    }

    fn report(samples: &[f32], channels: usize, rate: u32) {
        let frames = samples.len() / channels.max(1);
        let window = (rate / 2) as usize;
        let mut start = 0;
        while start < frames {
            let end = (start + window).min(frames);
            let mut line = format!("  {:5.1}s", start as f64 / rate as f64);
            for channel in 0..channels {
                let mut sum = 0.0f64;
                let mut peak = 0.0f32;
                for frame in start..end {
                    let value = samples[frame * channels + channel];
                    sum += (value * value) as f64;
                    peak = peak.max(value.abs());
                }
                let rms = (sum / (end - start).max(1) as f64).sqrt();
                line.push_str(&format!("  ch{channel} rms {rms:.4} peak {peak:.3}"));
            }
            println!("{line}");
            start = end;
        }
    }

    fn play(arguments: &[String]) -> i32 {
        let root = PathBuf::from(&arguments[0]);
        let output = &arguments[1];
        let seconds: u32 = arguments
            .get(2)
            .and_then(|value| value.parse().ok())
            .unwrap_or(10);
        let offline = arguments.iter().any(|argument| argument == "--offline");
        let moving_only = arguments.iter().any(|argument| argument == "--moving-only");
        let reverb = arguments.iter().any(|argument| argument == "--reverb");
        let read = |relative: &str| {
            fs::read(root.join(relative)).unwrap_or_else(|error| panic!("{relative}: {error}"))
        };

        let started = if offline {
            testing::start_offline(false, 2, 44100)
        } else {
            AudioEngine::start(false)
        };
        let offline = offline || !started;
        if !started && !testing::start_offline(false, 2, 44100) {
            eprintln!("no audio engine");
            return 1;
        }
        let (channels, rate) = testing::output_format().unwrap_or((2, 44100));
        println!(
            "engine: {} channels at {} Hz, {}",
            channels,
            rate,
            if offline { "offline" } else { "device" }
        );
        testing::set_capture(true);
        if !Streamer::initialize(1.0) {
            eprintln!("no streamer");
            return 1;
        }

        let mut manager = SoundManager::new();
        let mut options = SoundManagerOptions {
            right_handed: true,
            max_channels: 24,
            max_pan: 15.0,
            ..SoundManagerOptions::default()
        };
        if reverb {
            options.use_eax = true;
            options.reverb = ReverbSettings::new(EaxEnvironment::Hangar, 1.0, 3.0, 1.0);
        }
        if !manager.startup(&options) {
            eprintln!("sound manager did not start");
            return 1;
        }
        let pan = ArchetypeOptions::new(false, true, false, false);
        let positional = ArchetypeOptions::new(true, false, true, true);
        let pcm = manager.create_archetype(&read("2pop01.wav"), pan, "2pop01.wav");
        let eight_bit = manager.create_archetype(&read("null.wav"), pan, "null.wav");
        let dialogue = manager.create_archetype(
            &read("DIALOGUE/ASSIST_03/dx_s070x_1301_assist_03.wav"),
            pan,
            "dx_s070x_1301_assist_03.wav",
        );
        let engine = manager.create_archetype(
            &read("SOUNDS/ENGINES/engine_br_fighter_loop.wav"),
            positional,
            "engine_br_fighter_loop.wav",
        );
        for archetype in [&pcm, &eight_bit, &dialogue, &engine].into_iter().flatten() {
            archetype.borrow_mut().set_base_attenuation(-6.0);
        }

        let click = Rc::new(RefCell::new(TestSource::new(pcm.clone(), 0)));
        click.borrow_mut().pan = -10.0;
        let eight = Rc::new(RefCell::new(TestSource::new(eight_bit.clone(), 500)));
        let voice = Rc::new(RefCell::new(TestSource::new(dialogue.clone(), 1500)));
        let moving = Rc::new(RefCell::new(TestSource::new(engine.clone(), 0)));
        {
            let mut moving = moving.borrow_mut();
            moving.is_3d = true;
            moving.looping = true;
        }
        let sources: Vec<AudioSourceRef> = if moving_only {
            vec![moving.clone()]
        } else {
            vec![click.clone(), eight.clone(), voice.clone(), moving.clone()]
        };

        let stream = if moving_only {
            None
        } else {
            Streamer::open(read("MUSIC/music_cadiz.wav"), true, true, "music_cadiz.wav")
        };
        if let Some(stream) = &stream {
            stream.set_volume(-12.0);
        }

        manager.set_ear_orientation(Vector3::UNIT_Z, Vector3::UNIT_Y);
        manager.set_ear_position(Vector3::ZERO);
        let wall = Instant::now();
        let mut now: u32 = 0;
        let mut status_logged = false;
        while now < seconds * 1000 {
            let angle = now as f32 / 1000.0 * std::f32::consts::TAU / 4.0;
            let radius = 40.0;
            {
                let mut moving = moving.borrow_mut();
                moving.position = Vector3::new(radius * angle.sin(), 0.0, radius * angle.cos());
                moving.velocity = Vector3::new(radius * angle.cos(), 0.0, -radius * angle.sin())
                    * (std::f32::consts::TAU / 4.0);
            }
            manager.update(&sources, now).notify();
            if offline {
                let frames = (rate as u64 * (now + STEP_MILLISECONDS) as u64 / 1000
                    - rate as u64 * now as u64 / 1000) as usize;
                testing::render(frames);
                std::thread::sleep(Duration::from_millis(2));
            } else {
                let target = Duration::from_millis((now + STEP_MILLISECONDS) as u64);
                if let Some(wait) = target.checked_sub(wall.elapsed()) {
                    std::thread::sleep(wait);
                }
            }
            if now >= 3000 && !status_logged {
                status_logged = true;
                println!(
                    "at 3 s: {} playing, stream {:?}",
                    manager.playing_count(),
                    stream.as_ref().map(|stream| stream.status())
                );
            }
            now += STEP_MILLISECONDS;
        }
        if let Some(stream) = &stream {
            println!("stream status before dispose: {:?}", stream.status());
            stream.dispose();
            println!("stream status after dispose: {:?}", stream.status());
        }
        let playing = manager.playing_count();
        manager.shutdown().notify();
        Streamer::shutdown();
        let captured = testing::take_capture();
        if offline {
            testing::stop_offline();
        } else {
            AudioEngine::stop();
        }
        println!(
            "playing at end {playing}; started/released: click {}/{}, eight-bit {}/{}, voice {}/{}, moving {}/{}",
            click.borrow().started.get(),
            click.borrow().released.get(),
            eight.borrow().started.get(),
            eight.borrow().released.get(),
            voice.borrow().started.get(),
            voice.borrow().released.get(),
            moving.borrow().started.get(),
            moving.borrow().released.get()
        );
        println!(
            "statistics: {} archetypes, {} archetype failures, {} decode failures, {} voice failures, {} streams, {} stream failures",
            AudioStatistics::archetypes(),
            AudioStatistics::archetype_failures(),
            AudioStatistics::decode_failures(),
            AudioStatistics::voice_failures(),
            AudioStatistics::streams_opened(),
            AudioStatistics::stream_failures()
        );
        println!("captured {} frames", captured.len() / channels as usize);
        report(&captured, channels as usize, rate);
        if let Err(error) = write_wave(output, &captured, channels, rate) {
            eprintln!("cannot write {output}: {error}");
            return 1;
        }
        0
    }

    pub fn main() -> i32 {
        let arguments: Vec<String> = std::env::args().skip(1).collect();
        match arguments.first().map(String::as_str) {
            Some("decode") if arguments.len() >= 3 => decode(&arguments[1..]),
            Some("play") if arguments.len() >= 3 => play(&arguments[1..]),
            _ => {
                eprintln!(
                    "liberty-audio-check decode <audio folder> <manifest> [dump folder] [files...]"
                );
                eprintln!(
                    "liberty-audio-check play <audio folder> <output.wav> [seconds] [--offline] [--moving-only] [--reverb]"
                );
                2
            }
        }
    }
}

fn main() {
    #[cfg(not(target_arch = "wasm32"))]
    std::process::exit(check::main());
}
