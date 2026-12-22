use crate::common::ArchetypeClientVoiceArchetype;
use crate::common::Letterbox;
use crate::common::PlayOptions;
use crate::common::Sound;
use crate::common::SoundClass;
use crate::common::SoundSource;
use crate::common::VoiceProfile;
use crate::flight::CurrentSystem;
use crate::flight::Space;
use crate::screens::current;
use liberty_game::common::NicknameId;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static MESSAGING_VOICE_ID: Cell<u32> = Cell::new(Default::default());
    static MESSAGING_MESSAGES: RefCell<Option<Vec<Rc<MessagingMessage>>>> = RefCell::new(Default::default());
    static MESSAGING_VOICE: RefCell<Option<Rc<VoiceProfile>>> = RefCell::new(Default::default());
}

pub struct Messaging;

impl Messaging {
    pub fn voice_id() -> u32 {
        MESSAGING_VOICE_ID.with(Cell::get)
    }
    pub fn set_voice_id(value: u32) {
        MESSAGING_VOICE_ID.with(|cell| cell.set(value));
    }
    pub fn with_static_messages<R>(
        f: impl FnOnce(&RefCell<Option<Vec<Rc<MessagingMessage>>>>) -> R,
    ) -> R {
        MESSAGING_MESSAGES.with(f)
    }
    pub const MESSAGE_QUEUE_LIMIT: i32 = 4;
    pub fn with_voice<R>(f: impl FnOnce(&RefCell<Option<Rc<VoiceProfile>>>) -> R) -> R {
        MESSAGING_VOICE.with(f)
    }
    pub fn say(line: u32) {
        Self::enqueue(line);
    }
    pub fn say_by_name(line: Option<&str>) {
        Self::enqueue(NicknameId::create(line));
    }
    pub fn initialize() {
        Self::set_voice_id(NicknameId::create(Some("NNVoice")));
        let voice = VoiceProfile::find(Self::voice_id());
        Self::with_voice(|cell| *cell.borrow_mut() = voice);
    }
    pub fn update() {
        let messages = Self::messages();
        let Some(first) = messages.first() else {
            return;
        };
        if first.playing() {
            return;
        }
        first.delete();
        Self::with_static_messages(|cell| {
            cell.borrow_mut()
                .as_mut()
                .map(|messages| messages.remove(0))
        });
        if let Some(next) = messages.get(1) {
            next.play();
        }
    }
    pub fn enqueue(line: u32) {
        let messages = Self::messages();
        let count = messages.len();
        if count >= Self::MESSAGE_QUEUE_LIMIT as usize {
            Log::warning("NN Message inbox overflow!");
            return;
        }
        if messages.iter().any(|message| message.line == line) {
            return;
        }
        let message = MessagingMessage::new(line);
        Self::with_static_messages(|cell| {
            cell.borrow_mut()
                .get_or_insert_default()
                .push(message.clone())
        });
        if count == 0 {
            message.play();
        }
    }
    pub fn messages() -> Vec<Rc<MessagingMessage>> {
        Self::with_static_messages(|cell| cell.borrow_mut().get_or_insert_default().clone())
    }
}

#[derive(Default)]
pub struct MessagingMessage {
    pub this: Weak<Self>,
    pub line: u32,
    pub sound_source: RefCell<Option<Rc<dyn SoundSource>>>,
}

impl MessagingMessage {
    pub fn new(line: u32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            line,
            sound_source: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.stop();
    }
    pub fn stop(&self) {
        if let Some(source) = current(&self.sound_source) {
            source.stop();
            source.release();
            *self.sound_source.borrow_mut() = None;
        }
    }
    pub fn play(&self) {
        let Some(voice) = Messaging::with_voice(current) else {
            return;
        };
        if Letterbox::is_on() {
            return;
        }
        if Space::get_player().is_some()
            && !CurrentSystem::is_voice_line_preloaded(Messaging::voice_id(), self.line)
        {
            CurrentSystem::preload_voice_line(Messaging::voice_id(), self.line);
        }
        if let Some(sound) = voice.find_line(self.line) {
            let mut source = current(&self.sound_source);
            Sound::play_once_instance(Some(&sound), Some(&PlayOptions::new()), &mut source);
            *self.sound_source.borrow_mut() = source.clone();
            if let Some(source) = source {
                source
                    .sound_source_base()
                    .r#type
                    .set(SoundClass::DuckedVoice);
            }
        }
    }
    pub fn playing(&self) -> bool {
        current(&self.sound_source).is_some_and(|source| !source.is_finished())
    }
}
