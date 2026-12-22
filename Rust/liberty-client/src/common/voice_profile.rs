use crate::common::ArchetypeClientSoundArchetype;
use crate::common::ArchetypeClientVoiceArchetype;
use crate::common::ArchetypeClientVoiceArchetypeBase;
use crate::common::VoiceMessage;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::utf::UtfArchive;
use liberty_game::common::CacheString;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::IdString;
use liberty_game::common::NicknameId;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static VOICE_PROFILE_VOICES: RefCell<BTreeMap<u32, Rc<VoiceProfile>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct VoiceProfile {
    pub this: Weak<Self>,
    pub base: ArchetypeClientVoiceArchetypeBase,
    pub nickname: Cell<IdString>,
    pub name: RefCell<CacheString>,
    pub lines: RefCell<BTreeMap<u32, Rc<VoiceMessage>>>,
    pub scripts: RefCell<Vec<String>>,
    pub utf_path: RefCell<String>,
    pub files: RefCell<BTreeMap<u32, String>>,
}

impl VoiceProfile {
    pub fn with_voices<R>(f: impl FnOnce(&RefCell<BTreeMap<u32, Rc<VoiceProfile>>>) -> R) -> R {
        VOICE_PROFILE_VOICES.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientVoiceArchetypeBase::new(),
            nickname: Cell::new(Default::default()),
            name: RefCell::new(Default::default()),
            lines: RefCell::new(Default::default()),
            scripts: RefCell::new(Default::default()),
            utf_path: RefCell::new("".to_string()),
            files: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, id: u32, line: &Rc<VoiceMessage>) {
        if !self.lines.borrow().contains_key(&id) {
            let copy = VoiceMessage::new(line.voice.borrow().clone());
            copy.copy_from(line);
            self.lines.borrow_mut().insert(id, copy);
        }
    }
    pub fn find_utf(&self) {
        let folder = DataFolder::path("audio");
        let path = FileSystem::join(&folder, &(self.name.borrow().value.clone() + ".utf"));
        if FileSystem::exists(&path) {
            *self.utf_path.borrow_mut() = path;
        }
    }
    pub fn find(id: u32) -> Option<Rc<VoiceProfile>> {
        Self::with_voices(|voices| voices.borrow().get(&id).cloned())
    }
    pub fn load_file(file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }

        let mut voice: Option<Rc<VoiceProfile>> = None;
        while ini.read_header() {
            if ini.is_header("Voice") {
                let profile = VoiceProfile::new();
                let mut extend = String::new();
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        let value = ini.value();
                        profile.nickname.set(IdString {
                            id: NicknameId::create(Some(&value)),
                        });
                        *profile.name.borrow_mut() = CacheString::new_text(Some(&value));
                    } else if ini.is_value("extend") {
                        extend = ini.value();
                    } else if ini.is_value("script") {
                        profile.scripts.borrow_mut().push(ini.value());
                    } else {
                        let value_name = ini.name().to_string();
                        let profile_name = profile.get_name();
                        Log::warning(&format!(
                            "Voice ({}) has invalid parameter {}",
                            profile_name, value_name
                        ));
                    }
                }

