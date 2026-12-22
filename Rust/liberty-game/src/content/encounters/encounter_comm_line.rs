use crate::content::comms::GcsCopyableLine;
use crate::content::comms::GcsCopyableLineBase;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsPlayerLine;
use crate::content::comms::GcsPlayerLineBase;
use crate::content::encounters::EncounterCommReceiver;
use crate::server::messages::CommCompleteMessage;
use crate::server::space::SpaceObjects;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterCommLine {
    pub this: Weak<Self>,
    pub base: GcsPlayerLineBase,
    pub speaker: Cell<EncounterCommReceiver>,
    pub audience: Cell<EncounterCommReceiver>,
    pub line: RefCell<String>,
    pub ready: Cell<bool>,
}

impl EncounterCommLine {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsPlayerLineBase::new(None),
            speaker: Cell::new(EncounterCommReceiver::default()),
            audience: Cell::new(EncounterCommReceiver::default()),
            line: RefCell::new(String::new()),
            ready: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_voice(&self) -> u32 {
        let line = self.gcs_line_base();
        if line.voice.get() == 0 {
            let mut voice = line.voice.get();
            SpaceObjects::get_voice_id(line.sender.get(), &mut voice);
            line.voice.set(voice);
        }
        line.voice.get()
    }
    pub fn clone_default(&self) -> Rc<EncounterCommLine> {
        let copy = EncounterCommLine::new();
        copy.copy_from_encounter_comm_line(&self.rc());
        copy
    }
    pub fn copy_from_encounter_comm_line(&self, other: &Rc<EncounterCommLine>) {
        let line: Rc<dyn GcsPlayerLine> = other.clone();
        GcsPlayerLine::copy_from(self, &line);
        self.speaker.set(other.speaker.get());
        self.audience.set(other.audience.get());
        let text = other.line.borrow().clone();
        *self.line.borrow_mut() = text;
        self.ready.set(other.ready.get());
    }
}

impl GcsLine for EncounterCommLine {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base.base.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
    fn can_send(&self) -> bool {
        crate::content::comms::gcs_player_line_can_send(self) && self.ready.get()
    }
    fn send(&self) {
        crate::content::comms::gcs_player_line_send(self)
    }
    fn is_done(&self, done: &Rc<CommCompleteMessage>) -> bool {
        crate::content::comms::gcs_player_line_is_done(self, done)
    }
}

impl GcsCopyableLine for EncounterCommLine {
    fn gcs_copyable_line_base(&self) -> &GcsCopyableLineBase {
        &self.base.base
    }
    fn gcs_copyable_line_rc(&self) -> Rc<dyn GcsCopyableLine> {
        self.rc()
    }
    fn clone_line(&self) -> Rc<dyn GcsCopyableLine> {
        self.clone_default()
    }
}

impl GcsPlayerLine for EncounterCommLine {
    fn gcs_player_line_base(&self) -> &GcsPlayerLineBase {
        &self.base
    }
    fn gcs_player_line_rc(&self) -> Rc<dyn GcsPlayerLine> {
        self.rc()
    }
}
