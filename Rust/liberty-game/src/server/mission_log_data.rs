use crate::common::FormattedText;
use crate::server::MissionLogChange;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionLogData {
    pub this: Weak<Self>,
    pub change: Cell<MissionLogChange>,
    pub entries: RefCell<Vec<Rc<FormattedText>>>,
}

impl MissionLogData {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            change: Cell::new(MissionLogChange::Clear),
            entries: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<MissionLogData>) {
        self.change.set(other.change.get());
        if !std::ptr::eq(&self.entries, &other.entries) {
            let entries: Vec<Rc<FormattedText>> = other
                .entries
                .borrow()
                .iter()
                .map(|entry| FormattedText::duplicate(entry))
                .collect();
            let mut own = self.entries.borrow_mut();
            own.clear();
            own.extend(entries);
        }
    }
}
