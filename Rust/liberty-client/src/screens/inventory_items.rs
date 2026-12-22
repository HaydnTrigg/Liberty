use crate::bases::LocationController;
use crate::common::ResourceStrings;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::ShipViewControl;
use crate::interface::WindowControl;
use crate::screens::InventoryCategory;
use crate::screens::Messaging;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::Player;
use crate::screens::cargo_bay_hardpoint;
use crate::screens::current;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeEquipment;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseId;
use liberty_game::common::CacheString;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GoodList;
use liberty_game::common::HardpointSummary;
use liberty_game::common::NicknameId;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static INVENTORY_ITEMS_LISTS_CREATED: Cell<i32> = const { Cell::new(0) };
    static INVENTORY_ITEMS_INSUFFICIENT_CARGO_SPACE_ID_INITIALIZED: Cell<bool> = Cell::new(Default::default());
    static INVENTORY_ITEMS_INSUFFICIENT_CARGO_SPACE_ID: Cell<u32> = Cell::new(Default::default());
}

pub struct InventoryItems {
    pub this: Weak<Self>,
    pub owner_mark: i32,
    pub ship_view: RefCell<Option<Rc<dyn ShipViewControl>>>,
    pub information_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub ship_archetype_id: Cell<ArchetypeId>,
    pub equipment: Rc<EquipmentItemList>,
}

