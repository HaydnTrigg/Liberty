use crate::common::TextBlock;
use crate::common::WString;
use crate::interface::UserCommand;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ToolTipInfo {
    pub this: Weak<Self>,
    pub id: Cell<i32>,
    pub text_id: Cell<StringId>,
    pub text: Rc<WString>,
    pub block: Rc<TextBlock>,
    pub command: Cell<UserCommand>,
    pub position: Cell<Vector>,
    pub offset: Cell<Vector>,
    pub has_position: Cell<bool>,
}

impl ToolTipInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(-1),
            text_id: Cell::new(StringId::None),
            text: WString::new(),
            block: TextBlock::new(),
            command: Cell::new(UserCommand::None),
            position: Cell::new(Vector::default()),
            offset: Cell::new(Vector::default()),
            has_position: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.text_id.set(StringId::None);
        self.id.set(-1);
        self.command.set(UserCommand::None);
        self.text.assign(None, 0);
        self.has_position.set(false);
    }
    pub fn delete(&self) {
        self.block.delete();
        self.text.delete();
    }
    pub fn dispose(&self) {
        self.delete();
    }
}
