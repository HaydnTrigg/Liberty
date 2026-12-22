use crate::client_main::ClientMain;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::FrameTiming;
use crate::common::PlayOptions;
use crate::common::Sound;
use crate::interface::InterfaceSoundId;
use liberty_game::common::IdString;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static INTERFACE_SOUND_SOUNDS: RefCell<Vec<Option<Rc<dyn ArchetypeClientSoundArchetype>>>> = RefCell::new(vec![None; InterfaceSound::COUNT as usize]);
}

const SOUND_NAMES: [&str; InterfaceSound::COUNT as usize] = [
    "ui_select_item",
    "ui_item_select",
    "ui_window_open",
    "ui_open_infocard",
    "ui_filter_select",
    "ui_nav_map_expand",
    "hud_zoom_in",
    "hud_zoom_out",
    "ui_nav_map_fade",
    "ui_nav_map_submenu",
    "hud_waypoint",
    "ui_typing_characters",
    "ui_nn_expansioncontraction",
    "ui_begin_scan",
    "ui_end_scan",
    "ui_new_story_star",
    "ui_load_cargo",
    "ui_equip_detach",
    "ui_equip_mount01",
    "ui_equip_mount02",
    "ui_equip_mount03",
    "ui_equip_mount04",
    "ui_equip_mount05",
    "hud_weapon_select",
    "hud_subtarget",
    "ui_incoming_missile",
    "ui_execute_transaction",
    "ui_motion_swish",
    "ui_toggle_mouse_flight",
    "ui_rollover",
    "ui_voice_test",
    "ui_effects_test",
    "ui_music_test",
    "ui_interface_test",
    "ui_ambiance_test",
    "ui_target_change",
    "ui_target_expand_brackets",
    "ui_buy_commodity",
    "ui_receive_money",
    "ui_gain_level",
    "ui_use_nanobots_success",
    "ui_use_shield_battery_success",
    "ui_use_nanobots_failure",
    "ui_use_shield_battery_failure",
    "hud_comm_window",
];

pub struct InterfaceSound;

impl InterfaceSound {
    pub fn with_sounds<R>(
        f: impl FnOnce(&RefCell<Vec<Option<Rc<dyn ArchetypeClientSoundArchetype>>>>) -> R,
    ) -> R {
        INTERFACE_SOUND_SOUNDS.with(f)
    }
    pub const COUNT: i32 = 45;
    pub fn get_sound(index: InterfaceSoundId) -> Option<Rc<dyn ArchetypeClientSoundArchetype>> {
        let slot = index.0 as usize;
        let sound = Self::with_sounds(|sounds| sounds.borrow()[slot].clone());
        if sound.is_some() {
            return sound;
        }
        let found = ArchetypeClientIniSound::find(IdString::new_name(Some(SOUND_NAMES[slot])));
        Self::with_sounds(|sounds| sounds.borrow_mut()[slot] = found.clone());
        if let Some(found) = &found {
            found.add_ref();
        }
        found
    }
    pub fn find(nickname: Option<&str>) -> InterfaceSoundId {
        let index = nickname.and_then(|nickname| {
            SOUND_NAMES
                .iter()
                .position(|name| eq_ignore_case(name, nickname))
        });
        index.map_or(InterfaceSoundId::None, |index| {
            InterfaceSoundId(index as i32)
        })
    }
    pub fn is_playing() -> bool {
        let sounds = Self::with_sounds(|sounds| sounds.borrow().clone());
        sounds
            .iter()
            .any(|sound| sound.is_some() && Sound::count_playing(sound.as_ref()) != 0)
    }
    pub fn play(sound: InterfaceSoundId) {
        Sound::play_once(Self::get_sound(sound).as_ref(), None);
    }
    pub fn play_looped(sound: InterfaceSoundId) {
        let sound = Self::get_sound(sound);
        let options = PlayOptions::new();
        options.r#loop.set(true);
        Sound::play_once(sound.as_ref(), Some(&options));
    }
    pub fn play_or_restart(sound: InterfaceSoundId) {
        Sound::play_or_restart(Self::get_sound(sound).as_ref(), None);
    }
    pub fn play_rollover() {
        if ClientMain::in_intro() || FrameTiming::is_suspended() {
            Sound::play(
                Self::get_sound(InterfaceSoundId::Rollover).as_ref(),
                None,
                false,
            );
        }
    }
    pub fn shutdown() {
        for slot in 0..Self::COUNT as usize {
            let sound = Self::with_sounds(|sounds| sounds.borrow_mut()[slot].take());
            if let Some(sound) = sound {
                sound.release();
            }
        }
    }
    pub fn startup() {
        Self::with_sounds(|sounds| sounds.borrow_mut().fill(None));
    }
    pub fn stop(sound: InterfaceSoundId) {
        let sound = Self::with_sounds(|sounds| sounds.borrow()[sound.0 as usize].clone());
        Sound::stop_all_sound(sound.as_ref());
    }
}
