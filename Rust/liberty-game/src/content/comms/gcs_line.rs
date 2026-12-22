use crate::common::Costume;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::StringId;
use crate::content::ContentModule;
use crate::content::VoiceFlags;
use crate::content::VoiceProperties;
use crate::content::comms::GcsLineParts;
use crate::content::space::VoiceLines;
use crate::content::systems::SystemInfo;
use crate::game_random::GameRandom;
use crate::server::GameApi;
use crate::server::bases::Gameflow;
use crate::server::messages::CommCompleteMessage;
use crate::server::space::CommSpeaker;
use crate::server::space::SpaceObjects;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct GcsLineBase {
    pub sender: Cell<ObjectId>,
    pub receiver: Cell<ObjectId>,
    pub voice: Cell<u32>,
    pub costume_id: Cell<i32>,
    pub lines: RefCell<Vec<u32>>,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub text_id: Cell<StringId>,
    pub sender_name_id: Cell<StringId>,
}

impl GcsLineBase {
    pub const TEXT_BASE: StringId = StringId(19000);
    pub fn new(system: Option<Rc<SystemInfo>>, sender: ObjectId, receiver: ObjectId) -> Self {
        Self {
            sender: Cell::new(sender),
            receiver: Cell::new(receiver),
            voice: Cell::new(Default::default()),
            costume_id: Cell::new(Default::default()),
            lines: RefCell::new(Default::default()),
            system: RefCell::new(system),
            text_id: Cell::new(Default::default()),
            sender_name_id: Cell::new(Default::default()),
        }
    }
    pub fn use_combat_voice(line: &Rc<dyn GcsLine>) -> bool {
        let base = line.gcs_line_base();
        let mut r#type = ObjectType::None;
        let mut voice = base.voice.get();
        SpaceObjects::get_voice_id(base.sender.get(), &mut voice);
        base.voice.set(voice);
        let info = VoiceProperties::find_voice(base.voice.get());
        SpaceObjects::get_type(base.sender.get(), &mut r#type);

        let flags = if r#type.is_ship() {
            VoiceFlags::CombatLevel1
        } else {
            VoiceFlags::CombatDock
        };
        match info {
            Some(info) if info.has(flags) => true,
            _ => {
                base.system.replace(None);
                false
            }
        }
    }
    pub fn draw_single_variant() {
        GameRandom::next_single();
    }
}

pub trait GcsLine: Any {
    fn gcs_line_base(&self) -> &GcsLineBase;
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine>;
    fn destruct(&self) {
        gcs_line_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn required_system(&self) -> Rc<SystemInfo> {
        self.gcs_line_base()
            .system
            .borrow()
            .clone()
            .expect("The comm line has no system.")
    }
    fn can_send(&self) -> bool {
        gcs_line_can_send(self)
    }
    fn send(&self) {
        gcs_line_send(self)
    }
    fn is_done(&self, done: &Rc<CommCompleteMessage>) -> bool {
        gcs_line_is_done(self, done)
    }
    fn get_length(&self) -> f32 {
        gcs_line_get_length(self)
    }
    fn add_line(&self, name: &str) {
        let id = GameApi::get_nickname_id(Some(name));
        self.gcs_line_base().lines.borrow_mut().push(id);
    }
}

pub fn gcs_line_destruct<This: GcsLine + ?Sized>(_this: &This) {}

pub fn gcs_line_can_send<This: GcsLine + ?Sized>(this: &This) -> bool {
    let base = this.gcs_line_base();
    if base.text_id.get() == StringId::None {
        return false;
    }
    let system = base.system.borrow().clone();
    match system {
        Some(system) => {
            system.find_object(base.sender.get()).is_some() && !base.lines.borrow().is_empty()
        }
        None => false,
    }
}

pub fn gcs_line_send<This: GcsLine + ?Sized>(this: &This) {
    let base = this.gcs_line_base();
    let ids = base.lines.borrow().clone();

    let mut appearance = None;
    if base.costume_id.get() != 0 {
        let mut buffer = Costume::new();
        Gameflow::get_costume_by_id(base.costume_id.get(), &mut buffer);
        appearance = Some(buffer);
    }
    VoiceLines::send_npc_comm(
        base.sender.get(),
        base.receiver.get(),
        &ids,
        CommSpeaker {
            voice: base.voice.get(),
            costume: appearance,
            name: base.sender_name_id.get(),
        },
        base.text_id.get(),
        0.5,
        true,
    );

    if !GameApi::single_player() {
        let time = this.get_length() + GcsLineParts::RECORD_EXTRA_TIME;
        let line = last_line(base);
        let id = this.required_system().get_id();
        ContentModule::current().gcs_manager.add_record(
            id,
            base.sender.get(),
            base.receiver.get(),
            line,
            time,
        );
    }
}

pub fn gcs_line_is_done<This: GcsLine + ?Sized>(
    this: &This,
    done: &Rc<CommCompleteMessage>,
) -> bool {
    let base = this.gcs_line_base();
    this.required_system().get_id() == done.system.get()
        && base.receiver.get() == done.receiver.get()
        && base.sender.get() == done.sender.get()
        && last_line(base) == done.line.get()
}

pub fn gcs_line_get_length<This: GcsLine + ?Sized>(this: &This) -> f32 {
    let base = this.gcs_line_base();
    let mut id = base.voice.get();
    if id == 0 {
        SpaceObjects::get_voice_id(base.sender.get(), &mut id);
    }

    let mut length = 0.0f32;
    let lines = base.lines.borrow().clone();
    for line in lines {
        let part = VoiceLines::get_length(id, line);
        if part == -1.0 {
            return GcsLineParts::DEFAULT_LINE_LENGTH;
        }
        length += part;
    }
    length
}

fn last_line(base: &GcsLineBase) -> u32 {
    *base.lines.borrow().last().expect(
        "Index was out of range. Must be non-negative and less than the size of the collection.",
    )
}
