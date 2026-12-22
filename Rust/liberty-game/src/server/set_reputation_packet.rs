use crate::common::FormattedText;
use crate::common::ReputationGroupId;
use crate::server::ReputationRelation;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SetReputationPacket {
    pub this: Weak<Self>,
    pub vibe: Cell<i32>,
    pub attitude: Cell<f32>,
    pub affiliation: Cell<ReputationGroupId>,
    pub rank: Cell<u32>,
    pub relations: RefCell<Vec<ReputationRelation>>,
    pub relation_count: Cell<u8>,
    pub first_name: Rc<FormattedText>,
    pub second_name: Rc<FormattedText>,
    pub name: RefCell<String>,
}

impl SetReputationPacket {
    pub const MAX_NAME_LENGTH: i32 = 23;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            vibe: Cell::new(0),
            attitude: Cell::new(0.0),
            affiliation: Cell::new(Default::default()),
            rank: Cell::new(0),
            relations: RefCell::new(Vec::new()),
            relation_count: Cell::new(0),
            first_name: FormattedText::new(),
            second_name: FormattedText::new(),
            name: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