                voice = if extend.is_empty() {
                    Self::register(&profile)
                } else {
                    Self::find(NicknameId::create(Some(&extend)))
                };
            } else if ini.is_header("Sound") || ini.is_header("VoiceSound") {
                let Some(voice) = &voice else {
                    Log::warning("Voice [Sound] listed outside [Voice] block");
                    continue;
                };

                let line = VoiceMessage::new(voice.clone());
                while ini.read_value() {
                    if ini.is_value("file") {
                        let line_voice = line.voice.borrow().clone();
                        line_voice.set_file(line.base.base.nickname.get().id, ini.value());
                    } else if ini.is_value("priority") {
                        line.priority.set(ini.get_int(0) as i8);
                    } else if ini.is_value("attenuation") {
                        line.attenuation.set(ini.get_int(0) as i8);
                    } else if ini.is_value("duration") {
                    } else if ini.is_value("msg") {
                        line.base.base.nickname.set(IdString {
                            id: NicknameId::create(Some(&ini.get_string(0))),
                        });
                    } else {
                        let value_name = ini.name().to_string();
                        let voice_name = voice.get_name();
                        Log::warning(&format!(
                            "Voice ({}) has invalid [Sound] parameter {}",
                            voice_name, value_name
                        ));
                    }
                }

                if line.base.base.nickname.get().is_empty() {
                    Log::error(&format!(
                        "Voice ({}) missing [Sound] msg parameter",
                        voice.get_name()
                    ));
                } else {
                    voice.add(line.base.base.nickname.get().id, &line);
                }
            }
        }
    }
    pub fn shutdown() {
        Self::with_voices(|voices| voices.borrow_mut().clear());
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.voice"));
        let voices: Vec<(u32, Rc<VoiceProfile>)> = Self::with_voices(|voices| {
            voices
                .borrow()
                .iter()
                .map(|(id, voice)| (*id, voice.clone()))
                .collect()
        });
        for (id, voice) in &voices {
            let _scope = CensusScope::new(census.clone(), &format!("voice 0x{:08x}", id));
            census.text(Some("nickname"), Some(&voice.name.borrow().value));

            let utf = voice.utf_path.borrow().clone();
            let slash = utf.rfind('\\');
            census.text(
                Some("utf"),
                Some(match slash {
                    Some(slash) => &utf[slash + 1..],
                    None => &utf,
                }),
            );

            census.integer(Some("script.count"), voice.scripts.borrow().len() as i64);
            for (index, script) in voice.scripts.borrow().iter().enumerate() {
                let key = format!("script[{}]", index);
                census.text(Some(&key), Some(script));
            }

            census.integer(Some("msg.count"), voice.lines.borrow().len() as i64);
            for (line_id, line) in voice.lines.borrow().iter() {
                let _element = CensusScope::new(census.clone(), &format!("msg 0x{:08x}", line_id));
                census.integer(Some("priority"), i64::from(line.priority.get()));
                census.integer(Some("attenuation"), i64::from(line.attenuation.get()));
            }

            census.integer(Some("file.count"), voice.files.borrow().len() as i64);
            for (line_id, file) in voice.files.borrow().iter() {
                let _element = CensusScope::new(census.clone(), &format!("file 0x{:08x}", line_id));
                census.text(Some(""), Some(file));
            }
        }
        let _count_scope = CensusScope::new(census.clone(), "voice");
        census.integer(Some("count"), voices.len() as i64);
    }
    pub fn register(profile: &Rc<VoiceProfile>) -> Option<Rc<VoiceProfile>> {
        let id = profile.nickname.get().id;
        let added = Self::with_voices(|voices| {
            let mut voices = voices.borrow_mut();
            if let std::collections::btree_map::Entry::Vacant(e) = voices.entry(id) {
                e.insert(profile.clone());
                true
            } else {
                false
            }
        });
        if !added {
            return None;
        }

        profile.find_utf();
        Some(profile.clone())
    }
}

impl ArchetypeClientVoiceArchetype for VoiceProfile {
    fn archetype_client_voice_archetype_base(&self) -> &ArchetypeClientVoiceArchetypeBase {
        &self.base
    }
    fn archetype_client_voice_archetype_rc(&self) -> Rc<dyn ArchetypeClientVoiceArchetype> {
        self.rc()
    }
    fn set_file(&self, line_id: u32, file: String) {
        if self.utf_path.borrow().is_empty() {
            self.files.borrow_mut().insert(line_id, file);
        }
    }
    fn get_file(&self, line_id: u32) -> String {
        if self.utf_path.borrow().is_empty() {
            if let Some(file) = self.files.borrow().get(&line_id) {
                return file.clone();
            }
        } else if let Some(line) = self.find_line(line_id) {
            return format!(
                "0x{:X}",
                line.archetype_client_sound_archetype_base()
                    .nickname
                    .get()
                    .id
            );
        }

        String::new()
    }
    fn open(&self) -> Option<UtfArchive> {
        let utf_path = self.utf_path.borrow().clone();
        if !utf_path.is_empty() {
            DataFolder::open_archive(&utf_path)
        } else {
            None
        }
    }
    fn get_name(&self) -> String {
        self.nickname.get().get_string()
    }
    fn find_line(&self, line_id: u32) -> Option<Rc<dyn ArchetypeClientSoundArchetype>> {
        self.lines
            .borrow()
            .get(&line_id)
            .map(|line| line.clone() as Rc<dyn ArchetypeClientSoundArchetype>)
    }
    fn get_scripts(&self) -> Vec<String> {
        self.scripts.borrow().clone()
    }
}
