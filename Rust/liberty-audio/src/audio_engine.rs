use std::sync::atomic::{AtomicI32, Ordering};
use std::sync::{Arc, Mutex};

use liberty_platform::interop::HResult;

use crate::interop::{
    AudioEndpoint, MasteringVoice, WaveFormatEx, X3DAudio, X3DAudioHandle, XAudio2, XAudio2Library,
    XAudio2Voice,
};
use crate::{AudioStatistics, Positional, Reverb, ReverbSettings, SourcePcm, Voice};

static CURRENT: Mutex<Option<Arc<AudioEngine>>> = Mutex::new(None);

pub struct AudioEngine {
    xaudio2: XAudio2,
    mastering: MasteringVoice,
    reverb: Option<XAudio2Voice>,
    x3d_instance: X3DAudioHandle,
    output_channels: AtomicI32,
}

impl AudioEngine {
    fn new(xaudio2: XAudio2, mastering: MasteringVoice) -> AudioEngine {
        AudioEngine {
            xaudio2,
            mastering,
            reverb: None,
            x3d_instance: X3DAudioHandle::default(),
            output_channels: AtomicI32::new(0),
        }
    }

    pub(crate) fn current() -> Option<Arc<AudioEngine>> {
        CURRENT
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clone()
    }

    pub(crate) fn output_channels(&self) -> i32 {
        self.output_channels.load(Ordering::Relaxed)
    }

    pub(crate) fn master(&self) -> &XAudio2Voice {
        &self.mastering
    }

    pub(crate) fn reverb_return(&self) -> Option<&XAudio2Voice> {
        self.reverb.as_ref()
    }

    pub(crate) fn x3d_instance(&self) -> &X3DAudioHandle {
        &self.x3d_instance
    }

    #[cfg(feature = "testing")]
    pub(crate) fn xaudio2(&self) -> &XAudio2 {
        &self.xaudio2
    }

    pub fn start(muted: bool) -> bool {
        let mut current = CURRENT
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        if current.is_none() {
            *current = AudioEngine::create(muted).map(Arc::new);
        }
        AudioStatistics::set_engine_running(current.is_some());
        current.is_some()
    }

    pub fn stop() {
        let engine = CURRENT
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .take();
        if let Some(engine) = engine {
            engine.destroy();
        }
        AudioStatistics::set_engine_running(false);
    }

    pub(crate) fn create_voice(
        self: &Arc<AudioEngine>,
        channels: i32,
        samples_per_second: i32,
        bits_per_sample: i32,
    ) -> Option<Voice> {
        if !(1..=SourcePcm::MAX_CHANNELS).contains(&channels) {
            return None;
        }
        let format = WaveFormatEx::for_pcm(channels, samples_per_second, bits_per_sample);
        let mut sends: Vec<&XAudio2Voice> = vec![self.master()];
        if let Some(reverb) = &self.reverb {
            sends.push(reverb);
        }
        let voice = self.xaudio2.create_source_voice(
            &format,
            XAudio2Library::MAX_FREQUENCY_RATIO,
            &sends,
        )?;
        if let Some(reverb) = &self.reverb {
            voice.set_output_matrix(reverb, channels as u32, 1, &[0.0, 0.0]);
        }
        Some(Voice::new(self.clone(), voice, channels))
    }

    pub(crate) fn set_reverb(&self, settings: &ReverbSettings) -> bool {
        let Some(reverb) = &self.reverb else {
            return false;
        };
        reverb.set_effect_parameters(
            0,
            &Reverb::parameters(settings.environment, settings.decay, settings.damping),
        );
        reverb.set_volume(settings.volume.clamp(0.0, 1.0));
        true
    }

    fn create(muted: bool) -> Option<AudioEngine> {
        let xaudio2 = XAudio2Library::create()?;

        let mut device_mask = 0;
        let device_channels = AudioEndpoint::mix_channels(&mut device_mask);
        let Some(mastering) = xaudio2
            .create_mastering_voice(device_channels as u32, XAudio2Library::DEFAULT_SAMPLE_RATE)
        else {
            xaudio2.dispose();
            return None;
        };

        let mut engine = AudioEngine::new(xaudio2, mastering);
        if !engine.initialize(device_channels, device_mask) {
            engine.destroy();
            return None;
        }
        if muted {
            engine.mastering.set_volume(0.0);
        }
        Some(engine)
    }

    fn initialize(&mut self, device_channels: i32, device_mask: u32) -> bool {
        let details = self.mastering.get_voice_details();
        let output_channels = details.input_channels as i32;
        self.output_channels
            .store(output_channels, Ordering::Relaxed);

        let mut mask = self.mastering.get_channel_mask();
        if device_mask != 0 && device_channels == output_channels {
            mask = device_mask;
        }
        let channel_mask = if mask != 0 {
            mask
        } else if output_channels == 1 {
            X3DAudio::SPEAKER_FRONT_CENTER
        } else {
            X3DAudio::SPEAKER_FRONT_LEFT | X3DAudio::SPEAKER_FRONT_RIGHT
        };

        if !HResult::check(
            X3DAudio::initialize(
                channel_mask,
                Positional::SPEED_OF_SOUND,
                &mut self.x3d_instance,
            ),
            "X3DAudioInitialize",
        ) {
            return false;
        }

        if let Some(reverb_effect) = XAudio2Library::create_reverb() {
            self.reverb =
                self.xaudio2
                    .create_submix_voice(1, details.input_sample_rate, reverb_effect, 1);
            self.set_reverb(&ReverbSettings::ENGINE_DEFAULT);
        }
        true
    }

    fn destroy(&self) {
        if let Some(reverb) = &self.reverb {
            reverb.destroy_voice();
        }
        self.mastering.destroy_voice();
        self.xaudio2.dispose();
        self.output_channels.store(0, Ordering::Relaxed);
    }
}
