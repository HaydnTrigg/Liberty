use crate::common::ClientId;
use crate::server::ServerModule;

pub struct ClientAudio;

impl ClientAudio {
    pub fn set_music(client: ClientId, music: ClientAudioMusicSet) {
        ServerModule::current()
            .client()
            .send_set_music(client, music);
    }
    pub fn cancel_music(client: ClientId) {
        ServerModule::current().client().send_cancel_music(client);
    }
    pub fn play_sound_effect(client: ClientId, sound: u32) {
        ServerModule::current()
            .client()
            .send_play_sound_effect(client, sound);
    }
}

#[derive(Clone, Copy, Default)]
pub struct ClientAudioMusicSet {
    pub space_music: u32,
    pub danger_music: u32,
    pub battle_music: u32,
    pub override_music: u32,
    pub play_once: bool,
    pub cross_fade_duration: f32,
}

impl ClientAudioMusicSet {
    pub fn new() -> Self {
        Self {
            space_music: 0,
            danger_music: 0,
            battle_music: 0,
            override_music: 0,
            play_once: false,
            cross_fade_duration: -1.0,
        }
    }
}
