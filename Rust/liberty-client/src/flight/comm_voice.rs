use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientVoiceArchetype;
use crate::common::EngineCameraBase;
use crate::common::PlayOptions;
use crate::common::ResourceStrings;
use crate::common::Sound;
use crate::common::SoundClass;
use crate::common::SoundSource;
use crate::common::VoiceProfile;
use crate::flight::CommLine;
use crate::flight::HudReceiver;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::RadioMessage;
use crate::flight::Space;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use liberty_game::common::BaseWatcher;
use liberty_game::common::IdString;
use liberty_game::common::ObjectId;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::SimpleObject;
use liberty_game::common::StringId;
use liberty_game::common::Watcher;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct CommVoiceBase {
    pub sender_object: Rc<Watcher<Rc<dyn SimpleObject>>>,
    pub waits_for_sender: Cell<bool>,
    pub static_source: RefCell<Option<Rc<dyn SoundSource>>>,
    pub silent_time_left: Cell<f32>,
    pub holds_ducking: Cell<bool>,
    pub volume: Cell<f32>,
    pub ducking_level: Cell<f32>,
    pub panned: Cell<bool>,
    pub lines: RefCell<Vec<Rc<CommLine>>>,
    pub current_line_index: Cell<i32>,
}

impl CommVoiceBase {
    pub fn new() -> Self {
        Self {
            sender_object: Watcher::new(None),
            waits_for_sender: Cell::new(true),
            static_source: RefCell::new(None),
            silent_time_left: Cell::new(0.0),
            holds_ducking: Cell::new(false),
            volume: Cell::new(0.0),
            ducking_level: Cell::new(0.0),
            panned: Cell::new(true),
            lines: RefCell::new(Vec::new()),
            current_line_index: Cell::new(0),
        }
    }
    pub fn release_source(source: &mut Option<Rc<dyn SoundSource>>) {
        if let Some(released) = source.take() {
            released.stop();
            released.release();
        }
    }
}

impl Default for CommVoiceBase {
    fn default() -> Self {
        Self::new()
    }
}

#[derive(Clone, Copy)]
pub struct CommPlayback {
    pub sender: ObjectId,
    pub receiver: ObjectId,
    pub last_line: u32,
}

