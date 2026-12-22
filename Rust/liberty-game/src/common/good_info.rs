use crate::common::ArchetypeId;
use crate::common::CacheString;
use crate::common::CommReferrableState;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemList;
use crate::common::GoodId;
use crate::common::GoodType;
use crate::common::ICommReferrable;
use crate::common::StringId;
use crate::common::UniqueCacheString;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct GoodInfo {
    pub this: Weak<Self>,
    pub good_id: Cell<GoodId>,
    pub r#type: Cell<GoodType>,
    pub archetype_id: Cell<ArchetypeId>,
    pub ship_archetype_id: Cell<ArchetypeId>,
    pub price: Cell<f32>,
    pub good_buy_price: Cell<f32>,
    pub bad_buy_price: Cell<f32>,
    pub good_sell_price: Cell<f32>,
    pub bad_sell_price: Cell<f32>,
    pub multi_count: Cell<bool>,
    pub shop_archetype: RefCell<UniqueCacheString>,
    pub item_icon: RefCell<UniqueCacheString>,
    pub material_library: RefCell<UniqueCacheString>,
    pub child_hardpoint: RefCell<CacheString>,
    pub attachment_archetype: RefCell<UniqueCacheString>,
    pub ids_name: Cell<StringId>,
    pub ids_info: Cell<StringId>,
    pub hull_good_id: Cell<GoodId>,
    pub loadout: Rc<EquipmentItemList>,
    pub addons_mid: RefCell<Vec<Rc<EquipmentItem>>>,
    pub addons_high: RefCell<Vec<Rc<EquipmentItem>>>,
    pub free_ammo_archetype: Cell<ArchetypeId>,
    pub free_ammo_count: Cell<i32>,
    pub comm_referrable_state: Rc<CommReferrableState>,
}

impl GoodInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            good_id: Cell::new(GoodId::default()),
            r#type: Cell::new(GoodType::None),
            archetype_id: Cell::new(ArchetypeId::default()),
            ship_archetype_id: Cell::new(ArchetypeId::default()),
            price: Cell::new(0.0),
            good_buy_price: Cell::new(0.0),
            bad_buy_price: Cell::new(0.0),
            good_sell_price: Cell::new(0.0),
            bad_sell_price: Cell::new(0.0),
            multi_count: Cell::new(false),
            shop_archetype: RefCell::new(UniqueCacheString::new()),
            item_icon: RefCell::new(UniqueCacheString::new()),
            material_library: RefCell::new(UniqueCacheString::new()),
            child_hardpoint: RefCell::new(CacheString::new()),
            attachment_archetype: RefCell::new(UniqueCacheString::new()),
            ids_name: Cell::new(StringId::default()),
            ids_info: Cell::new(StringId::default()),
            hull_good_id: Cell::new(GoodId::default()),
            loadout: EquipmentItemList::new(),
            addons_mid: RefCell::new(Vec::new()),
            addons_high: RefCell::new(Vec::new()),
            free_ammo_archetype: Cell::new(ArchetypeId::default()),
            free_ammo_count: Cell::new(0),
            comm_referrable_state: CommReferrableState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.loadout.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn has_visual_attachment(&self) -> bool {
        !self.attachment_archetype.borrow().value().is_empty()
    }
}

impl ICommReferrable for GoodInfo {
    fn comm_referrable_state(&self) -> Rc<CommReferrableState> {
        self.comm_referrable_state.clone()
    }
}
