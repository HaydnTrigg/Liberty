use crate::common::Crc;
use crate::common::NicknameId;
use crate::common::ObjectId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ID_MAKER_THE_MAKER: RefCell<Option<Rc<IdMaker>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct IdMaker {
    pub this: Weak<Self>,
    pub nickname_crc: RefCell<Option<Rc<Crc>>>,
    pub next_object_id: Cell<u32>,
}

impl IdMaker {
    pub fn with_the_maker<R>(f: impl FnOnce(&RefCell<Option<Rc<IdMaker>>>) -> R) -> R {
        ID_MAKER_THE_MAKER.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname_crc: RefCell::new(None),
            next_object_id: Cell::new(1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn allocate_object_id(&self) -> ObjectId {
        let id = self.next_object_id.get();
        self.next_object_id.set(id.wrapping_add(1));
        ObjectId::new(id & NicknameId::ID_MASK)
    }
    pub fn get_instance() -> Rc<IdMaker> {
        ID_MAKER_THE_MAKER.with(|maker| maker.borrow_mut().get_or_insert_with(IdMaker::new).clone())
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn shutdown() {
        let maker = ID_MAKER_THE_MAKER.with(|maker| maker.borrow().clone());
        if let Some(maker) = maker {
            maker.delete();
        }
        ID_MAKER_THE_MAKER.with(|maker| *maker.borrow_mut() = None);
    }
    pub fn initialize(&self) {
        if self.nickname_crc.borrow().is_some() {
            return;
        }
        *self.nickname_crc.borrow_mut() = Some(Crc::new());
    }
    pub fn create_static_id(&self, name: Option<&str>) -> u32 {
        if self.nickname_crc.borrow().is_none() {
            self.initialize();
        }
        let Some(name) = name else {
            return 0;
        };
        let crc = self
            .nickname_crc
            .borrow()
            .as_ref()
            .expect("The nickname CRC is initialized.")
            .compute(name);
        (crc >> (32 - Crc::WIDTH)) | NicknameId::STATIC_BIT
    }
}
