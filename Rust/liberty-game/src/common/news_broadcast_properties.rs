use crate::common::BaseId;
use crate::common::FormattedText;
use crate::common::NewsBroadcastDescription;
use crate::common::NewsIcon;
use crate::common::NicknameId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NewsBroadcastProperties {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub base_2: Cell<BaseId>,
    pub breaking: Cell<bool>,
    pub autoselect: Cell<bool>,
    pub icon: Cell<NewsIcon>,
    pub category: Rc<FormattedText>,
    pub headline: Rc<FormattedText>,
    pub text: Rc<FormattedText>,
    pub logo: RefCell<String>,
    pub audio: Cell<u32>,
}

impl NewsBroadcastProperties {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(0xFFFFFFFF),
            base_2: Cell::new(BaseId::none()),
            breaking: Cell::new(false),
            autoselect: Cell::new(false),
            icon: Cell::new(NewsIcon::None),
            category: FormattedText::new(),
            headline: FormattedText::new(),
            text: FormattedText::new(),
            logo: RefCell::new(String::new()),
            audio: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_key(&self) -> u32 {
        self.id.get()
    }
    pub fn destruct(&self) {
        self.text.delete();
        self.headline.delete();
        self.category.delete();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn duplicate(&self) -> Rc<NewsBroadcastProperties> {
        let copy = NewsBroadcastProperties::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<NewsBroadcastProperties>) {
        self.id.set(other.id.get());
        self.base_2.set(other.base_2.get());
        self.breaking.set(other.breaking.get());
        self.autoselect.set(other.autoselect.get());
        self.icon.set(other.icon.get());
        self.category.copy_from(&other.category);
        self.headline.copy_from(&other.headline);
        self.text.copy_from(&other.text);
        let logo = other.logo.borrow().clone();
        *self.logo.borrow_mut() = logo;
        self.audio.set(other.audio.get());
    }
    pub fn initialize(&self, description: &Rc<NewsBroadcastDescription>) {
        self.id.set((-1i32) as u32);
        self.base_2.set(description.base_2.get());
        self.breaking.set(description.breaking.get());
        self.autoselect.set(description.autoselect.get());
        self.icon.set(description.icon.get());
        self.category.copy_from(&description.category);
        self.headline.copy_from(&description.headline);
        self.text.copy_from(&description.text);
        *self.logo.borrow_mut() = description.logo.borrow().clone().unwrap_or_default();
        self.audio
            .set(NicknameId::create(description.audio.borrow().as_deref()));
    }
    pub fn get_logo_texture(&self) -> Option<String> {
        let logo = self.logo.borrow();
        Some(if !logo.is_empty() {
            logo.clone()
        } else {
            "genericnews".to_string()
        })
    }
}
