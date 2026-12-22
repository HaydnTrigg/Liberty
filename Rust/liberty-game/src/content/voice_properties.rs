use crate::content::ContentModule;
use crate::content::VoiceFlags;
use crate::content::VoiceInfo;
use crate::server::GameApi;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static VOICE_PROPERTIES_ROLES: RefCell<Vec<Rc<VoicePropertiesVoiceRole>>> = RefCell::new(VoiceProperties::initial_roles());
}

pub struct VoiceProperties;

impl VoiceProperties {
    fn with_roles<R>(f: impl FnOnce(&RefCell<Vec<Rc<VoicePropertiesVoiceRole>>>) -> R) -> R {
        VOICE_PROPERTIES_ROLES.with(f)
    }
    fn initial_roles() -> Vec<Rc<VoicePropertiesVoiceRole>> {
        vec![
            VoicePropertiesVoiceRole::new_role("combat_lev_1", VoiceFlags::CombatLevel1),
            VoicePropertiesVoiceRole::new_role("combat_lev_2", VoiceFlags::CombatLevel2),
            VoicePropertiesVoiceRole::new_role("combat_lev_3", VoiceFlags::CombatLevel3),
            VoicePropertiesVoiceRole::new_role("scan", VoiceFlags::Scan),
            VoicePropertiesVoiceRole::new_role("hail_hailee", VoiceFlags::HailHailee),
            VoicePropertiesVoiceRole::new_role("hail_dock", VoiceFlags::HailDock),
            VoicePropertiesVoiceRole::new_role("dockrequest_dock", VoiceFlags::DockRequestDock),
            VoicePropertiesVoiceRole::new_role("dockrequest_docker", VoiceFlags::DockRequestDocker),
            VoicePropertiesVoiceRole::new_role("behavior", VoiceFlags::Behavior),
            VoicePropertiesVoiceRole::new_role("misc_chatter", VoiceFlags::MiscChatter),
            VoicePropertiesVoiceRole::new_role("fidget", VoiceFlags::Fidget),
            VoicePropertiesVoiceRole::new_role("combat_dock", VoiceFlags::CombatDock),
            VoicePropertiesVoiceRole::new_role(
                "random_mission_ship",
                VoiceFlags::RandomMissionShip,
            ),
            VoicePropertiesVoiceRole::new_role("mission_commission", VoiceFlags::MissionCommission),
        ]
    }
    pub fn load(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("mVoiceProp") {
                continue;
            }
            let mut info: Option<Rc<VoiceInfo>> = None;
            let mut has_entry = false;
            while ini.read_value() {
                if ini.is_value("voice") {
                    let mut voice: u32 = 0;
                    GameApi::get_voice_id(&mut voice, Some(&ini.value()));
                    let found = Self::find_voice(voice);
                    let current = match found {
                        None => VoiceInfo::new(),
                        Some(found) => {
                            has_entry = true;
                            found
                        }
                    };
                    current.voice.set(voice);
                    info = Some(current);
                    continue;
                }
                let Some(info) = &info else {
                    continue;
                };
                if ini.is_value("gender") {
                    let gender = ini.value();
                    if eq_ignore_case(&gender, "male") {
                        info.flags.set(info.flags.get() | VoiceFlags::Male);
                    } else if eq_ignore_case(&gender, "female") {
                        info.flags.set(info.flags.get() | VoiceFlags::Female);
                    }
                } else if ini.is_value("supports_roles") {
                    let mut value_index: u32 = 0;
                    while !ini.is_empty(value_index) {
                        let role = ini.get_string(value_index);
                        let flags = Self::with_roles(|roles| {
                            roles
                                .borrow()
                                .iter()
                                .find(|entry| entry.name.as_deref() == Some(role.as_str()))
                                .map(|entry| entry.flags)
                        });
                        if let Some(flags) = flags {
                            info.flags.set(info.flags.get() | flags);
                        }
                        value_index += 1;
                    }
                } else if ini.is_value("permutation_count") {
                    let line = GameApi::get_nickname_id(Some(&ini.get_string(0)));
                    let count = ini.get_int(1) as u32;
                    info.lines.borrow_mut().entry(line).or_insert(count);
                }
            }
            if let Some(info) = info
                && !has_entry
            {
                ContentModule::current().voices.borrow_mut().push(info);
            }
        }
    }
    pub fn find_voice(voice: u32) -> Option<Rc<VoiceInfo>> {
        ContentModule::current()
            .voices
            .borrow()
            .iter()
            .find(|info| info.voice.get() == voice)
            .cloned()
    }
    pub fn census() -> Vec<Rc<VoiceInfo>> {
        ContentModule::current().voices.borrow().clone()
    }
}

#[derive(Default)]
pub struct VoicePropertiesVoiceRole {
    pub this: Weak<Self>,
    pub name: Option<String>,
    pub flags: VoiceFlags,
}

impl VoicePropertiesVoiceRole {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: Default::default(),
            flags: Default::default(),
        })
    }
    fn new_role(name: &str, flags: VoiceFlags) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: Some(name.to_string()),
            flags,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> Option<String> {
        self.name.clone()
    }
    pub fn flags(&self) -> VoiceFlags {
        self.flags
    }
}
