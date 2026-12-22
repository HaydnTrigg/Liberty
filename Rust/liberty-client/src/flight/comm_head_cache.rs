use crate::interface::EngineCharacter;
use liberty_game::common::Costume;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static COMM_HEAD_CACHE_INSTANCE: RefCell<Option<Rc<CommHeadCache>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct CommHeadCache {
    pub this: Weak<Self>,
    pub heads: RefCell<Vec<Rc<CommHeadCacheEntry>>>,
}

impl CommHeadCache {
    pub fn with_static_instance<R>(f: impl FnOnce(&RefCell<Option<Rc<CommHeadCache>>>) -> R) -> R {
        COMM_HEAD_CACHE_INSTANCE.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            heads: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        let heads = self.heads.borrow().clone();
        for entry in heads {
            let head = entry.head.borrow().clone();
            if let Some(head) = head {
                head.delete();
            }
        }
        self.heads.borrow_mut().clear();
    }
    pub fn instance() -> Rc<CommHeadCache> {
        COMM_HEAD_CACHE_INSTANCE.with(|cell| {
            cell.borrow_mut()
                .get_or_insert_with(CommHeadCache::new)
                .clone()
        })
    }
    pub fn get_or_create(&self, costume: Costume) -> Option<Rc<EngineCharacter>> {
        for cached in self.heads.borrow().iter() {
            if Costume::is_equal(&cached.costume.borrow(), &costume) {
                return cached.head.borrow().clone();
            }
        }
        let entry = CommHeadCacheEntry::new();
        let head = EngineCharacter::new();
        let head = if head.create(&costume) {
            Some(head)
        } else {
            head.delete();
            None
        };
        *entry.costume.borrow_mut() = costume;
        *entry.head.borrow_mut() = head.clone();
        self.heads.borrow_mut().push(entry);
        head
    }
}

#[derive(Default)]
pub struct CommHeadCacheEntry {
    pub this: Weak<Self>,
    pub costume: RefCell<Costume>,
    pub head: RefCell<Option<Rc<EngineCharacter>>>,
}

impl CommHeadCacheEntry {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            costume: RefCell::new(Default::default()),
            head: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
