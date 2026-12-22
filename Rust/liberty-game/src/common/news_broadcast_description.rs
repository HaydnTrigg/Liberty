use crate::common::BaseId;
use crate::common::FormattedText;
use crate::common::NewsIcon;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NewsBroadcastDescription {
    pub this: Weak<Self>,
    pub base_2: Cell<BaseId>,
    pub breaking: Cell<bool>,
    pub autoselect: Cell<bool>,
    pub icon: Cell<NewsIcon>,
    pub category: Rc<FormattedText>,
    pub headline: Rc<FormattedText>,
    pub text: Rc<FormattedText>,
    pub logo: RefCell<Option<String>>,
    pub audio: RefCell<Option<String>>,
}

impl NewsBroadcastDescription {
    pub fn new() -> Rc<Self> {
        let description = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_2: Cell::new(BaseId::default()),
            breaking: Cell::new(false),
            autoselect: Cell::new(false),
            icon: Cell::new(NewsIcon::default()),
            category: FormattedText::new(),
            headline: FormattedText::new(),
            text: FormattedText::new(),
            logo: RefCell::new(None),
            audio: RefCell::new(None),
        });
        description.clear();
        description
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.base_2.set(BaseId::none());
        self.breaking.set(false);
        self.autoselect.set(false);
        self.icon.set(NewsIcon::None);
        self.category.clear();
        self.headline.clear();
        self.text.clear();
        *self.logo.borrow_mut() = None;
        *self.audio.borrow_mut() = None;
    }
    pub fn destruct(&self) {
        self.text.delete();
        self.headline.delete();
        self.category.delete();
    }
    pub fn delete(&self) {
        self.destruct()
    }
}
