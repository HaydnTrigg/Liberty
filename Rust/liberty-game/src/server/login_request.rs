use crate::common::NetworkQuality;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LoginRequest {
    pub this: Weak<Self>,
    pub account: RefCell<String>,
    pub new_account: Cell<bool>,
    pub network_quality: Cell<NetworkQuality>,
}

impl LoginRequest {
    pub const MAX_ACCOUNT_LENGTH: i32 = 39;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            account: RefCell::new("".to_string()),
            new_account: Cell::new(Default::default()),
            network_quality: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
