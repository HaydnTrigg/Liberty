use std::ops::Deref;

use super::XAudio2Voice;
use super::x3d_audio::X3DAudio;

pub(crate) struct MasteringVoice {
    voice: XAudio2Voice,
    channel_mask: u32,
}

impl Deref for MasteringVoice {
    type Target = XAudio2Voice;

    fn deref(&self) -> &XAudio2Voice {
        &self.voice
    }
}

impl MasteringVoice {
    pub(crate) fn new(voice: XAudio2Voice, channels: u32) -> MasteringVoice {
        let channel_mask = match channels {
            1 => X3DAudio::SPEAKER_FRONT_CENTER,
            2 => X3DAudio::SPEAKER_FRONT_LEFT | X3DAudio::SPEAKER_FRONT_RIGHT,
            3 => {
                X3DAudio::SPEAKER_FRONT_LEFT
                    | X3DAudio::SPEAKER_FRONT_RIGHT
                    | X3DAudio::SPEAKER_LOW_FREQUENCY
            }
            4 => {
                X3DAudio::SPEAKER_FRONT_LEFT
                    | X3DAudio::SPEAKER_FRONT_RIGHT
                    | X3DAudio::SPEAKER_BACK_LEFT
                    | X3DAudio::SPEAKER_BACK_RIGHT
            }
            5 => {
                X3DAudio::SPEAKER_FRONT_LEFT
                    | X3DAudio::SPEAKER_FRONT_RIGHT
                    | X3DAudio::SPEAKER_LOW_FREQUENCY
                    | X3DAudio::SPEAKER_BACK_LEFT
                    | X3DAudio::SPEAKER_BACK_RIGHT
            }
            6 => {
                X3DAudio::SPEAKER_FRONT_LEFT
                    | X3DAudio::SPEAKER_FRONT_RIGHT
                    | X3DAudio::SPEAKER_FRONT_CENTER
                    | X3DAudio::SPEAKER_LOW_FREQUENCY
                    | X3DAudio::SPEAKER_BACK_LEFT
                    | X3DAudio::SPEAKER_BACK_RIGHT
            }
            8 => {
                X3DAudio::SPEAKER_FRONT_LEFT
                    | X3DAudio::SPEAKER_FRONT_RIGHT
                    | X3DAudio::SPEAKER_FRONT_CENTER
                    | X3DAudio::SPEAKER_LOW_FREQUENCY
                    | X3DAudio::SPEAKER_BACK_LEFT
                    | X3DAudio::SPEAKER_BACK_RIGHT
                    | X3DAudio::SPEAKER_SIDE_LEFT
                    | X3DAudio::SPEAKER_SIDE_RIGHT
            }
            _ => 0,
        };
        MasteringVoice {
            voice,
            channel_mask,
        }
    }

    pub fn get_channel_mask(&self) -> u32 {
        self.channel_mask
    }
}
