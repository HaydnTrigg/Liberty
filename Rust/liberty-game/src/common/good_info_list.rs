use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::CacheString;
use crate::common::EquipmentItem;
use crate::common::GoodId;
use crate::common::GoodInfo;
use crate::common::GoodList;
use crate::common::GoodType;
use crate::common::ICommReferrable;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::StringId;
use crate::common::UniqueCacheString;
use crate::common::archetype_as_attached_equipment;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static GOOD_INFO_LIST_GOOD_FIELDS: Rc<IniFields<Rc<GoodInfo>>> = GoodInfoList::initial_good_fields();
    static GOOD_INFO_LIST_GOOD_CATEGORIES: RefCell<Vec<Rc<GoodInfoListGoodCategory>>> = RefCell::new(GoodInfoList::initial_good_categories());
}

#[derive(Default)]
pub struct GoodInfoList {
    pub this: Weak<Self>,
    pub goods: RefCell<Vec<Rc<GoodInfo>>>,
    pub by_id: RefCell<BTreeMap<GoodId, Rc<GoodInfo>>>,
    pub by_archetype: RefCell<BTreeMap<ArchetypeId, Rc<GoodInfo>>>,
}

impl GoodInfoList {
    fn initial_good_fields() -> Rc<IniFields<Rc<GoodInfo>>> {
        IniFields::new()
            .with("free_ammo", |good: &Rc<GoodInfo>, ini| {
                good.free_ammo_archetype
                    .set(Archetype::get_equipment_id(IdString::new_name(Some(
                        &ini.get_string(0),
                    ))));
                good.free_ammo_count.set(ini.get_int(1));
            })
            .with("ids_name", |good: &Rc<GoodInfo>, ini| {
                good.ids_name.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("name", |good: &Rc<GoodInfo>, ini| {
                good.ids_name.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("ids_info", |good: &Rc<GoodInfo>, ini| {
                good.ids_info.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("info_desc", |good: &Rc<GoodInfo>, ini| {
                good.ids_info.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("ship", |good: &Rc<GoodInfo>, ini| {
                good.ship_archetype_id
                    .set(Archetype::get_ship_id(IdString::new_name(Some(
                        &ini.value(),
                    ))))
            })
            .with("price", |good: &Rc<GoodInfo>, ini| {
                good.price.set(ini.get_int(0) as f32);
                if good.good_buy_price.get() == 0.0 {
                    good.good_buy_price.set(good.price.get() * 0.95);
                }
                if good.bad_buy_price.get() == 0.0 {
                    good.bad_buy_price.set(good.price.get() * 1.05);
                }
                if good.good_sell_price.get() == 0.0 {
                    good.good_sell_price.set(good.price.get() * 1.05);
                }
                if good.bad_sell_price.get() == 0.0 {
                    good.bad_sell_price.set(good.price.get() * 0.95);
                }
            })
            .with("good_buy_price", |good: &Rc<GoodInfo>, ini| {
                good.good_buy_price.set(ini.get_float(0) * good.price.get())
            })
            .with("bad_buy_price", |good: &Rc<GoodInfo>, ini| {
                good.bad_buy_price.set(ini.get_float(0) * good.price.get())
            })
            .with("good_sell_price", |good: &Rc<GoodInfo>, ini| {
                good.good_sell_price
                    .set(ini.get_float(0) * good.price.get())
            })
            .with("bad_sell_price", |good: &Rc<GoodInfo>, ini| {
                good.bad_sell_price.set(ini.get_float(0) * good.price.get())
            })
            .with("shop_archetype", |good: &Rc<GoodInfo>, ini| {
                *good.shop_archetype.borrow_mut() = UniqueCacheString::new_text(Some(&ini.value()))
            })
            .with("material_library", |good: &Rc<GoodInfo>, ini| {
                *good.material_library.borrow_mut() =
                    UniqueCacheString::new_text(Some(&ini.value()))
            })
            .with("item_icon", |good: &Rc<GoodInfo>, ini| {
                *good.item_icon.borrow_mut() = UniqueCacheString::new_text(Some(&ini.value()))
            })
            .with("HP_child", |good: &Rc<GoodInfo>, ini| {
                *good.child_hardpoint.borrow_mut() = CacheString::new_text(Some(&ini.value()))
            })
            .with("attachment_archetype", |good: &Rc<GoodInfo>, ini| {
                *good.attachment_archetype.borrow_mut() =
                    UniqueCacheString::new_text(Some(&ini.value()))
            })
            .with("hull", |good: &Rc<GoodInfo>, ini| {
                let value = ini.value();
                match GoodList::find_by_nickname(Some(&value)) {
                    Some(hull) => good.hull_good_id.set(hull.good_id.get()),
                    None => Log::warning(&format!("unknown hull = {value}")),
                }
            })
            .with("addon", |good: &Rc<GoodInfo>, ini| {
                let archetype = IdString::new_name(Some(&ini.get_string(0)));
                let hardpoint = CacheString::new_text(Some(&ini.get_string(1)));
                let mut count = ini.get_int(2);
                if count <= 0 {
                    count = 1;
                }

                let mut slot = String::new();
                if !ini.is_empty(3) {
                    slot = ini.get_string(3);
                }

                let addon = EquipmentItem::new();
                if eq_ignore_case(&slot, "mid") {
                    good.addons_mid.borrow_mut().push(addon.clone());
                } else if eq_ignore_case(&slot, "high") {
                    good.addons_high.borrow_mut().push(addon.clone());
                } else {
                    good.loadout.equip.borrow_mut().push(addon.clone());
                }

                addon
                    .archetype_id
                    .set(Archetype::get_equipment_id(archetype));
                addon.set_count(count);
                addon.status.set(1.0);
                addon.equipped.set(true);
                if eq_ignore_case(&hardpoint.value(), "internal") {
                    addon.make_internal();
                } else {
                    addon.set_hardpoint(&hardpoint);
                }
            })
            .with("combinable", |good: &Rc<GoodInfo>, ini| {
                good.multi_count.set(ini.get_bool(0))
            })
    }
    fn good_fields() -> Rc<IniFields<Rc<GoodInfo>>> {
        GOOD_INFO_LIST_GOOD_FIELDS.with(Clone::clone)
    }
    fn initial_good_categories() -> Vec<Rc<GoodInfoListGoodCategory>> {
        [
            ("Commodity", GoodType::Commodity),
            ("Equipment", GoodType::Equipment),
            ("ShipHull", GoodType::ShipHull),
            ("Ship", GoodType::Ship),
        ]
        .into_iter()
        .map(|(name, value)| {
            Rc::new_cyclic(|this| GoodInfoListGoodCategory {
                this: this.clone(),
                name: Some(name.to_string()),
                value,
            })
        })
        .collect()
    }
    pub fn with_good_categories<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<GoodInfoListGoodCategory>>>) -> R,
    ) -> R {
        GOOD_INFO_LIST_GOOD_CATEGORIES.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            goods: RefCell::new(Default::default()),
            by_id: RefCell::new(Default::default()),
            by_archetype: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destroy(&self) {
        let goods = self.goods.borrow().clone();
        for good in &goods {
            good.delete();
        }
        self.goods.borrow_mut().clear();
        self.by_id.borrow_mut().clear();
        self.by_archetype.borrow_mut().clear();
    }
    fn read_good_block(&self, ini: &mut IniReader, good: &Rc<GoodInfo>) {
        let mut equipment = ArchetypeId::none();

        while ini.read_value() {
            if ini.is_value("nickname") {
                let id = GoodId::from_nickname(Some(&ini.value()));
                if self.find_by_id(id).is_some() {
                    return;
                }
                good.good_id.set(id);
            } else if ini.is_value("equipment") {
                equipment = Archetype::get_equipment_id(IdString::new_name(Some(&ini.value())));
            } else if ini.is_value("category") {
                let value = ini.value();
                let categories =
                    Self::with_good_categories(|categories| categories.borrow().clone());
                let mut found = false;
                for category in &categories {
                    if category
                        .name
                        .as_deref()
                        .is_some_and(|name| eq_ignore_case(&value, name))
                    {
                        good.r#type.set(category.value);
                        found = true;
                        break;
                    }
                }
                if !found {
                    Log::error(&format!("unknown value: category = {value}"));
                }
            } else if !Self::good_fields().read(ini, good) {
                ICommReferrable::read_comm_ini_data(good.as_ref(), ini);
            }
        }

        if good.r#type.get() == GoodType::Commodity || good.r#type.get() == GoodType::Equipment {
            good.archetype_id.set(equipment);

            match Archetype::get_equipment(equipment) {
                None => Log::warning(&format!(
                    "Good ({}) has no known equipment archetype",
                    good.good_id.get()
                )),
                Some(archetype) => {
                    let base = archetype.archetype_root_base();
                    if good.ids_name.get() == StringId::None {
                        good.ids_name.set(base.ids_name.get());
                    }
                    if good.ids_info.get() == StringId::None {
                        good.ids_info.set(base.ids_info.get());
                    }
                    if archetype.is_attached() {
                        let file = base.archetype_file.borrow().value();
                        if good.attachment_archetype.borrow().value().is_empty() && !file.is_empty()
                        {
                            good.attachment_archetype.borrow_mut().set_value(file);
                        }

                        let attached =
                            archetype_as_attached_equipment(&archetype.archetype_root_rc())
                                .unwrap_or_else(|| panic!("Specified cast is not valid."));
                        let child = attached
                            .archetype_attached_equipment_base()
                            .child_hardpoint
                            .borrow()
                            .clone();
                        if good.child_hardpoint.borrow().value().is_empty()
                            && !child.value().is_empty()
                        {
                            *good.child_hardpoint.borrow_mut() = child;
                        }
                    }
                }
            }
        } else {
            good.archetype_id.set(ArchetypeId::none());
        }

        if good.shop_archetype.borrow().value().is_empty()
            && !good.attachment_archetype.borrow().value().is_empty()
        {
            let attachment = good.attachment_archetype.borrow().clone();
            *good.shop_archetype.borrow_mut() = attachment;
        }
    }
    pub fn load(&self, file: Option<&str>) {
        let path = DataFolder::path(file.unwrap_or(""));

        let mut ini = IniReader::new();
        if ini.open(&path) {
            while ini.read_header() {
                if ini.is_header("Good") {
                    let good = GoodInfo::new();
                    self.read_good_block(&mut ini, &good);
                    if good.good_id.get() == GoodId::none() {
                        good.delete();
                        continue;
                    }
                    self.goods.borrow_mut().push(good.clone());

                    let id = good.good_id.get();
                    let equipment = good.archetype_id.get();
                    if id != GoodId::none()
                        && equipment != ArchetypeId::none()
                        && id.value != equipment.value
                    {
                        let mut nickname = IdString::new();
                        nickname.id = id.value;
                        Log::warning(&format!(
                            "Good ({}) nickname different from equipment",
                            nickname.get_string()
                        ));
                    }
                    self.by_id.borrow_mut().insert(id, good.clone());
                    self.by_archetype.borrow_mut().insert(equipment, good);
                } else if ini.is_header("GoodType") {
                    Log::warning(&format!(
                        "[GoodType] is obsolete in ini file {}",
                        file.unwrap_or("")
                    ));
                }
            }
            ini.close();
        } else {
            Log::error(&format!("Cannot open goods file {path}"));
        }
    }
    pub fn find_by_id(&self, id: GoodId) -> Option<Rc<GoodInfo>> {
        self.by_id.borrow().get(&id).cloned()
    }
    pub fn find_by_archetype(&self, id: ArchetypeId) -> Option<Rc<GoodInfo>> {
        self.by_archetype.borrow().get(&id).cloned()
    }
    pub fn find_by_name(&self, name: Option<&str>) -> Option<Rc<GoodInfo>> {
        self.find_by_id(GoodId::from_nickname(name))
    }
    pub fn find_by_ship_archetype(&self, ship_archetype_id: ArchetypeId) -> Option<Rc<GoodInfo>> {
        self.goods
            .borrow()
            .iter()
            .find(|good| good.ship_archetype_id.get() == ship_archetype_id)
            .cloned()
    }
}

#[derive(Default)]
pub struct GoodInfoListGoodCategory {
    pub this: Weak<Self>,
    pub name: Option<String>,
    pub value: GoodType,
}

impl GoodInfoListGoodCategory {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: Default::default(),
            value: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
