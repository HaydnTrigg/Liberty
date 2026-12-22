use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LoginInfo {
    pub this: Weak<Self>,
    pub account: RefCell<String>,
    pub password: RefCell<String>,
    pub last_login_time: Cell<i32>,
}

impl LoginInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            account: RefCell::new("".to_string()),
            password: RefCell::new("".to_string()),
            last_login_time: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
