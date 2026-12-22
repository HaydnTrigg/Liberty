use crate::content::VoiceFlags;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VoiceInfo {
    pub this: Weak<Self>,
    pub voice: Cell<u32>,
    pub flags: Cell<VoiceFlags>,
    pub lines: RefCell<BTreeMap<u32, u32>>,
}

impl VoiceInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            voice: Cell::new(Default::default()),
            flags: Cell::new(Default::default()),
            lines: RefCell::new(BTreeMap::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_line_count(&self, line: u32) -> i32 {
        self.lines
            .borrow()
            .get(&line)
            .map_or(0, |&count| count as i32)
    }
    pub fn has(&self, flags: VoiceFlags) -> bool {
        (self.flags.get() & flags) == flags
    }
}
