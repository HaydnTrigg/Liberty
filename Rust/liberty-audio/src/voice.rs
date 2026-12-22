use std::sync::Arc;

use crate::interop::{DspOutput, EmitterSettings, Listener, SourceVoice, X3DAudio, XAudio2Library};
use crate::{AudioEngine, Positional, SoundEmitter, SoundListener, SourcePcm, Vector3};

pub(crate) struct Voice {
    engine: Arc<AudioEngine>,
    voice: SourceVoice,
    volume: f32,
    matrix: [f32; (SourcePcm::MAX_CHANNELS * XAudio2Library::MAX_AUDIO_CHANNELS) as usize],
    channels: i32,
}

impl Voice {
    pub fn new(engine: Arc<AudioEngine>, voice: SourceVoice, channels: i32) -> Voice {
        Voice {
            engine,
            voice,
            volume: 0.0,
            matrix: [0.0; (SourcePcm::MAX_CHANNELS * XAudio2Library::MAX_AUDIO_CHANNELS) as usize],
            channels,
        }
    }

    pub fn submit(
        &mut self,
        samples: &Arc<[u8]>,
        bytes: i32,
        end_of_stream: bool,
        play_begin: u32,
        loop_length: u32,
        loop_count: u32,
    ) -> bool {
        bytes >= 0
            && self.voice.submit_source_buffer(
                samples,
                bytes as u32,
                if end_of_stream {
                    XAudio2Library::END_OF_STREAM
                } else {
                    0
                },
                play_begin,
                loop_length,
                loop_count.min(XAudio2Library::LOOP_INFINITE),
            ) >= 0
    }

    pub fn start(&self) {
        self.voice.start();
    }

    pub fn stop(&self) {
        self.voice.stop();
    }

    pub fn flush(&self) {
        self.voice.flush_source_buffers();
    }

    pub fn buffers_queued(&self) -> i32 {
        self.voice
            .get_state(XAudio2Library::VOICE_NO_SAMPLES_PLAYED)
            .buffers_queued as i32
    }

    pub fn samples_played(&self) -> u64 {
        self.voice.get_state(0).samples_played
    }

    pub fn set_volume(&mut self, decibels: f32) {
        if decibels == self.volume {
            return;
        }
        self.volume = decibels;
        self.voice
            .set_volume(Positional::decibels_to_amplitude(decibels));
    }

    pub fn set_frequency_ratio(&self, ratio: f32) {
        self.voice.set_frequency_ratio(if ratio.is_finite() {
            ratio.clamp(
                XAudio2Library::MIN_FREQUENCY_RATIO,
                XAudio2Library::MAX_FREQUENCY_RATIO,
            )
        } else {
            1.0
        });
    }

    pub fn set_pan(&mut self, mut decibels: f32) {
        let sources = self.channels as usize;
        let destinations = self.engine.output_channels() as usize;
        decibels = if destinations > 1 {
            decibels.clamp(-Positional::MAX_PAN_DECIBELS, Positional::MAX_PAN_DECIBELS)
        } else {
            0.0
        };
        let left_gain = if decibels > 0.0 {
            Positional::decibels_to_amplitude(-decibels)
        } else {
            1.0
        };
        let right_gain = if decibels < 0.0 {
            Positional::decibels_to_amplitude(decibels)
        } else {
            1.0
        };

        self.matrix[..sources * destinations].fill(0.0);
        let right_destination = if destinations > 1 { 1 } else { 0 };
        self.matrix[0] = left_gain;
        self.matrix[right_destination * sources + (sources - 1)] = right_gain;
        self.set_matrices(0.0);
    }

    pub fn apply_3d(
        &mut self,
        listener: &SoundListener,
        emitter: &SoundEmitter,
        frequency_ratio: f32,
        reverb: bool,
    ) {
        let mut x3d_listener = Listener {
            orient_front: listener.front,
            orient_top: listener.top,
            position: listener.position,
            velocity: listener.velocity,
        };
        Positional::orthonormalize(&mut x3d_listener.orient_front, &mut x3d_listener.orient_top);

        let x3d_emitter = EmitterSettings {
            channel_count: self.channels as u32,
            position: emitter.position,
            velocity: emitter.velocity,
            curve_distance_scaler: if emitter.max_distance > 0.0 {
                emitter.max_distance
            } else {
                1.0
            },
            doppler_scaler: listener
                .doppler_factor
                .clamp(0.0, Positional::MAX_DOPPLER_FACTOR),
        };

        let sources = self.channels as usize;
        let destinations = self.engine.output_channels() as usize;
        let mut flags = X3DAudio::CALCULATE_MATRIX | X3DAudio::CALCULATE_DOPPLER;
        if self.engine.reverb_return().is_some() {
            flags |= X3DAudio::CALCULATE_REVERB;
        }
        let DspOutput {
            doppler_factor,
            reverb_level,
        } = X3DAudio::calculate(
            self.engine.x3d_instance(),
            &x3d_listener,
            &x3d_emitter,
            flags,
            &mut self.matrix,
            destinations as u32,
        );

        let offset = x3d_emitter.position - x3d_listener.position;
        let distance = Vector3::dot(offset, offset).sqrt();
        let right = Vector3::cross(x3d_listener.orient_top, x3d_listener.orient_front);
        let sine_toward_right = if distance > 0.0 {
            (Vector3::dot(offset, right) / distance).clamp(-1.0, 1.0)
        } else {
            0.0
        };

        let level = Positional::THREE_D_LEVEL
            * Positional::distance_gain(
                distance,
                emitter,
                listener
                    .rolloff_factor
                    .clamp(0.0, Positional::MAX_ROLLOFF_FACTOR),
            )
            * Positional::cone_gain(offset, distance, emitter);

        if destinations == 2 {
            let (left_gain, right_gain) = Positional::stereo_gains(sine_toward_right);
            for source in 0..sources {
                self.matrix[source] = level * left_gain / sources as f32;
                self.matrix[sources + source] = level * right_gain / sources as f32;
            }
        } else {
            for source in 0..sources {
                let mut power = 0.0f32;
                for destination in 0..destinations {
                    let coefficient = self.matrix[destination * sources + source];
                    power += coefficient * coefficient;
                }
                let scale = if power > 0.0 {
                    level / (power.sqrt() * sources as f32)
                } else {
                    0.0
                };
                for destination in 0..destinations {
                    self.matrix[destination * sources + source] *= scale;
                }
            }
        }

        self.set_frequency_ratio(frequency_ratio * doppler_factor);
        self.set_matrices(if reverb { reverb_level } else { 0.0 });
    }

    pub fn dispose(&mut self) {
        self.voice.stop();
        self.voice.flush_source_buffers();
        self.voice.destroy_voice();
    }

    fn set_matrices(&self, reverb_send: f32) {
        let sources = self.channels as u32;
        self.voice.set_output_matrix(
            self.engine.master(),
            sources,
            self.engine.output_channels() as u32,
            &self.matrix,
        );
        if let Some(reverb) = self.engine.reverb_return() {
            let level = reverb_send.clamp(0.0, 1.0);
            self.voice
                .set_output_matrix(reverb, sources, 1, &[level, level]);
        }
    }
}

impl Drop for Voice {
    fn drop(&mut self) {
        self.voice.destroy_voice();
    }
}
