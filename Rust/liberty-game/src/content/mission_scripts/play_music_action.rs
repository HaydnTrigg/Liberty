use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::ClientAudio;
use crate::server::ClientAudioMusicSet;
use crate::server::GameApi;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayMusicAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub music: Cell<ClientAudioMusicSet>,
    pub cancel: Cell<bool>,
}

impl PlayMusicAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            music: Cell::new(ClientAudioMusicSet::new()),
            cancel: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for PlayMusicAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        if ini.is_empty(0) || eq_ignore_case(&ini.get_string(0), "no_params") {
            self.cancel.set(true);
            return;
        }
        let mut music = self.music.get();
        for value_index in 0..4u32 {
            if !ini.is_empty(value_index) && !eq_ignore_case(&ini.get_string(value_index), "none") {
                let track = GameApi::get_nickname_id(Some(&ini.get_string(value_index)));
                match value_index {
                    0 => music.space_music = track,
                    1 => music.danger_music = track,
                    2 => music.battle_music = track,
                    _ => music.override_music = track,
                }
            }
        }
        if !ini.is_empty(4) && !eq_ignore_case(&ini.get_string(4), "none") {
            music.cross_fade_duration = ini.get_float(4);
        }
        if !ini.is_empty(5) && !eq_ignore_case(&ini.get_string(5), "none") {
            music.play_once = ini.get_bool(5);
        }
        self.music.set(music);
    }
    fn execute(&self) {
        let client = self.base.mission().mission_base().owner_client.get();
        if self.cancel.get() {
            ClientAudio::cancel_music(client);
        } else {
            ClientAudio::set_music(client, self.music.get());
        }
    }
}
