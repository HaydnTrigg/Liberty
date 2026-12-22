use crate::audio::ClientSoundManager;
use crate::audio::ClientStreamer;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::ArchetypeClientVoiceArchetype;
use crate::common::PlayOptions;
use crate::common::Sound;
use crate::common::SoundSource;
use crate::common::VoiceProfile;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_audio::AudioStatistics;
use liberty_audio::StreamStatus;
use liberty_game::common::IdString;
use liberty_game::common::NicknameId;
use std::rc::Rc;

pub struct AudioRoute;

impl AudioRoute {
    pub const ROUTE: TestRoute = TestRoute::new("audio", || Box::pin(Self::run()));
    pub const MUSIC_TIME: u64 = 10000;
    pub const INSTANCE_TIME: u64 = 1000;
    pub const END_SLACK: u64 = 500;
    const ONE_SHOTS: [(Option<&str>, bool); 3] = [
        (Some("ui_select_confirm"), false),
        (Some("shield_offline"), true),
        (None, false),
    ];
    const STREAMED_SOUND: &str = "ui_effects_test";
    async fn until(mut done: impl FnMut() -> bool, time: u64, why: &str) {
        let start = TestDriver::milliseconds();
        RouteSteps::when(|| {
            if done() {
                return true;
            }
            if TestDriver::milliseconds() - start > time {
                TestDriver::finish(false, Some(why));
            }
            false
        })
        .await;
    }
    async fn failed<T>(why: &str) -> T {
        TestDriver::finish(false, Some(why));
        std::future::pending().await
    }
    fn length(archetype: &Rc<dyn ArchetypeClientSoundArchetype>) -> u32 {
        archetype
            .get_loaded()
            .filter(|loaded| !loaded.borrow().destroyed())
            .map_or(0, |loaded| loaded.borrow().duration_milliseconds())
    }
    fn music_playing() -> bool {
        let music = Sound::with_music(|music| music.borrow().clone());
        let stream = music.and_then(|music| music.stream.borrow().clone());
        stream.is_some_and(|stream| stream.status() == StreamStatus::Playing)
    }
    async fn play_one_shot(nickname: Option<&str>, is3d: bool) {
        let sound: Option<Rc<dyn ArchetypeClientSoundArchetype>> = match nickname {
            Some(nickname) => ArchetypeClientIniSound::find(IdString::new_name(Some(nickname)))
                .map(|sound| sound as _),
            None => VoiceProfile::find(NicknameId::create(Some("NNVoice"))).and_then(|voice| {
                let line = voice.lines.borrow().keys().next().copied()?;
                voice.find_line(line).map(|line| line as _)
            }),
        };
        let name = nickname.unwrap_or("the NNVoice's first line");
        let Some(sound) = sound.filter(|sound| sound.add_ref() && sound.get_loaded().is_some())
        else {
            return Self::failed(&format!("{name} did not load")).await;
        };
        let sound_length = Self::length(&sound);
        let parameters = PlayOptions::new();
        parameters.is3d.set(is3d);
        if is3d {
            let manager = ClientSoundManager::current();
            parameters
                .position
                .set(manager.get_ear_position() + manager.get_ear_orientation().get_i() * 100.0);
        }
        let mut instance: Option<Rc<dyn SoundSource>> = None;
        let playing = Sound::play_instance(Some(&sound), Some(&parameters), &mut instance, false);
        let Some(instance) = instance.filter(|_| playing) else {
            return Self::failed(&format!("{name} did not play")).await;
        };
        TestDriver::report(&format!("{name} playing ({sound_length} ms)"));
        Self::until(
            || ClientSoundManager::current().get_playing_sound_count() > 0,
            Self::INSTANCE_TIME,
            "a sound got no instance",
        )
        .await;
        let ended = || {
            ClientSoundManager::current().get_playing_sound_count() == 0 && instance.is_finished()
        };
        Self::until(
            ended,
            u64::from(sound_length) + Self::END_SLACK,
            "a sound played on past its length",
        )
        .await;
        instance.release();
        sound.release();
    }
    async fn play_stream() {
        let effect = ArchetypeClientIniSound::find(IdString::new_name(Some(Self::STREAMED_SOUND)))
            .filter(|effect| effect.add_ref());
        let Some(effect) = effect else {
            return Self::failed("the streamed sound did not load").await;
        };
        let effect: Rc<dyn ArchetypeClientSoundArchetype> = effect;
        let stream_length = Self::length(&effect);
        let stream = ClientStreamer::open(&effect.get_file(), true, true);
        effect.release();
        let Some(stream) = stream else {
            return Self::failed("the stream did not open").await;
        };
        TestDriver::report(&format!("stream open ({stream_length} ms)"));
        Self::until(
            || stream.status() == StreamStatus::Playing,
            Self::INSTANCE_TIME,
            "the stream does not play",
        )
        .await;
        let start = TestDriver::milliseconds();
        RouteSteps::when(|| TestDriver::milliseconds() - start >= u64::from(stream_length) * 3 / 2)
            .await;
        if stream.status() != StreamStatus::Playing {
            return Self::failed("the looping stream stopped").await;
        }
        stream.stop();
        if stream.status() != StreamStatus::Stopped {
            return Self::failed("the stream did not stop").await;
        }
        stream.restart();
        if stream.status() != StreamStatus::Playing {
            return Self::failed("the stream did not restart").await;
        }
        stream.dispose();
        if stream.status() != StreamStatus::Invalid {
            return Self::failed("the stream did not close").await;
        }
    }
    async fn run() {
        if !ClientSoundManager::is_available() || !ClientStreamer::started() {
            TestDriver::finish(false, Some("no sound manager or streamer"));
            return;
        }
        Self::until(
            Self::music_playing,
            Self::MUSIC_TIME,
            "the menu's music is not playing",
        )
        .await;
        TestDriver::report("music playing");
        for (nickname, is3d) in Self::ONE_SHOTS {
            Self::play_one_shot(nickname, is3d).await;
        }
        Self::play_stream().await;
        TestDriver::report("stream looped, stopped, restarted and closed");
        Sound::pause_all();
        Sound::resume_all();
        TestDriver::report(&format!(
            "Liberty.Audio: {} archetypes, {} streams",
            AudioStatistics::archetypes(),
            AudioStatistics::streams_opened()
        ));
        TestDriver::finish(true, None);
    }
    pub fn check_audio() -> Option<String> {
        if !AudioStatistics::engine_running() {
            return Some("audio: engineRunning is 0".to_string());
        }
        let failures = [
            ("archetypeFailures", AudioStatistics::archetype_failures()),
            ("decodeFailures", AudioStatistics::decode_failures()),
            ("voiceFailures", AudioStatistics::voice_failures()),
            ("streamFailures", AudioStatistics::stream_failures()),
        ];
        failures
            .iter()
            .find(|(_, count)| *count > 0)
            .map(|(name, count)| format!("audio: {name} is {count}"))
    }
}