impl InventoryItems {
    fn lists_created() -> i32 {
        INVENTORY_ITEMS_LISTS_CREATED.with(Cell::get)
    }
    fn set_lists_created(value: i32) {
        INVENTORY_ITEMS_LISTS_CREATED.with(|cell| cell.set(value));
    }
    pub fn insufficient_cargo_space_id_initialized() -> bool {
        INVENTORY_ITEMS_INSUFFICIENT_CARGO_SPACE_ID_INITIALIZED.with(Cell::get)
    }
    pub fn set_insufficient_cargo_space_id_initialized(value: bool) {
        INVENTORY_ITEMS_INSUFFICIENT_CARGO_SPACE_ID_INITIALIZED.with(|cell| cell.set(value));
    }
    pub const USED_PRICE_FACTOR: f32 = 0.3;
    pub const SHIP_RESALE_FACTOR: f32 = 0.8;
    pub fn insufficient_cargo_space_id() -> u32 {
        INVENTORY_ITEMS_INSUFFICIENT_CARGO_SPACE_ID.with(Cell::get)
    }
    pub fn set_insufficient_cargo_space_id(value: u32) {
        INVENTORY_ITEMS_INSUFFICIENT_CARGO_SPACE_ID.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        Self::set_lists_created(Self::lists_created().wrapping_add(1));
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner_mark: Self::lists_created(),
            ship_view: RefCell::new(None),
            information_button: RefCell::new(None),
            ship_archetype_id: Cell::new(ArchetypeId::none()),
            equipment: EquipmentItemList::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.equipment.delete();
    }
    pub fn reset(&self) {
        self.equipment.equip.borrow_mut().clear();
        if let Some(ship_view) = self.ship_view() {
            ship_view.deselect();
        }
    }
    pub fn set_ship(&self, list: &Rc<EquipmentItemList>, damaged: bool) {
        let ship_view = self.ship_view();
        if let Some(ship_view) = &ship_view {
            ship_view.reset();
        }
        if self.ship_archetype_id.get() == ArchetypeId::none() {
            return;
        }
        let Some(ship) = Archetype::get_ship(self.ship_archetype_id.get()) else {
            return;
        };

        self.reset();
        if let Some(ship_view) = &ship_view {
            ship_view.set_ship(ship.get_id(), true, damaged);
            ship_view.set_equipment(Some(list));
        }
        self.sort(list);

        for item in &current(&self.equipment.equip) {
            if GoodList::find_by_archetype(item.get_archetype_id()).is_some() {
                item.set_owner(self.owner_mark);
            }
        }
    }
    pub fn get_cargo(&self, capacity: &mut f32, used: &mut f32) {
        *capacity = 0.0;
        *used = 0.0;
        if self.ship_archetype_id.get() != ArchetypeId::none() {
            *capacity = Archetype::require_ship(self.ship_archetype_id.get())
                .hold_size
                .get();
            *used = self.equipment.get_cargo_space_occupied();
        }
    }
    pub fn remove(&self, item: &Rc<EquipmentItem>, count: i32) {
        let count = if count == 0 { item.count.get() } else { count };

        let index = self
            .equipment
            .equip
            .borrow()
            .iter()
            .position(|other| Rc::ptr_eq(other, item));
        let Some(index) = index else {
            return;
        };

        if count as u32 >= item.count.get() as u32 {
            self.equipment.equip.borrow_mut().remove(index);
        } else {
            item.set_count(item.count.get() - count);
        }
        if let Some(ship_view) = self.ship_view() {
            ship_view.set_equipment(Some(&self.equipment));
        }
    }
    pub fn add(&self, item: Option<&Rc<EquipmentItem>>, count: i32, sound: bool) -> bool {
        let Some(item) = item else {
            return false;
        };
        let count = if count == 0 { item.count.get() } else { count };

        let own_count = item.count.get();
        item.set_count(count);
        item.equipped.set(false);
        self.equipment
            .add_equipment_item(item, GoodList::is_combinable(item.get_archetype_id()));
        if sound {
            InterfaceSound::play_or_restart(InterfaceSoundId::LoadCargo);
        }
        item.set_count(own_count);
        true
    }
    pub fn install(
        &self,
        item: Option<&Rc<EquipmentItem>>,
        hardpoint: &CacheString,
        count: i32,
        sound: bool,
    ) -> bool {
        let (Some(item), Some(ship_view)) = (item, self.ship_view()) else {
            return false;
        };
        let count = if count == 0 { item.count.get() } else { count };

        let mut volume = 0.0;
        if item.get_archetype_id() != ArchetypeId::none()
            && let Some(archetype) = Archetype::get_equipment(item.get_archetype_id())
        {
            volume = archetype.archetype_equipment_base().volume.get();
        }
        let space =
            FloatConversion::float_to_int((if count < 1 { 1 } else { count }) as f32 * volume)
                as u32;
        let mut capacity = 0.0;
        let mut used = 0.0;
        self.get_cargo(&mut capacity, &mut used);
        let hold_full = space > FloatConversion::float_to_int(capacity - used) as u32;

        let own_count = item.count.get();
        item.set_count(count);

        let to_cargo_bay = hardpoint.value == cargo_bay_hardpoint().value;
        if item.is_internal() && to_cargo_bay {
            if hold_full {
                item.set_count(own_count);
                if sound {
                    Messaging::say(Self::insufficient_cargo_space_voice_line());
                }
                return false;
            }
            item.equipped.set(false);
            self.equipment
                .add_equipment_item(item, GoodList::is_combinable(item.get_archetype_id()));
            if sound {
                InterfaceSound::play_or_restart(InterfaceSoundId::LoadCargo);
            }
        } else {
            let summary = HardpointSummary::new();
            summary
                .analyze_instance(current(&ship_view.ship_view_control_base().instance).as_ref());
            if to_cargo_bay {
                if hold_full {
                    item.set_count(own_count);
                    if sound {
                        Messaging::say(Self::insufficient_cargo_space_voice_line());
                    }
                    summary.delete();
                    return false;
                }
                item.make_internal();
                item.equipped.set(false);
            } else {
                if summary.find_name(Some(&hardpoint.value)) == -1 {
                    item.set_count(own_count);
                    summary.delete();
                    return false;
                }
                item.set_hardpoint(hardpoint);
                item.equipped.set(true);
            }

            self.equipment
                .add_equipment_item(item, GoodList::is_combinable(item.get_archetype_id()));
            if sound {
                if item.is_internal() {
                    InterfaceSound::play_or_restart(InterfaceSoundId::LoadCargo);
                } else {
                    self.play_sound(item.get_archetype_id());
                }
            }
            summary.delete();
        }

        ship_view.set_equipment(Some(&self.equipment));
        item.set_count(own_count);
        true
    }
    pub fn play_sound(&self, archetype_id: ArchetypeId) {
        let Some(archetype) = Archetype::get_equipment(archetype_id) else {
            return;
        };

        match archetype.get_class_type() {
            ArchetypeClassType::MineDropper
            | ArchetypeClassType::Projectile
            | ArchetypeClassType::Munition
            | ArchetypeClassType::Mine => {
                InterfaceSound::play_or_restart(InterfaceSoundId::EquipMount03);
            }
            ArchetypeClassType::Gun
            | ArchetypeClassType::CounterMeasureDropper
            | ArchetypeClassType::CounterMeasure => {
                InterfaceSound::play_or_restart(InterfaceSoundId::EquipMount01);
            }
            ArchetypeClassType::Equipment
            | ArchetypeClassType::Commodity
            | ArchetypeClassType::Scanner
            | ArchetypeClassType::Light
            | ArchetypeClassType::Tractor
            | ArchetypeClassType::RepairDroid
            | ArchetypeClassType::CloakingDevice => {
                InterfaceSound::play_or_restart(InterfaceSoundId::EquipMount05)
            }
            ArchetypeClassType::Engine | ArchetypeClassType::Thruster => {
                InterfaceSound::play_or_restart(InterfaceSoundId::EquipMount02)
            }
            ArchetypeClassType::Power
            | ArchetypeClassType::Shield
            | ArchetypeClassType::ShieldGenerator => {
                InterfaceSound::play_or_restart(InterfaceSoundId::EquipMount04);
            }
            _ => {}
        }
    }
    pub fn show(&self, item: Option<&Rc<EquipmentItem>>) {
        let Some(ship_view) = self.ship_view() else {
            return;
        };

        ship_view.deselect();
        if let Some(item) = item
            && !item.is_internal()
        {
            ship_view.select(ship_view.find_instance(Some(&item.get_hardpoint().value)));
        }
    }
    pub fn sort(&self, list: &Rc<EquipmentItemList>) {
        self.equipment.equip.borrow_mut().clear();

        let mut entries: Vec<Rc<InventoryItemsInventorySortEntry>> = Vec::new();
        for item in &current(&list.equip) {
            let entry = InventoryItemsInventorySortEntry::new(item);
            let good = GoodList::find_by_archetype(item.get_archetype_id());
            let archetype = Archetype::get_equipment(item.get_archetype_id());
            *entry.archetype.borrow_mut() = archetype.clone();
            entry.mountable.set(true);

            let category =
                NeuroNetInventoryBase::get_category_archetype_id(item.get_archetype_id());
            if let (Some(good), Some(ship_view)) = (good, self.ship_view()) {
                if category == InventoryCategory::Weapons
                    || category == InventoryCategory::Equipment
                {
                    if ship_view
                        .find_free_hardpoint_good(good.good_id.get(), true)
                        .is_none()
                    {
                        entry.mountable.set(false);
                    }
                } else if category == InventoryCategory::Ammo {
                    entry.mountable.set(NeuroNetInventoryBase::has_launcher_for(
                        list,
                        item.get_archetype_id(),
                    ));
                }

                if category == InventoryCategory::Commodities
                    && let Some(archetype) = archetype
                    && !item.temporary.get()
                {
                    entry.named.set(true);
                    *entry.name.borrow_mut() =
                        ResourceStrings::load(archetype.archetype_root_base().ids_name.get(), 64);
                }
            }
            entries.push(entry);
        }

        entries.sort_by(|left, right| {
            if Self::sorts_before(left, right) {
                Ordering::Less
            } else if Self::sorts_before(right, left) {
                Ordering::Greater
            } else {
                Ordering::Equal
            }
        });
        let sorted = entries
            .iter()
            .map(|entry| EquipmentItem::duplicate(&entry.item))
            .collect::<Vec<_>>();
        self.equipment.equip.borrow_mut().extend(sorted);
    }
    pub fn update_view(&self) {
        if let Some(ship_view) = self.ship_view() {
            ship_view.set_equipment(Some(&self.equipment));
        }
    }
    pub fn get_ship_value(ship_archetype_id: ArchetypeId) -> i32 {
        let locations = LocationController::instance();
        if ship_archetype_id == ArchetypeId::none()
            || locations.current_base.get() == BaseId::none()
        {
            return 0;
        }
        let Some(market) = locations.get_market(locations.current_base.get()) else {
            return 0;
        };
        let Some(good) = GoodList::get().find_by_ship_archetype(ship_archetype_id) else {
            return 0;
        };

        let price = FloatConversion::float_to_int(market.get_price(good.good_id.get()));

        let hull_health = Player::hull_status();
        let mut total = 0.0;
        let mut count = 0;
        for group in Player::collision_groups() {
            total += group.health;
            count += 1;
        }
        let average_group_health = if count > 0 { total / count as f32 } else { 1.0 };
        let value =
            FloatConversion::float_to_int(price as f32 * average_group_health * hull_health);
        FloatConversion::float_to_int(value as f32 * Self::SHIP_RESALE_FACTOR)
    }
    pub fn get_items_value(
        items: &Rc<EquipmentItemList>,
        owner: i32,
        mounted: Option<&Rc<EquipmentItemList>>,
    ) -> i32 {
        let locations = LocationController::instance();
        if locations.current_base.get() == BaseId::none() {
            return 0;
        }
        let Some(market) = locations.get_market(locations.current_base.get()) else {
            return 0;
        };

        let mut total = 0i32;
        for item in &current(&items.equip) {
            let archetype_id = item.get_archetype_id();
            let Some(good) = GoodList::find_by_archetype(archetype_id) else {
                continue;
            };
            if owner != 0 && item.owner.get() != owner {
                continue;
            }

            let listed = mounted
                .is_none_or(|mounted| mounted.find_equipment_item_id(item.get_id()).is_some());
            if NeuroNetInventoryBase::get_category_archetype_id(archetype_id)
                != InventoryCategory::Commodities
                && !good.multi_count.get()
                && listed
            {
                let price = FloatConversion::float_to_int(
                    market.get_price(good.good_id.get()) * Self::USED_PRICE_FACTOR + 0.499999,
                );
                total = total.wrapping_add(FloatConversion::float_to_int(
                    item.count.get() as f32 * item.status.get() * price as f32,
                ));
            } else {
                total = total.wrapping_add(item.count.get().wrapping_mul(
                    FloatConversion::float_to_int(market.get_price(good.good_id.get())),
                ));
            }
        }
        total
    }
    pub fn insufficient_cargo_space_voice_line() -> u32 {
        if !Self::insufficient_cargo_space_id_initialized() {
            Self::set_insufficient_cargo_space_id(NicknameId::create(Some(
                "insufficient_cargo_space",
            )));
            Self::set_insufficient_cargo_space_id_initialized(true);
        }
        Self::insufficient_cargo_space_id()
    }
    pub fn sorts_before(
        left: &Rc<InventoryItemsInventorySortEntry>,
        right: &Rc<InventoryItemsInventorySortEntry>,
    ) -> bool {
        if left.named.get() != right.named.get() {
            return right.named.get();
        }
        if left.named.get() {
            return AsciiLowerCaseComparer::compare(&left.name.borrow(), &right.name.borrow()) < 0;
        }
        if left.mountable.get() != right.mountable.get() {
            return left.mountable.get();
        }
        let left_temporary = left.item.temporary.get();
        let right_temporary = right.item.temporary.get();
        if left_temporary != right_temporary {
            return left_temporary;
        }

        let left_class = left
            .archetype
            .borrow()
            .as_ref()
            .map_or(ArchetypeClassType::Root, |archetype| {
                archetype.get_class_type()
            });
        let right_class = right
            .archetype
            .borrow()
            .as_ref()
            .map_or(ArchetypeClassType::Root, |archetype| {
                archetype.get_class_type()
            });
        if left_class != right_class {
            return left_class < right_class;
        }
        left.item.get_archetype_id() < right.item.get_archetype_id()
    }
    pub fn ship_view(&self) -> Option<Rc<dyn ShipViewControl>> {
        current(&self.ship_view)
    }
    pub fn required_ship_view(&self) -> Rc<dyn ShipViewControl> {
        self.ship_view().expect("The window has no ship view.")
    }
}

pub struct InventoryItemsInventorySortEntry {
    pub this: Weak<Self>,
    pub item: Rc<EquipmentItem>,
    pub archetype: RefCell<Option<Rc<dyn ArchetypeEquipment>>>,
    pub mountable: Cell<bool>,
    pub named: Cell<bool>,
    pub name: RefCell<String>,
}

impl InventoryItemsInventorySortEntry {
    pub fn new(item: &Rc<EquipmentItem>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            item: item.clone(),
            archetype: RefCell::new(None),
            mountable: Cell::new(false),
            named: Cell::new(false),
            name: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
