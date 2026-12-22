use crate::common::ArchetypeId;
use crate::common::GoodId;
use crate::common::GoodInfo;
use crate::common::GoodInfoList;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static GOOD_LIST_GOODS: RefCell<Rc<GoodInfoList>> = RefCell::new(GoodList::initial_goods());
}

pub struct GoodList;

impl GoodList {
    fn initial_goods() -> Rc<GoodInfoList> {
        GoodInfoList::new()
    }
    pub fn with_goods<R>(f: impl FnOnce(&RefCell<Rc<GoodInfoList>>) -> R) -> R {
        GOOD_LIST_GOODS.with(f)
    }
    pub fn find_by_id(id: GoodId) -> Option<Rc<GoodInfo>> {
        Self::get().find_by_id(id)
    }
    pub fn require(id: GoodId) -> Rc<GoodInfo> {
        Self::find_by_id(id).expect("The list has no such good.")
    }
    pub fn find_by_nickname(name: Option<&str>) -> Option<Rc<GoodInfo>> {
        Self::get().find_by_name(name)
    }
    pub fn find_by_archetype(id: ArchetypeId) -> Option<Rc<GoodInfo>> {
        Self::get().find_by_archetype(id)
    }
    pub fn destroy() {
        Self::get().destroy();
    }
    pub fn load(file_name: Option<&str>) {
        Self::get().load(file_name);
    }
    pub fn get() -> Rc<GoodInfoList> {
        GOOD_LIST_GOODS.with(|goods| goods.borrow().clone())
    }
    pub fn get_archetype_id(good_id: GoodId) -> ArchetypeId {
        Self::find_by_id(good_id)
            .map(|good| good.archetype_id.get())
            .unwrap_or(ArchetypeId::none())
    }
    pub fn get_good_id(archetype_id: ArchetypeId) -> GoodId {
        Self::find_by_archetype(archetype_id)
            .map(|good| good.good_id.get())
            .unwrap_or(GoodId::none())
    }
    pub fn is_combinable(archetype_id: ArchetypeId) -> bool {
        Self::find_by_archetype(archetype_id).is_some_and(|good| good.multi_count.get())
    }
}