pub trait CommVoice: Any {
    fn comm_voice_base(&self) -> &CommVoiceBase;
    fn comm_voice_rc(&self) -> Rc<dyn CommVoice>;
    fn delete(&self) {
        comm_voice_delete(self)
    }
    fn sender_lost(&self) -> bool {
        let base = self.comm_voice_base();
        base.waits_for_sender.get() && base.sender_object.get().is_none()
    }
    fn reset(&self) {
        let base = self.comm_voice_base();
        base.sender_object.copy_from(None);
        base.waits_for_sender.set(true);
        *base.static_source.borrow_mut() = None;
        base.silent_time_left.set(0.0);
        base.holds_ducking.set(false);
        base.volume.set(0.0);
        base.ducking_level.set(0.0);
        base.panned.set(true);
    }
    fn clear_lines(&self) {
        let base = self.comm_voice_base();
        let lines = base.lines.borrow().clone();
        for line in lines {
            let sound = line.sound.borrow().clone();
            if let Some(sound) = sound
                && line.loaded.get()
            {
                sound.release();
                line.loaded.set(false);
            }
            let mut source = line.source.borrow_mut().take();
            CommVoiceBase::release_source(&mut source);
        }
        base.lines.borrow_mut().clear();
    }
    fn stop(&self) {
        let base = self.comm_voice_base();
        let mut static_source = base.static_source.borrow_mut().take();
        CommVoiceBase::release_source(&mut static_source);
        self.clear_lines();
        if base.holds_ducking.get() {
            Sound::duck_end();
            HudReceiver::ducking().release();
            base.holds_ducking.set(false);
        }
        self.reset();
    }
    fn play_line(&self, line: &Rc<CommLine>) {
        let base = self.comm_voice_base();
        let options = PlayOptions::new();
        options
            .volume_decibels
            .set(base.volume.get() + base.ducking_level.get());
        let sound = line.sound.borrow().clone();
        let mut source = line.source.borrow_mut().take();
        let played = Sound::play_instance(sound.as_ref(), Some(&options), &mut source, false);
        *line.source.borrow_mut() = source.clone();
        if let Some(source) = source.filter(|_| played) {
            source.sound_source_base().r#type.set(SoundClass::Voice);
            source.set_volume(base.volume.get() + base.ducking_level.get());
        } else {
            base.silent_time_left.set(3.0);
        }
    }
    fn get_pan(&self, x: f32, y: f32, z: f32) -> f32 {
        let (mut x, mut y) = (x, y);
        let distance = (x * x + y * y).sqrt();
        if distance < (z * (MathConstants::PI / 18.0)).abs() {
            return 0.0;
        }
        if distance as f64 <= 0.1 {
            return 0.0;
        }
        let scale = 1.0 / distance;
        x *= scale;
        y *= scale;
        if y < 0.0 {
            y = -y;
        }
        let range = (Sound::spaceflight_dialogue_pan_range() as f64 * (1.0 / 180.0)) as f32;
        let angle = (-x).atan2(y) * range;
        let sine = -angle.sin();
        let mut cosine = angle.cos();
        let factor = Sound::spaceflight_dialogue_pan_factor();
        let minimum = (factor as f64 * 0.01) as f32;
        if cosine < minimum {
            cosine = minimum;
        }
        factor * sine / cosine
    }
    fn update_voice(&self, delta: f32) {
        let base = self.comm_voice_base();
        if self.sender_lost() || base.lines.borrow().is_empty() {
            self.stop();
            return;
        }

        let line = base.lines.borrow()[base.current_line_index.get() as usize].clone();
        let mut pan = 0.0;
        if !Space::is_script_camera_set() && base.panned.get() {
            let camera = EngineCameraBase::current();
            if let Some(speaker) = base.sender_object.get()
                && let Some(camera) = camera
            {
                let offset = speaker.get_position() - camera.position();
                let orientation = camera.orientation();
                let x = Vector::dot(offset, orientation.get_i());
                let y = -Vector::dot(offset, orientation.get_j());
                let z = Vector::dot(offset, orientation.get_k());
                pan = self.get_pan(x, y, z);
            }
        }
        let source = line.source.borrow().clone();
        if let Some(source) = &source {
            source.set_pan(pan);
            source.set_volume(base.ducking_level.get() + base.volume.get());
        }

        if source.is_some_and(|source| source.is_finished()) {
            base.current_line_index
                .set(base.current_line_index.get() + 1);
            if base.current_line_index.get() == base.lines.borrow().len() as i32 {
                self.stop();
            } else {
                let next = base.lines.borrow()[base.current_line_index.get() as usize].clone();
                self.play_line(&next);
            }
        } else if base.silent_time_left.get() > 0.0 {
            base.silent_time_left
                .set(base.silent_time_left.get() - delta);
            if base.silent_time_left.get() < 0.0 {
                self.stop();
            }
        }
    }
    fn play(
        &self,
        message: &Rc<RadioMessage>,
        play_static: bool,
        duck: bool,
        pan: bool,
    ) -> CommPlayback {
        let base = self.comm_voice_base();
        base.volume.set(message.volume.get());
        base.panned.set(pan);
        let profile = VoiceProfile::find(message.voice.get());
        self.clear_lines();

        let mut order: Vec<i32> = Vec::new();
        let line_count = message.line_count.get();
        if message.r#type.get() != StringId::None {
            let text = ResourceStrings::load(message.r#type.get(), 256);
            if !text.is_empty() {
                let bytes = text.as_bytes();
                let mut cursor = 0;
                while order.len() < RadioMessage::MAX_LINES as usize {
                    while cursor < bytes.len() && matches!(bytes[cursor], b' ' | b'\t' | b',') {
                        cursor += 1;
                    }
                    let start = cursor;
                    while cursor < bytes.len() && bytes[cursor].is_ascii_digit() {
                        cursor += 1;
                    }
                    if cursor == start {
                        break;
                    }
                    order.push(
                        text[start..cursor]
                            .parse()
                            .expect("Value was either too large or too small for an Int32."),
                    );
                }
            } else {
                Log::error(&format!(
                    "Error loading resource string {}",
                    message.r#type.get().0
                ));
            }
        } else {
            if line_count > 1 {
                Log::warning(&format!(
                    "No permutation for comm, playing {line_count} messages in order"
                ));
            }
            order.extend(0..line_count);
        }

        let mut last_line_id = 0;
        for line_index in 0..line_count {
            if line_index >= order.len() as i32 {
                Log::warning(&format!(
                    "Comm message index {line_index} is >= permutation size {}, skipping message part",
                    order.len()
                ));
                continue;
            }
            let index = order[line_index as usize];
            if index < 0 || index >= line_count {
                Log::warning(&format!(
                    "Ignoring comm sequence permutation index {index} which is >= message count {line_count}"
                ));
                continue;
            }
            let id = message.lines.borrow()[index as usize];
            let voice = profile
                .as_ref()
                .expect("The message's voice profile is unknown.");
            let Some(sound) = voice.find_line(id) else {
                Log::warning(&format!(
                    "invalid MSG id ({id}) for voice profile ({})",
                    voice.get_name()
                ));
                continue;
            };
            let line = CommLine::new();
            *line.sound.borrow_mut() = Some(sound);
            base.lines.borrow_mut().push(line);
            last_line_id = id;
        }

        if base.lines.borrow().is_empty() {
            return CommPlayback {
                sender: ObjectId::none(),
                receiver: ObjectId::none(),
                last_line: 0,
            };
        }

        let playback = CommPlayback {
            sender: message.sender.get(),
            receiver: message.receiver.get(),
            last_line: last_line_id,
        };
        if message.sender.get() != ObjectId::none() {
            let speaker = ObjectDatabase::find_by_id(message.sender.get(), ObjectKind::Any)
                .and_then(|object| ReadOnlySpaceObject::get_common_object(&*object))
                .and_then(|object| object.as_equipped_object())
                .map(|object| object as Rc<dyn SimpleObject>);
            base.sender_object.copy_from(speaker.as_ref());
            base.waits_for_sender.set(true);
        } else {
            base.sender_object.copy_from(None);
            base.waits_for_sender.set(false);
        }
        base.silent_time_left.set(0.0);
        base.current_line_index.set(0);
        let first = base.lines.borrow()[0].clone();
        self.play_line(&first);
        if duck {
            Sound::duck_begin();
            HudReceiver::ducking().hold();
            base.holds_ducking.set(true);
        }
        if play_static {
            let sound = ArchetypeClientIniSound::find(IdString::new_name(Some("comm_static_1")));
            let mut source = base.static_source.borrow_mut().take();
            let played = Sound::play_instance(sound.as_ref(), None, &mut source, false);
            *base.static_source.borrow_mut() = source.clone();
            if let Some(source) = source.filter(|_| played) {
                source.sound_source_base().r#type.set(SoundClass::Voice);
            }
        }
        playback
    }
}

pub fn comm_voice_delete<This: CommVoice + ?Sized>(this: &This) {
    this.stop();
    this.comm_voice_base().sender_object.delete();
}
