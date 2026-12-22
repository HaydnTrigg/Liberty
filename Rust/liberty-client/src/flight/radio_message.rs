use crate::flight::Space;
use liberty_game::common::Costume;
use liberty_game::common::ObjectId;
use liberty_game::common::StringId;
use liberty_game::server::CommResult;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RadioMessage {
    pub this: Weak<Self>,
    pub sender: Cell<ObjectId>,
    pub receiver: Cell<ObjectId>,
    pub costume: RefCell<Costume>,
    pub voice: Cell<u32>,
    pub name: Cell<StringId>,
    pub lines: RefCell<Vec<u32>>,
    pub line_count: Cell<i32>,
    pub r#type: Cell<StringId>,
    pub volume: Cell<f32>,
    pub radio_silence: Cell<f32>,
    pub result: Cell<CommResult>,
}

impl RadioMessage {
    pub const MAX_LINES: i32 = 16;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            lines: RefCell::new(vec![0; Self::MAX_LINES as usize]),
            line_count: Cell::new(1),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<RadioMessage>) {
        self.sender.set(other.sender.get());
        self.receiver.set(other.receiver.get());
        let costume = other.costume.borrow().clone();
        *self.costume.borrow_mut() = costume;
        self.voice.set(other.voice.get());
        self.name.set(other.name.get());
        let lines = other.lines.borrow().clone();
        *self.lines.borrow_mut() = lines;
        self.line_count.set(other.line_count.get());
        self.r#type.set(other.r#type.get());
        self.volume.set(other.volume.get());
        self.radio_silence.set(other.radio_silence.get());
        self.result.set(other.result.get());
    }
    pub fn from_player(&self) -> bool {
        Space::get_player().is_some_and(|player| player.get_id() == self.sender.get())
    }
    pub fn to_player(&self) -> bool {
        Space::get_player().is_some_and(|player| player.get_id() == self.receiver.get())
    }
}
