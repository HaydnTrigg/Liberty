use crate::ClientMain;
use crate::bases::LocationController;
use crate::bases::LocationMarketGood;
use crate::bases::NavBar;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::flight::RepairItems;
use crate::flight::WeaponGroups;
use crate::interface::ButtonSpec;
use crate::interface::CargoBarSpec;
use crate::interface::ControlNotification;
use crate::interface::EditControl;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSoundId;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::ScrollRange;
use crate::interface::StaticSpec;
use crate::interface::TextSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WireButtonControlBase;
use crate::interface::WireButtonSpec;
use crate::interface::WireStaticControl;
use crate::screens::DealerKind;
use crate::screens::InventoryCategory;
use crate::screens::InventoryItems;
use crate::screens::InventoryRow;
use crate::screens::Messaging;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetInventory;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::NeuroNetInventoryInformationPanes;
use crate::screens::NeuroNetRepair;
use crate::screens::NeuroNetShipTrader;
use crate::screens::Player;
use crate::screens::cast_window_to;
use crate::screens::compare_floats;
use crate::screens::current;
use crate::screens::element;
use crate::screens::neuro_net_inventory_handle_message;
use crate::screens::same_object;
use crate::screens::tab_category;
use crate::screens::to_upper_invariant;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::ResourceFormat;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeGun;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeMunition;
use liberty_game::common::ArchetypeMunitionSeekerType;
use liberty_game::common::BaseId;
use liberty_game::common::CacheString;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GameConstants;
use liberty_game::common::GameMode;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::HardpointType;
use liberty_game::common::HotspotBehavior;
use liberty_game::common::RoomId;
use liberty_game::common::StringId;
use liberty_game::common::equipment_archetype_as;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetDealer {
    pub this: Weak<Self>,
    pub base: NeuroNetInventoryBase,
    pub inventory: RefCell<Option<Rc<dyn NeuroNetInventory>>>,
    pub mode: Cell<DealerKind>,
    pub quantity: Cell<i32>,
    pub trade_in_pending: Cell<bool>,
    pub reputation: Cell<f32>,
    controls: RefCell<Option<Rc<NeuroNetDealerControlSet>>>,
    pub none_chosen: Cell<bool>,
    pub hull_price: Cell<i32>,
    pub trade_in_value: Cell<i32>,
}

impl NeuroNetDealer {
    pub const IDS_PLUS: StringId = StringId(1153);
    pub const IDS_MINUS: StringId = StringId(1154);
    pub const IDS_CANNOT_SELL_ENGINE: StringId = StringId(1324);
    pub const IDS_CANNOT_TRANSFER_ENGINES: StringId = StringId(1325);
    pub const IDS_TRANSFER_TIP: StringId = StringId(813);
    pub const IDS_PURCHASE_TIP: StringId = StringId(814);
    pub const IDS_SELL_TIP: StringId = StringId(815);
    pub const IDS_COMPLETE_PURCHASE_TIP: StringId = StringId(816);
    pub const IDS_PROCEED_TO_TRANSFER_TIP: StringId = StringId(812);
    pub const IDS_BACK_TO_SHIPS_TIP: StringId = StringId(927);
    pub const IDS_NO_CARGO_SPACE_TO_MOVE: StringId = StringId(1168);
    pub const IDS_NO_CARGO_SPACE_TO_BUY: StringId = StringId(1150);
    pub const IDS_NOT_ENOUGH_CREDITS: StringId = StringId(1151);
    pub const IDS_NO_SHIP_TO_BUY_FOR: StringId = StringId(1152);
    pub const IDS_NO_HARDPOINT: StringId = StringId(1591);
    pub const IDS_NO_FREE_HARDPOINT: StringId = StringId(1599);
    pub const IDS_NANOBOTS_FULL: StringId = StringId(932);
    pub const IDS_BATTERIES_FULL: StringId = StringId(933);
    pub const IDS_AMMO_FULL: StringId = StringId(975);
    pub const IDS_CANNOT_SELL_MISSION_CARGO: StringId = StringId(1397);
    pub const IDS_NEED_MORE_CREDITS: StringId = StringId(1584);
    pub const IDS_DEALER_TITLE: StringId = StringId(8515);
    pub const IDS_COMMODITY_TRADER: StringId = StringId(1163);
    pub const IDS_CARGO_TRANSFER: StringId = StringId(1158);
    pub const IDS_EQUIPMENT_DEALER: StringId = StringId(1164);
    pub const IDS_COMMODITY_HELP: StringId = StringId(1144);
    pub const IDS_EQUIPMENT_HELP: StringId = StringId(1149);
    pub const IDS_TRANSFER_HELP: StringId = StringId(1161);
    pub const IDS_NO_CREDITS_FOR_SHIP_HELP: StringId = StringId(1177);
    pub const IDS_BUY: StringId = StringId(3016);
    pub const IDS_SELL: StringId = StringId(3017);
    pub const IDS_SELECT_QUANTITY: StringId = StringId(1145);
    pub const IDS_PRICE_LABEL: StringId = StringId(1147);
    pub const IDS_TOTAL_LABEL: StringId = StringId(1148);
    pub const IDS_CONTINUE: StringId = StringId(1166);
    pub const IDS_SHIP_PRICE: StringId = StringId(969);
    pub const IDS_BUY_SHIP: StringId = StringId(1121);
    pub const IDS_TRANSFER: StringId = StringId(1162);
    pub fn new() -> Rc<Self> {
        let base = NeuroNetInventoryBase::new();
        base.is_dealer.set(true);
        let dealer = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            inventory: RefCell::new(None),
            mode: Cell::new(DealerKind::Commodities),
            quantity: Cell::new(1),
            trade_in_pending: Cell::new(false),
            reputation: Cell::new(NeuroNetInventoryBase::get_base_feeling()),
            controls: RefCell::new(None),
            none_chosen: Cell::new(true),
            hull_price: Cell::new(0),
            trade_in_value: Cell::new(0),
        });
        if GameMode::is_single_player() {
            Player::request_rank_level();
        } else {
            ClientMain::server().request_player_stats(Player::client_id());
        }
        dealer
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_inventory(&self) -> Rc<dyn NeuroNetInventory> {
        current(&self.inventory).expect("The dealer has no inventory window.")
    }
    fn controls(&self) -> Rc<NeuroNetDealerControlSet> {
        current(&self.controls).expect("The dealer window has no controls.")
    }
    fn set_controls(&self, value: Rc<NeuroNetDealerControlSet>) {
        *self.controls.borrow_mut() = Some(value);
    }
    fn show_quantity(&self) {
        let text = self.quantity.get().to_string();
        self.base.set_scratch_text(text.clone());
        self.controls().quantity_edit.replace_text(Some(&text));
    }
    fn is_engine_chosen(&self) -> bool {
        Archetype::get_equipment(self.base.chosen_archetype_id.get())
            .is_some_and(|archetype| archetype.get_class_type() == ArchetypeClassType::Engine)
    }
    pub fn select_quantity(&self, quantity: i32) {
        let controls = self.controls();
        if quantity > 1 {
            controls.quantity_slider.set_scroll_range(1, quantity);
        }
        self.quantity.set(quantity);
        controls.quantity_slider.set_scroll_position(quantity);
        self.show_quantity();
    }
    pub fn show_message(&self, ids: StringId, value: i32) {
        let controls = self.controls();
        controls.message_text.show();
        controls.buy_text.hide();
        controls.buy_arrow.hide();
        controls.sell_text.hide();
        controls.sell_arrow.hide();
        controls.trade_button.hide();
        controls.quantity_prompt.hide();
        controls.quantity_slider.hide();
        controls.quantity_text.hide();
        controls.quantity_price.hide();
        controls.quantity_total.hide();
        controls.transfer_price.hide();
        controls.quantity_total_text.hide();
        controls.quantity_edit.hide();
        controls.plus_minus.hide();
        if value == 0 {
            controls.message_text.replace_text_ids(ids);
        } else {
            let pattern = ResourceStrings::load(ids, NeuroNet::BUFFER_SIZE);
            let text = ResourceFormat::format_wide(&pattern, &[value.into()]);
            controls.message_text.replace_text(Some(&text));
        }
    }
    pub fn reset_trade_in(&self) {
        self.trade_in_pending.set(false);
        let Some(inventory) = current(&self.inventory) else {
            return;
        };

        let controls = self.controls();
        controls
            .required_continue_text()
            .replace_text_ids(Self::IDS_BUY_SHIP);
        controls
            .required_continue_button()
            .set_tool_tip(Self::IDS_COMPLETE_PURCHASE_TIP);
        controls.buy_text.replace_text_ids(Self::IDS_TRANSFER);
        controls.sell_text.replace_text_ids(Self::IDS_TRANSFER);
        let items = &inventory.neuro_net_inventory_base().items;
        self.trade_in_value.set(InventoryItems::get_ship_value(
            items.ship_archetype_id.get(),
        ));
        items
            .ship_archetype_id
            .set(self.base.items.ship_archetype_id.get());
        items.set_ship(&self.base.items.equipment, true);
        items.required_ship_view().list_hardpoints();
        inventory.transfer_equipment();
    }
    pub fn update_free_hardpoint(&self) {
        let inventory = self.required_inventory();
        let inventory = inventory.neuro_net_inventory_base();
        inventory.free_hardpoint.borrow_mut().clear();
        let good = self.get_chosen_good();
        let shown_category = self.base.shown_category.get();
        if good != GoodId::none()
            && (shown_category == InventoryCategory::Weapons
                || shown_category == InventoryCategory::Equipment)
            && let Some(hardpoint) = inventory
                .items
                .required_ship_view()
                .find_free_hardpoint_good(good, false)
        {
            *inventory.free_hardpoint.borrow_mut() = CacheString::from(hardpoint.as_str());
        }
    }
    pub fn choose_row(&self, row: i32) {
        self.select_row(row);
        self.quantity.set(1);
        self.controls().quantity_slider.set_scroll_position(1);
        self.show_quantity();
        let item = self.get_selected_item();
        self.base.items.show(item.as_ref());
        if let Some(inventory) = current(&self.inventory) {
            if self.mode.get() == DealerKind::Commodities
                && inventory.neuro_net_inventory_base().shown_category.get()
                    != InventoryCategory::Commodities
            {
                inventory.select_category(InventoryCategory::Commodities, false);
            }
            self.update_free_hardpoint();
            inventory.deselect();
        }
    }
    pub fn list_goods(&self) {
        let locations = LocationController::instance();
        let market = locations.require_market(locations.current_base.get());
        let equipment = self.mode.get() == DealerKind::Equipment;
        if self.mode.get() == DealerKind::Commodities {
            self.base.shown_category.set(InventoryCategory::Commodities);
        }

        let mut row_count = 0u32;
        let mut first_listed: Option<Rc<LocationMarketGood>> = None;
        let mut goods = Vec::new();
        market.find_goods(
            &mut goods,
            if equipment {
                GoodType::Equipment
            } else {
                GoodType::Commodity
            },
        );
        if equipment {
            self.sort_equipment(&mut goods);
        } else {
            self.sort_commodities(&mut goods);
        }
        for good in &goods {
            if good.count.get() <= 0 {
                continue;
            }
            let good_id = good.entry.good_id.get();
            let mut row_category = InventoryCategory::Commodities;
            let archetype_id = GoodList::get_archetype_id(good_id);
            if equipment {
                row_category = NeuroNetInventoryBase::get_category_archetype_id(archetype_id);
            } else if locations.current_base.get() != BaseId::none()
                && locations
                    .get_market(locations.current_base.get())
                    .is_some_and(|market| {
                        market.get_price(GoodList::get_good_id(archetype_id)) == 0.0
                    })
            {
                row_category = InventoryCategory::NotTraded;
            }
            let price = self.get_price_with_ammo(good_id);
            let added = self.add_row(
                &mut row_count,
                InventoryRow {
                    archetype_id,
                    category: row_category,
                    item_count: good.count.get(),
                    price,
                    health: 0,
                    mountable: false,
                    mounted: false,
                    no_price: false,
                    highlighted: u8::from(good.buyable.get()),
                    ids: StringId::None,
                    show_count: false,
                },
            );
            if first_listed.is_none() && added {
                first_listed = Some(good.clone());
            }
        }
        if let Some(first_listed) = &first_listed {
            self.show_information(
                GoodList::get_archetype_id(first_listed.entry.good_id.get()),
                StringId::None,
            );
        }
        self.update_rows(row_count);
        if row_count != self.base.listed_row_count.get() {
            let rows_per_page = NeuroNetInventoryBase::ROWS_PER_PAGE as u32;
            let scroll_bar = current(&self.base.scroll_bar);
            if let Some(scroll_bar) = &scroll_bar {
                scroll_bar.set_scroll_range(0, row_count.wrapping_sub(1) as i32);
            }
            let first_shown_row = &self.base.first_shown_row;
            if first_shown_row.get() != 0 && first_shown_row.get() + rows_per_page > row_count {
                first_shown_row.set(row_count.saturating_sub(rows_per_page));
                if let Some(scroll_bar) = &scroll_bar {
                    scroll_bar.set_scroll_position(first_shown_row.get() as i32);
                }
            }
            self.base.listed_row_count.set(row_count);
            self.list_goods();
        }
        if self.base.selected_row.get() as u32 >= row_count {
            self.base.selected_row.set(-1);
        }
        if self.mode.get() == DealerKind::Equipment {
            let good = self.get_chosen_good();
            if good != GoodId::none()
                && let Some(inventory) = current(&self.inventory)
            {
                inventory
                    .neuro_net_inventory_base()
                    .items
                    .required_ship_view()
                    .deselect();
            }
        }
    }
    pub fn can_buy(&self, good: GoodId) -> bool {
        if self.mode.get() != DealerKind::Equipment {
            return true;
        }

        let locations = LocationController::instance();
        if locations.current_base.get() == BaseId::none() {
            return false;
        }
        let Some(market) = locations.get_market(locations.current_base.get()) else {
            return false;
        };
        let required_level = market.get_required_level(good);
        let level = Player::rank_level() as i32;
        if market.get_required_reputation(good) > self.reputation.get() {
            return false;
        }
        if (0..999).contains(&level)
            && (level as f32) < required_level
            && GameMode::is_single_player()
        {
            return false;
        }
        let inventory = self.required_inventory();
        let inventory = inventory.neuro_net_inventory_base();
        let shown_category = inventory.shown_category.get();
        if (shown_category == InventoryCategory::Weapons
            || shown_category == InventoryCategory::Equipment)
            && inventory
                .items
                .required_ship_view()
                .find_free_hardpoint_good(good, true)
                .is_none()
        {
            return false;
        }
        if shown_category == InventoryCategory::Ammo {
            return NeuroNetInventoryBase::has_launcher_for(
                &inventory.items.equipment,
                GoodList::get_archetype_id(good),
            );
        }
        true
    }
    pub fn sort_commodities(&self, goods: &mut Vec<Rc<LocationMarketGood>>) {
        let mut named: Vec<(Rc<LocationMarketGood>, String)> = Vec::new();
        for good in goods.iter() {
            let good_id = good.entry.good_id.get();
            good.buyable.set(self.can_buy(good_id));
            let name = Archetype::get_equipment(GoodList::get_archetype_id(good_id)).map_or(
                String::new(),
                |archetype| {
                    ResourceStrings::load(archetype.archetype_root_base().ids_name.get(), 64)
                },
            );
            named.push((good.clone(), name));
        }
        named.sort_by(|(left, left_name), (right, right_name)| {
            right
                .buyable
                .get()
                .cmp(&left.buyable.get())
                .then_with(|| AsciiLowerCaseComparer::compare(left_name, right_name).cmp(&0))
        });
        *goods = named.into_iter().map(|(good, _)| good).collect();
    }
    pub fn sort_equipment(&self, goods: &mut Vec<Rc<LocationMarketGood>>) {
        let mut sorted: Vec<Rc<NeuroNetDealerSortedEquipment>> = Vec::new();
        for good in goods.iter() {
            let good_id = good.entry.good_id.get();
            let entry = NeuroNetDealerSortedEquipment::new(good);
            entry.price.set(self.get_price_with_ammo(good_id) as f32);
            good.buyable.set(self.can_buy(good_id));
            if let Some(archetype) = Archetype::get_equipment(GoodList::get_archetype_id(good_id)) {
                entry.equipment_class.set(archetype.get_class_type());
                if entry.equipment_class.get() == ArchetypeClassType::Gun {
                    let gun = equipment_archetype_as::<ArchetypeGun>(&archetype);
                    let projectile = gun.base.projectile_archetype.get();
                    if gun.auto_turret.get() {
                        entry.sorted_last.set(true);
                    } else if !projectile.is_empty()
                        && let Some(ammo) = Archetype::get_equipment_by_name(projectile)
                        && ammo.get_class_type() == ArchetypeClassType::Munition
                        && equipment_archetype_as::<ArchetypeMunition>(&ammo)
                            .seeker
                            .get()
                            != ArchetypeMunitionSeekerType::None
                    {
                        entry.sorted_last.set(true);
                    }
                } else if entry.equipment_class.get() == ArchetypeClassType::Munition {
                    let hardpoint_type = equipment_archetype_as::<ArchetypeMunition>(&archetype)
                        .hardpoint_type
                        .get();
                    if hardpoint_type == HardpointType::Torpedo
                        || hardpoint_type == HardpointType::TorpedoSpecial2
                    {
                        entry.sorted_last.set(true);
                    }
                }
            }
            sorted.push(entry);
        }
        sorted.sort_by(|left, right| {
            (right.good.buyable.get().cmp(&left.good.buyable.get()))
                .then_with(|| left.equipment_class.get().cmp(&right.equipment_class.get()))
                .then_with(|| left.sorted_last.get().cmp(&right.sorted_last.get()))
                .then_with(|| compare_floats(left.price.get(), right.price.get()))
        });
        *goods = sorted.iter().map(|entry| entry.good.clone()).collect();
    }
    pub fn get_chosen_good(&self) -> GoodId {
        let locations = LocationController::instance();
        let mode = self.mode.get();
        if self.base.selected_row.get() == -1
            || (mode != DealerKind::Commodities && mode != DealerKind::Equipment)
            || locations.current_room.get() == RoomId::none()
        {
            return GoodId::none();
        }

        let market = locations.require_market(locations.current_base.get());
        let mut goods = Vec::new();
        market.find_goods(
            &mut goods,
            if mode == DealerKind::Equipment {
                GoodType::Equipment
            } else {
                GoodType::Commodity
            },
        );
        if mode == DealerKind::Equipment {
            self.sort_equipment(&mut goods);
        } else {
            self.sort_commodities(&mut goods);
        }
        let mut row = 0;
        for good in &goods {
            if good.count.get() <= 0 {
                continue;
            }
            let good_id = good.entry.good_id.get();
            let archetype_id = GoodList::get_archetype_id(good_id);
            if mode == DealerKind::Equipment
                && self.base.shown_category.get()
                    != NeuroNetInventoryBase::get_category_archetype_id(archetype_id)
            {
                continue;
            }
            if mode == DealerKind::Commodities
                && locations.current_base.get() != BaseId::none()
                && market.get_price(GoodList::get_good_id(archetype_id)) == 0.0
            {
                continue;
            }
            if row == self.base.selected_row.get() {
                return good_id;
            }
            row += 1;
        }
        GoodId::none()
    }
    pub fn get_buy_count(&self, good: GoodId, reason: &mut NeuroNetDealerBuyLimit) -> i32 {
        *reason = NeuroNetDealerBuyLimit::BuyAllowed;
        if Player::ship_archetype() == ArchetypeId::none() {
            *reason = NeuroNetDealerBuyLimit::BuyNoShip;
            return 0;
        }
        if good == GoodId::none() {
            return 0;
        }

        let locations = LocationController::instance();
        let market = locations.require_market(locations.current_base.get());
        let Some(stock) = market.find_good(good) else {
            return 0;
        };
        if stock.count.get() <= 0 {
            return 0;
        }
        let price = self.get_price_with_ammo(stock.entry.good_id.get()) as u32;
        let mut buy_count = (Player::cash() as u32)
            .checked_div(price)
            .map_or(stock.count.get(), |count| count as i32);
        if buy_count <= 0 {
            *reason = NeuroNetDealerBuyLimit::BuyNoMoney;
            return 0;
        }
        if let Some(inventory) = current(&self.inventory) {
            let free_hardpoint = &inventory.neuro_net_inventory_base().free_hardpoint;
            if current(free_hardpoint).value.is_empty() {
                self.update_free_hardpoint();
            }
            if !current(free_hardpoint).value.is_empty() {
                return buy_count.min(stock.count.get().min(1));
            }
        }

        let archetype_id = GoodList::get_archetype_id(stock.entry.good_id.get());
        let volume = if archetype_id != ArchetypeId::none() {
            NeuroNetInventoryBase::get_archetype_volume(archetype_id)
        } else {
            0.0
        };
        let fit = if volume != 0.0 {
            (Player::get_cargo_capacity() - Player::get_cargo_space_occupied()) / volume
        } else {
            stock.count.get() as f32
        };
        let room = FloatConversion::float_to_int(fit);
        if buy_count >= room {
            buy_count = room;
        }
        if buy_count >= stock.count.get() {
            buy_count = stock.count.get();
        }
        if buy_count < 0 {
            buy_count = 0;
        }

        let ship_limited = archetype_id == RepairItems::nanobots_id()
            || archetype_id == RepairItems::batteries_id();
        let inventory = self.required_inventory();
        let inventory = inventory.neuro_net_inventory_base();
        let shown_category = inventory.shown_category.get();
        if shown_category == InventoryCategory::Weapons
            || shown_category == InventoryCategory::Equipment
            || shown_category == InventoryCategory::Internal
        {
            if shown_category != InventoryCategory::Internal || !ship_limited {
                if buy_count > 1 {
                    buy_count = 1;
                }
            } else if let Some(ship) = Archetype::get_ship(Player::ship_archetype()) {
                if archetype_id == RepairItems::nanobots_id() {
                    buy_count = Self::limit_to_ship(
                        buy_count,
                        ship.nanobot_limit.get(),
                        &inventory.items.equipment,
                        RepairItems::nanobots_id(),
                    );
                    if buy_count <= 0 {
                        *reason = NeuroNetDealerBuyLimit::BuyNanobotLimit;
                        buy_count = 0;
                    }
                } else {
                    buy_count = Self::limit_to_ship(
                        buy_count,
                        ship.shield_battery_limit.get(),
                        &inventory.items.equipment,
                        RepairItems::batteries_id(),
                    );
                    if buy_count <= 0 {
                        *reason = NeuroNetDealerBuyLimit::BuyBatteryLimit;
                        buy_count = 0;
                    }
                }
            }
        }
        if shown_category == InventoryCategory::Ammo
            && *reason == NeuroNetDealerBuyLimit::BuyAllowed
        {
            let mut ammo_room = GameConstants::max_player_ammo();
            if let Some(held) = inventory
                .items
                .equipment
                .find_matching_cargo(archetype_id, 0, 1.0)
            {
                ammo_room -= held.count.get();
            }
            if buy_count > ammo_room {
                buy_count = ammo_room;
            }
            if buy_count <= 0 {
                *reason = NeuroNetDealerBuyLimit::BuyAmmoLimit;
                return 0;
            }
        }
        if *reason == NeuroNetDealerBuyLimit::BuyAllowed && room <= 0 {
            *reason = NeuroNetDealerBuyLimit::BuyNoRoom;
            return 0;
        }
        buy_count
    }
    pub fn buy_ship(&self) {
        let inventory = self.required_inventory();
        let inventory = inventory.neuro_net_inventory_base();
        let left_items_value = InventoryItems::get_items_value(
            &self.base.items.equipment,
            self.base.items.owner_mark,
            Some(&inventory.opening_equipment),
        );
        let taken_items_value = InventoryItems::get_items_value(
            &inventory.items.equipment,
            inventory.items.owner_mark,
            Some(&inventory.opening_equipment),
        );
        let cost = self.hull_price.get() - self.trade_in_value.get() - left_items_value
            + taken_items_value;
        if Player::cash() < cost {
            Messaging::say(NeuroNetInventoryBase::voice_line(Some("not_enough_money")));
            return;
        }

        let equipment = EquipmentItemList::duplicate(&inventory.items.equipment);
        let ship = self.base.items.ship_archetype_id.get();
        let mut groups = Player::collision_groups();
        for group in &mut groups {
            group.health = 1.0;
        }
        Player::request_collision_groups(&groups);
        self.base.items.reset();
        inventory.items.reset();
        Player::request_set_cash(Player::cash() - cost);
        Player::request_equipment(&equipment);
        Player::request_ship_archetype(ship);
        Player::request_hull_status(1.0);
        NavBar::set_repair_disabled(true);
        WeaponGroups::instance().clear();
        KeyMap::send_event(UserCommand::InventoryClose, false);
        Messaging::say(NeuroNetInventoryBase::voice_line(Some(
            "ship_purchase_complete",
        )));
    }
    pub fn show_package(&self, good: GoodId) {
        if self.mode.get() != DealerKind::Ships {
            return;
        }

        self.base.items.ship_archetype_id.set(ArchetypeId::none());
        self.base.shown_category.set(
            self.required_inventory()
                .neuro_net_inventory_base()
                .shown_category
                .get(),
        );
        let Some(package) = GoodList::find_by_id(good) else {
            return;
        };
        let hull = GoodList::require(package.hull_good_id.get());
        self.base
            .items
            .ship_archetype_id
            .set(hull.ship_archetype_id.get());
        self.base.items.set_ship(&package.loadout, false);
        let locations = LocationController::instance();
        if let Some(market) = locations.get_market(locations.current_base.get()) {
            self.hull_price.set(FloatConversion::float_to_int(
                market.get_price(hull.good_id.get()),
            ));
        }
    }
    pub fn limit_to_ship(
        count: i32,
        limit: i32,
        equipment: &Rc<EquipmentItemList>,
        archetype_id: ArchetypeId,
    ) -> i32 {
        let held_count = equipment
            .find_matching_cargo(archetype_id, 0, 1.0)
            .map_or(0, |held| held.count.get());
        if count > limit - held_count && limit >= 0 {
            limit - held_count
        } else {
            count
        }
    }
}

impl LinkTree<dyn Window3D> for NeuroNetDealer {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetDealer {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::screens::neuro_net_inventory_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::screens::neuro_net_inventory_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::screens::neuro_net_inventory_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        type Limit = NeuroNetDealerBuyLimit;
        type Inventory = NeuroNetInventoryBase;
        if let Some(inventory) = current(&self.inventory) {
            self.window3_d_base()
                .visible
                .set(inventory.window3_d_base().visible.get());
            let inventory = inventory.neuro_net_inventory_base();
            if current(&inventory.panes).is_none() {
                *inventory.panes.borrow_mut() = current(&self.base.panes);
            }
        }
        self.update_own();
        if !self.window3_d_base().active.get() {
            return;
        }

        let mode = self.mode.get();
        match mode {
            DealerKind::Commodities | DealerKind::Equipment => self.list_goods(),
            DealerKind::Ships => {
                self.fill_list(&self.base.items.equipment, false);
                if let Some(item) = self.get_selected_item() {
                    self.show_information(item.get_archetype_id(), StringId::None);
                }
            }
            DealerKind::None => {}
        }
        let controls = self.controls();
        controls.message_text.hide();

        let inventory_window = self.required_inventory();
        let inventory = inventory_window.neuro_net_inventory_base();
        let dealer_good_chosen = self.base.selected_row.get() != -1;
        let mut player_item_chosen = inventory_window.get_selected_item().is_some();
        let mut any_chosen = dealer_good_chosen || player_item_chosen;
        if self.trade_in_pending.get() {
            any_chosen = false;
            player_item_chosen = false;
        }
        let transfer = |slot: i32| &controls.transfer_row[slot as usize];
        controls.welcome_text.set_shown(!any_chosen);
        controls.welcome_line.set_shown(!any_chosen);
        controls.welcome_help.set_shown(!any_chosen);
        controls.buy_text.set_shown(dealer_good_chosen);
        controls.buy_arrow.set_shown(dealer_good_chosen);
        controls.sell_text.set_shown(player_item_chosen);
        controls.sell_arrow.set_shown(player_item_chosen);
        controls.trade_button.set_shown(any_chosen);
        transfer(Inventory::TRANSFER_BUTTON_SLOT).set_shown(any_chosen);
        transfer(Inventory::TRANSFER_VIEW_SLOT).set_shown(any_chosen);
        transfer(Inventory::TRANSFER_MESH_SLOT).set_shown(any_chosen);
        transfer(Inventory::TRANSFER_NAME_SLOT).set_shown(any_chosen);
        controls.transfer_quantity.set_shown(any_chosen);
        transfer(Inventory::TRANSFER_HEALTH_SLOT).set_shown(player_item_chosen);
        transfer(Inventory::TRANSFER_PRICE_SLOT).set_shown(any_chosen);
        if mode != DealerKind::Commodities {
            transfer(Inventory::TRANSFER_DEAL_SLOT).hide();
        } else {
            transfer(Inventory::TRANSFER_DEAL_SLOT).set_shown(any_chosen);
            let sound = if dealer_good_chosen {
                InterfaceSoundId::BuyCommodity
            } else {
                InterfaceSoundId::SelectItem
            };
            cast_window_to::<WireButtonControlBase>(&controls.trade_button)
                .wire_static_control_base()
                .interface_sound_id
                .set(sound);
        }
        controls.quantity_prompt.set_shown(any_chosen);
        controls.quantity_slider.set_shown(any_chosen);
        controls.quantity_text.set_shown(any_chosen);
        controls.quantity_price.set_shown(any_chosen);
        controls.quantity_total.set_shown(any_chosen);
        controls.transfer_price.set_shown(any_chosen);
        controls.quantity_total_text.set_shown(any_chosen);
        controls.quantity_edit.set_shown(any_chosen);
        controls.plus_minus.set_shown(any_chosen);
        if mode == DealerKind::Ships {
            controls.trade_button.set_tool_tip(Self::IDS_TRANSFER_TIP);
        } else if dealer_good_chosen {
            controls.trade_button.set_tool_tip(Self::IDS_PURCHASE_TIP);
        } else {
            controls.trade_button.set_tool_tip(Self::IDS_SELL_TIP);
        }
        controls.plus_minus.replace_text_ids(if dealer_good_chosen {
            Self::IDS_MINUS
        } else {
            Self::IDS_PLUS
        });

        if self.none_chosen.get() == any_chosen {
            self.none_chosen.set(!any_chosen);
            self.quantity.set(
                inventory_window
                    .get_selected_item()
                    .map_or(1, |item| item.count.get()),
            );
            controls
                .quantity_slider
                .set_scroll_position(self.quantity.get());
            self.show_quantity();
        }

        let mut buyable_count = 0;
        if any_chosen {
            let mut formatted = String::new();
            Inventory::format_number(
                &mut formatted,
                self.base.chosen_price.get(),
                Inventory::IDS_CURRENCY_SYMBOL,
            );
            self.base.set_scratch_text(formatted.clone());
            controls.transfer_price.replace_text(Some(&formatted));
            if self.quantity.get() == 0 {
                self.quantity.set(1);
                self.show_quantity();
            }
            if self.base.selected_row.get() != -1 {
                let mut required_level = 0.0;
                buyable_count = self.base.chosen_count.get();
                let mut reason = Limit::BuyAllowed;
                if mode != DealerKind::Ships {
                    let good = self.get_chosen_good();
                    buyable_count = self.get_buy_count(good, &mut reason);
                    let locations = LocationController::instance();
                    if (reason == Limit::BuyAllowed || reason == Limit::BuyNoMoney)
                        && locations.current_base.get() != BaseId::none()
                        && let Some(market) = locations.get_market(locations.current_base.get())
                    {
                        required_level = market.get_required_level(good);
                        let level = Player::rank_level() as i32;
                        let required_reputation = market.get_required_reputation(good);
                        if GameMode::is_single_player()
                            && (0..999).contains(&level)
                            && (level as f32) < required_level
                        {
                            reason = Limit::BuyLowRank;
                            buyable_count = 0;
                        } else if self.reputation.get() < required_reputation {
                            reason = Limit::BuyLowReputation;
                            buyable_count = 0;
                        }
                        if inventory.shown_category.get() == InventoryCategory::Weapons
                            || inventory.shown_category.get() == InventoryCategory::Equipment
                        {
                            if inventory
                                .items
                                .required_ship_view()
                                .find_free_hardpoint_good(good, true)
                                .is_none()
                            {
                                reason = Limit::BuyNoHardpoint;
                                buyable_count = 0;
                            } else if buyable_count > 0
                                && inventory
                                    .items
                                    .required_ship_view()
                                    .find_free_hardpoint_good(good, false)
                                    .is_none()
                            {
                                reason = Limit::BuyNoFreeHardpoint;
                                buyable_count = 0;
                            }
                        }
                    }
                } else if let Some(item) = self.get_selected_item() {
                    let archetype_id = item.get_archetype_id();
                    if archetype_id != ArchetypeId::none() {
                        let volume = Inventory::get_archetype_volume(archetype_id);
                        if volume > 0.0 {
                            let mut capacity = 0.0;
                            let mut used = 0.0;
                            inventory.items.get_cargo(&mut capacity, &mut used);
                            let room = FloatConversion::float_to_int((capacity - used) / volume);
                            if buyable_count >= room {
                                buyable_count = room;
                            }
                            if buyable_count == 0 {
                                reason = Limit::BuyHoldFull;
                            }
                        }
                    }
                    if (archetype_id == RepairItems::nanobots_id()
                        || archetype_id == RepairItems::batteries_id())
                        && let Some(ship) =
                            Archetype::get_ship(inventory.items.ship_archetype_id.get())
                    {
                        let (limit, limit_reason) = if archetype_id == RepairItems::nanobots_id() {
                            (ship.nanobot_limit.get(), Limit::BuyNanobotLimit)
                        } else {
                            (ship.shield_battery_limit.get(), Limit::BuyBatteryLimit)
                        };
                        buyable_count = Self::limit_to_ship(
                            buyable_count,
                            limit,
                            &inventory.items.equipment,
                            archetype_id,
                        );
                        if buyable_count <= 0 {
                            buyable_count = 0;
                            reason = limit_reason;
                        }
                    }
                }

                if buyable_count == 0 {
                    match reason {
                        Limit::BuyAllowed => {}
                        Limit::BuyHoldFull => {
                            self.show_message(Self::IDS_NO_CARGO_SPACE_TO_MOVE, 0)
                        }
                        Limit::BuyNoRoom => self.show_message(Self::IDS_NO_CARGO_SPACE_TO_BUY, 0),
                        Limit::BuyNoMoney => self.show_message(Self::IDS_NOT_ENOUGH_CREDITS, 0),
                        Limit::BuyNoShip => self.show_message(Self::IDS_NO_SHIP_TO_BUY_FOR, 0),
                        Limit::BuyLowReputation => {
                            self.show_message(NeuroNetShipTrader::IDS_RANK_TOO_LOW, 0)
                        }
                        Limit::BuyLowRank => self.show_message(
                            NeuroNetShipTrader::IDS_LEVEL_NEEDED,
                            FloatConversion::float_to_int(required_level),
                        ),
                        Limit::BuyNoHardpoint => self.show_message(Self::IDS_NO_HARDPOINT, 0),
                        Limit::BuyNoFreeHardpoint => {
                            self.show_message(Self::IDS_NO_FREE_HARDPOINT, 0)
                        }
                        Limit::BuyNanobotLimit => self.show_message(Self::IDS_NANOBOTS_FULL, 0),
                        Limit::BuyBatteryLimit => self.show_message(Self::IDS_BATTERIES_FULL, 0),
                        Limit::BuyAmmoLimit => self.show_message(Self::IDS_AMMO_FULL, 0),
                    }
                } else {
                    controls.quantity_slider.set_scroll_range(1, buyable_count);
                    if self.quantity.get() > buyable_count {
                        self.quantity.set(buyable_count);
                        controls.quantity_slider.set_scroll_position(buyable_count);
                        self.show_quantity();
                    }
                }
                self.base.set_scratch_text(buyable_count.to_string());
                controls
                    .transfer_quantity
                    .replace_text(Some(&buyable_count.to_string()));
                if buyable_count > 1 {
                    controls.quantity_edit.start_editing(8);
                    controls.quantity_prompt.show();
                } else {
                    controls.quantity_edit.stop_editing();
                    controls.quantity_prompt.hide();
                }
                if self.is_engine_chosen() && mode == DealerKind::Ships {
                    self.show_message(Self::IDS_CANNOT_TRANSFER_ENGINES, 0);
                }
            } else {
                let chosen_count = self.base.chosen_count.get();
                controls.quantity_slider.set_scroll_range(1, chosen_count);
                if (mode == DealerKind::Commodities || mode == DealerKind::Equipment)
                    && inventory_window
                        .get_selected_item()
                        .is_some_and(|item| item.temporary.get())
                {
                    self.show_message(Self::IDS_CANNOT_SELL_MISSION_CARGO, 0);
                }
                if self.is_engine_chosen() {
                    self.show_message(
                        if mode != DealerKind::Ships {
                            Self::IDS_CANNOT_SELL_ENGINE
                        } else {
                            Self::IDS_CANNOT_TRANSFER_ENGINES
                        },
                        0,
                    );
                }
                self.base.set_scratch_text(chosen_count.to_string());
                controls
                    .transfer_quantity
                    .replace_text(Some(&chosen_count.to_string()));
                if chosen_count > 1 {
                    controls.quantity_edit.start_editing(8);
                } else {
                    controls.quantity_edit.stop_editing();
                }
            }
            let mut total = String::new();
            Inventory::format_number(
                &mut total,
                self.quantity
                    .get()
                    .wrapping_mul(self.base.chosen_price.get()),
                Inventory::IDS_CURRENCY_SYMBOL,
            );
            self.base.set_scratch_text(total.clone());
            controls.quantity_total_text.replace_text(Some(&total));
        }

        if mode == DealerKind::Ships {
            if self.base.selected_row.get() == -1 && inventory.selected_row.get() == -1 {
                controls.welcome_help.show();
            } else {
                controls.welcome_help.hide();
            }
            let left_items_value = InventoryItems::get_items_value(
                &self.base.items.equipment,
                self.base.items.owner_mark,
                Some(&inventory.opening_equipment),
            );
            let taken_items_value = InventoryItems::get_items_value(
                &inventory.items.equipment,
                inventory.items.owner_mark,
                Some(&inventory.opening_equipment),
            );
            let mut cost = self.hull_price.get() - left_items_value + taken_items_value;
            if cost < 0 {
                cost = 0;
            }
            let mut cost_text = String::new();
            Inventory::format_number(&mut cost_text, cost, Self::IDS_SHIP_PRICE);
            self.base.set_scratch_text(cost_text.clone());
            if let Some(ship_price) = &controls.ship_price {
                ship_price.replace_text(Some(&cost_text));
            }
            let mut price = self.hull_price.get() - self.trade_in_value.get() - left_items_value
                + taken_items_value;
            if let Some(ship_buy_problem) = controls
                .ship_buy_problem
                .as_ref()
                .filter(|_| price > Player::cash())
            {
                controls.required_continue_button().hide();
                controls.required_continue_text().hide();
                price -= Player::cash();
                let mut price_text = String::new();
                Inventory::format_number(&mut price_text, price, Inventory::IDS_CURRENCY_SYMBOL);
                self.base.set_scratch_text(price_text.clone());
                let pattern =
                    ResourceStrings::load(Self::IDS_NEED_MORE_CREDITS, NeuroNet::BUFFER_SIZE);
                ship_buy_problem.replace_text(Some(&ResourceFormat::format_wide(
                    &pattern,
                    &[price_text.into()],
                )));
            } else {
                controls.required_continue_button().show();
                controls.required_continue_text().show();
                if let Some(ship_buy_problem) = &controls.ship_buy_problem {
                    ship_buy_problem.replace_text_ids(StringId::None);
                }
            }
        }

        if inventory.traded.get() {
            controls.trade_button.hide();
            controls.buy_text.hide();
            controls.buy_arrow.hide();
            controls.sell_text.hide();
            controls.sell_arrow.hide();
        }
        if inventory.bought_cargo.get() || inventory.bought_mountable.get() {
            controls.message_text.replace_text_ids(StringId::None);
        }
        if inventory.bought_cargo_listed.get() {
            inventory.bought_cargo_listed.set(false);
            if self.base.selected_row.get() != -1 && mode != DealerKind::Ships {
                let good = self.get_chosen_good();
                if buyable_count == 0 && good == inventory.last_bought_good_id.get() {
                    self.deselect();
                    controls.message_text.replace_text_ids(StringId::None);
                }
            }
        }
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::screens::neuro_net_inventory_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::screens::neuro_net_inventory_draw(self)
    }
}

impl WindowControl for NeuroNetDealer {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn on_edit_changed(&self, text: Option<&str>) {
        let controls = self.controls();
        let Some(text) = text else {
            controls.quantity_slider.set_scroll_position(1);
            return;
        };
        let mut typed_count = 1;
        NeuroNetInventoryBase::scan_integer(text, &mut typed_count);
        let chosen_count = self.base.chosen_count.get();
        if typed_count >= 1 && typed_count <= chosen_count {
            self.quantity.set(typed_count);
        } else if typed_count < 1 {
            self.quantity.set(1);
        } else {
            self.quantity.set(chosen_count);
        }
        let quantity_text = self.quantity.get().to_string();
        self.base.set_scratch_text(quantity_text.clone());
        if !eq_ignore_case(text, &quantity_text) {
            controls.quantity_edit.replace_text(Some(&quantity_text));
        }
        controls
            .quantity_slider
            .set_scroll_position(self.quantity.get());
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        match message {
            ControlNotification::MouseEnter | ControlNotification::MouseLeave => {
                neuro_net_inventory_handle_message(self, message, sender, value)
            }

            ControlNotification::ScrollChanged => {
                if same_object(sender, current(&self.base.scroll_bar).as_ref()) {
                    self.base.first_shown_row.set(value as u32);
                    return false;
                }
                if !same_object(sender, Some(&self.controls().quantity_slider)) {
                    return false;
                }
                self.quantity.set(value.max(0));
                self.show_quantity();
                false
            }

            ControlNotification::StaticClicked | ControlNotification::Clicked => {
                if same_object(sender, current(&self.base.close_button).as_ref()) {
                    NeuroNet::close_window();
                    return true;
                }
                let controls = self.controls();
                if same_object(sender, controls.back_button.as_ref()) {
                    NeuroNet::close_window();
                    NavBar::select_entry_of_behavior(HotspotBehavior::StartShipDealer);
                    return true;
                }
                if same_object(sender, controls.continue_button.as_ref())
                    && current(&self.inventory).is_some()
                {
                    if Player::ship_archetype() == ArchetypeId::none() {
                        NeuroNet::close_window();
                        return true;
                    }
                    if !self.trade_in_pending.get() {
                        self.buy_ship();
                    }
                    return true;
                }
                if same_object(sender, Some(&controls.trade_button)) {
                    let inventory = self.required_inventory();
                    if self.mode.get() == DealerKind::Ships {
                        if self.base.selected_row.get() != -1 {
                            inventory.take_dealer_item();
                        } else if let Some(item) = inventory.get_selected_item()
                            && let Some(dealer) = inventory.neuro_net_inventory_base().dealer()
                            && dealer.quantity.get() != 0
                        {
                            let count = dealer.quantity.get();
                            item.equipped.set(false);
                            if dealer.base.items.add(Some(&item), count, true) {
                                inventory
                                    .neuro_net_inventory_base()
                                    .items
                                    .remove(&item, count);
                            }
                            inventory.deselect();
                            *inventory
                                .neuro_net_inventory_base()
                                .selected_item
                                .borrow_mut() = None;
                            *dealer.base.selected_item.borrow_mut() = None;
                        }
                    } else if self.base.selected_row.get() != -1 {
                        inventory.buy(self.quantity.get() as u32);
                        inventory
                            .neuro_net_inventory_base()
                            .free_hardpoint
                            .borrow_mut()
                            .clear();
                    } else {
                        inventory.sell(self.quantity.get() as u32);
                    }
                    self.quantity.set(1);
                    controls.quantity_slider.set_scroll_position(1);
                    self.show_quantity();
                    return true;
                }

                for row_index in 0..NeuroNetInventoryBase::ROWS_PER_PAGE {
                    if same_object(sender, element(&self.base.row_buttons, row_index).as_ref())
                        || same_object(sender, element(&self.base.row_views, row_index).as_ref())
                        || same_object(sender, element(&self.base.row_deals, row_index).as_ref())
                    {
                        self.choose_row(row_index);
                        self.base.show_ship.set(false);
                        if let Some(inventory) = current(&self.inventory) {
                            inventory.deselect();
                        }
                    }
                }
                if let Some(category) = tab_category(&self.base, sender) {
                    self.select_category(category, true);
                    if let Some(inventory) = current(&self.inventory) {
                        inventory.select_category(self.base.shown_category.get(), true);
                    }
                } else if same_object(
                    sender,
                    current(&self.base.items.information_button).as_ref(),
                ) {
                    self.choose_row(-1);
                    self.base.show_ship.set(true);
                }
                false
            }
            _ => false,
        }
    }
}

impl NeuroNetInventory for NeuroNetDealer {
    fn neuro_net_inventory_base(&self) -> &NeuroNetInventoryBase {
        &self.base
    }
    fn neuro_net_inventory_rc(&self) -> Rc<dyn NeuroNetInventory> {
        self.rc()
    }
    fn create_controls(&self) {
        self.set_controls(NeuroNetDealerControlSet::new(&self.rc()));
    }
}

impl IDataViewOwner for NeuroNetDealer {}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NeuroNetDealerBuyLimit {
    #[default]
    BuyAllowed = 0,
    BuyNoRoom = 1,
    BuyNoMoney = 2,
    BuyNoShip = 3,
    BuyHoldFull = 4,
    BuyLowRank = 5,
    BuyLowReputation = 6,
    BuyNoHardpoint = 7,
    BuyNoFreeHardpoint = 8,
    BuyNanobotLimit = 9,
    BuyBatteryLimit = 10,
    BuyAmmoLimit = 11,
}

pub struct NeuroNetDealerControlSet {
    pub this: Weak<Self>,
    pub welcome_text: Rc<dyn WindowControl>,
    pub welcome_line: Rc<dyn WindowControl>,
    pub welcome_help: Rc<dyn WindowControl>,
    pub buy_text: Rc<dyn WindowControl>,
    pub buy_arrow: Rc<dyn WindowControl>,
    pub sell_text: Rc<dyn WindowControl>,
    pub sell_arrow: Rc<dyn WindowControl>,
    pub trade_button: Rc<dyn WindowControl>,
    pub transfer_row: Vec<Rc<dyn WindowControl>>,
    pub transfer_quantity: Rc<dyn WindowControl>,
    pub transfer_price: Rc<dyn WindowControl>,
    pub quantity_prompt: Rc<dyn WindowControl>,
    pub quantity_slider: Rc<dyn WindowControl>,
    pub quantity_text: Rc<dyn WindowControl>,
    pub quantity_price: Rc<dyn WindowControl>,
    pub quantity_total: Rc<dyn WindowControl>,
    pub quantity_total_text: Rc<dyn WindowControl>,
    pub quantity_edit: Rc<EditControl>,
    pub message_text: Rc<dyn WindowControl>,
    pub plus_minus: Rc<dyn WindowControl>,
    pub continue_button: Option<Rc<dyn WindowControl>>,
    pub continue_text: Option<Rc<dyn WindowControl>>,
    pub ship_buy_problem: Option<Rc<dyn WindowControl>>,
    pub back_button: Option<Rc<dyn WindowControl>>,
    pub ship_price: Option<Rc<dyn WindowControl>>,
}

impl NeuroNetDealerControlSet {
    pub fn new(window: &Rc<NeuroNetDealer>) -> Rc<Self> {
        let mut price_offset_x = 0.025;
        let origin_x = 0.836;
        let transfer_x = 0.435;
        let transfer_y = -0.04;
        if window.mode.get() == DealerKind::Commodities {
            price_offset_x = 0.0;
        }
        window.create_text(
            Some("PlayerTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(origin_x + 0.219, -0.039, 0.0),
                hardpoint: None,
                width: 0.394,
                height: 0.03,
                ids: NeuroNetDealer::IDS_DEALER_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        for row_index in 0..NeuroNetInventoryBase::ROWS_PER_PAGE {
            let row = row_index + 1;
            let row_offset = row_index as f32 * -0.068;
            let name = format!("ItemButton{row}");
            window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_item_select"),
                    position: Vector::new(origin_x + 0.067, row_offset - 0.131, 0.0),
                    size: Vector::new(0.035, 0.0335, 0.0),
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            );
            let name = format!("ItemView0{row}");
            window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_item_select"),
                    position: Vector::new(origin_x + 0.248, row_offset - 0.131, 0.0),
                    size: Vector::new(0.138, 0.034, 0.0),
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            );
            let name = format!("ItemMesh{row}");
            window.create_static(
                Some(&name),
                StaticSpec {
                    model: Some("equipment\\models\\weapons\\li_rad_launcher.cmp"),
                    position: Vector::new(origin_x + 0.067, row_offset - 0.131, 0.0),
                    hardpoint: None,
                    size: Vector::new(0.036, 0.041, 0.0),
                    z_enable: false,
                    z_clear: false,
                    no_mesh_render: false,
                    no_wire_render: true,
                    no_coloring: true,
                    render_to_window: true,
                    force_radius: 0x50,
                },
            );
            let name = format!("ItemName0{row}");
            window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(origin_x + 0.256, row_offset - 0.118, 0.0),
                    hardpoint: None,
                    width: 0.27,
                    height: 0.04,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                false,
            );
            let name = format!("ItemQuantity0{row}");
            window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(origin_x + 0.174, row_offset - 0.148, 0.0),
                    hardpoint: None,
                    width: 0.1,
                    height: 0.04,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: NeuroNetInventoryBase::IDS_QUANTITY_TIP,
                },
                false,
            );
            let name = format!("ItemPrice0{row}");
            window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(
                        price_offset_x + (origin_x + 0.293),
                        row_offset - 0.152,
                        0.0,
                    ),
                    hardpoint: None,
                    width: 0.12,
                    height: 0.04,
                    ids: NeuroNetInventoryBase::IDS_UNIT_SELL_PRICE,
                    justification: TextAlignment::Far,
                    tool_tip: NeuroNetInventoryBase::IDS_UNIT_SELL_PRICE,
                },
                false,
            );
            if window.mode.get() == DealerKind::Commodities {
                let name = format!("ItemGoodDeal0{row}");
                window.create_static(
                    Some(&name),
                    StaticSpec {
                        model: Some("Interface\\NeuroNet\\Inventory\\INV_green_square.3db"),
                        position: Vector::new(origin_x + 0.365, row_offset - 0.148, 0.0001),
                        hardpoint: None,
                        size: Vector::new(0.012, 0.012, 0.0),
                        z_enable: false,
                        z_clear: false,
                        no_mesh_render: false,
                        no_wire_render: true,
                        no_coloring: false,
                        render_to_window: false,
                        force_radius: 0,
                    },
                );
            }
        }
        window.create_rich_text(
            Some("InfoCard_Info"),
            1.09,
            0.255,
            Vector::new(0.09, -0.537, 0.0),
            true,
        );
        let facts = window.create_rich_text(
            Some("InfoCard_Facts"),
            0.5,
            0.265,
            Vector::new(0.09, -0.537, 0.0),
            true,
        );
        facts.hide();
        let statistic_names = window.create_rich_text(
            Some("InfoCard_Stats"),
            0.29,
            0.265,
            Vector::new(0.69, -0.537, 0.0),
            true,
        );
        statistic_names.hide();
        let statistic_values = window.create_rich_text(
            Some("InfoCard_Values"),
            0.17,
            0.265,
            Vector::new(0.99, -0.537, 0.0),
            true,
        );
        statistic_values.hide();
        *window.base.panes.borrow_mut() = Some(NeuroNetInventoryInformationPanes::new(
            &facts,
            &statistic_names,
            &statistic_values,
        ));
        window.create_scroll(
            Some("Inventory_Scroll"),
            Vector::new(origin_x + 0.3989, -0.099, 0.0),
            0.019,
            0.335,
            ScrollRange {
                first: 0,
                last: NeuroNetInventoryBase::ROWS_PER_PAGE,
                page: NeuroNetInventoryBase::ROWS_PER_PAGE,
            },
            false,
        );
        let close_button = window.create_button_control(
            Some("Inventory_Close"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(1.251, -0.04, 0.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        *window.base.close_button.borrow_mut() = Some(close_button);
        let welcome_text = window.create_text(
            Some("WelcomeText"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(0.645, -0.05, 0.0),
                hardpoint: None,
                width: 0.37,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        welcome_text.block().set_wrap(true);
        let mut line_y = -0.143;
        let mut help_y = -0.2;
        if window.mode.get() == DealerKind::Ships {
            help_y = -0.131;
            line_y = -0.072;
        }
        let welcome_line = window.create_static(
            Some("WelcomeLine"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\partitionline.3db"),
                position: Vector::new(0.643, line_y, 0.0),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let (dealer_kind, help_ids) = match window.mode.get() {
            DealerKind::Commodities => (
                ResourceStrings::load(NeuroNetDealer::IDS_COMMODITY_TRADER, 64),
                NeuroNetDealer::IDS_COMMODITY_HELP,
            ),
            DealerKind::Ships => (
                ResourceStrings::load(NeuroNetDealer::IDS_CARGO_TRANSFER, 64),
                if Player::ship_archetype() != ArchetypeId::none() {
                    NeuroNetDealer::IDS_TRANSFER_HELP
                } else {
                    NeuroNetDealer::IDS_NO_CREDITS_FOR_SHIP_HELP
                },
            ),
            DealerKind::Equipment => (
                ResourceStrings::load(NeuroNetDealer::IDS_EQUIPMENT_DEALER, 64),
                NeuroNetDealer::IDS_EQUIPMENT_HELP,
            ),
            DealerKind::None => (String::new(), StringId::None),
        };
        let welcome_help = window.create_text(
            Some("WelcomeHelp"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.657, help_y, 0.0),
                hardpoint: None,
                width: 0.35,
                height: 0.06,
                ids: help_ids,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        welcome_help.block().set_wrap(true);
        let base_name = LocationController::instance().get_base_name();
        if base_name != StringId::None {
            if window.mode.get() != DealerKind::Ships {
                let base_name_text = ResourceStrings::load(base_name, 64);
                let pattern = ResourceStrings::load(NeuroNetShipTrader::IDS_WELCOME, 63);
                let text = ResourceFormat::format_wide(
                    &pattern,
                    &[base_name_text.into(), dealer_kind.into()],
                );
                welcome_text.replace_text(Some(&to_upper_invariant(&text)));
            } else {
                welcome_text.replace_text(Some(&dealer_kind));
            }
        }
        let buy_text = window.create_text(
            Some("BuyText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(0.683, -0.081, 0.0),
                hardpoint: None,
                width: 0.164,
                height: 0.06,
                ids: NeuroNetDealer::IDS_BUY,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let buy_arrow = window.create_static(
            Some("BuyArrow"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\INV_buyarrow.3db"),
                position: Vector::new(0.563, -0.074, 0.0),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let sell_text = window.create_text(
            Some("SellText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(0.601, -0.081, 0.0),
                hardpoint: None,
                width: 0.164,
                height: 0.06,
                ids: NeuroNetDealer::IDS_SELL,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let sell_arrow = window.create_static(
            Some("SellArrow"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\INV_sellarrow.3db"),
                position: Vector::new(0.726, -0.073, 0.0),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let trade_button = window.create_button(
            Some("BuySellTradeButton"),
            WireButtonSpec {
                sound: Some("ui_item_select"),
                position: Vector::new(0.645, -0.073, 0.0),
                size: Vector::new(0.134, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetDealer::IDS_BUY,
                command: UserCommand::None,
                sides: None,
            },
        );
        let transfer_button = window.create_wire_static(
            Some("TransferItemButton"),
            Vector::new(transfer_x + 0.067, transfer_y - 0.131, 0.0),
            Vector::new(0.035, 0.0335, 0.0),
            false,
            StringId::None,
            None,
        );
        let transfer_view = window.create_wire_static(
            Some("TransferItemView"),
            Vector::new(0.683, transfer_y - 0.131, 0.0),
            Vector::new(0.138, 0.034, 0.0),
            false,
            StringId::None,
            None,
        );
        let transfer_mesh = window.create_static(
            Some("TransferItemMesh"),
            StaticSpec {
                model: Some("equipment\\models\\weapons\\li_rad_launcher.cmp"),
                position: Vector::new(transfer_x + 0.067, transfer_y - 0.131, 0.0),
                hardpoint: None,
                size: Vector::new(0.036, 0.041, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: true,
                force_radius: 0x50,
            },
        );
        let transfer_name = window.create_text(
            Some("TransferItemName"),
            TextSpec {
                font: Some("ItemName"),
                position: Vector::new(transfer_x + 0.256, transfer_y - 0.118, 0.0),
                hardpoint: None,
                width: 0.27,
                height: 0.04,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let transfer_quantity = window.create_text(
            Some("TransferItemQuantity"),
            TextSpec {
                font: Some("ItemName"),
                position: Vector::new(transfer_x + 0.174, transfer_y - 0.148, 0.0),
                hardpoint: None,
                width: 0.1,
                height: 0.04,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: NeuroNetInventoryBase::IDS_QUANTITY_TIP,
            },
            false,
        );
        let transfer_health = window.create_cargobar(
            Some("TransferItemDamage"),
            CargoBarSpec {
                model: "",
                offset: Vector::new(transfer_x + 0.067, transfer_y - 0.158, 0.001),
                hardpoint_name: None,
                mouse_size: Vector::new(0.03, 0.003, 0.0),
                label_ids: NeuroNetRepair::IDS_HEALTH_TIP,
                color: InterfaceColors::green(),
            },
        );
        transfer_health.frame.set(false);
        let transfer_item_price = window.create_text(
            Some("TransferItemPrice"),
            TextSpec {
                font: Some("ItemName"),
                position: Vector::new(
                    price_offset_x + (transfer_x + 0.293),
                    transfer_y - 0.152,
                    0.0,
                ),
                hardpoint: None,
                width: 0.12,
                height: 0.04,
                ids: NeuroNetInventoryBase::IDS_UNIT_SELL_PRICE,
                justification: TextAlignment::Far,
                tool_tip: NeuroNetInventoryBase::IDS_UNIT_SELL_PRICE,
            },
            false,
        );
        let transfer_deal = window.create_static(
            Some("TransferItemGoodDeal"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\INV_green_square.3db"),
                position: Vector::new(transfer_x + 0.365, transfer_y - 0.148, 0.001),
                hardpoint: None,
                size: Vector::new(0.012, 0.012, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        transfer_deal.window3_d_base().pick_order.set(100);
        let transfer_row: [Rc<dyn WindowControl>;
            NeuroNetInventoryBase::TRANSFER_SLOT_COUNT as usize] = [
            transfer_button,
            transfer_view,
            transfer_mesh,
            transfer_name,
            transfer_health,
            transfer_item_price,
            transfer_deal,
        ];
        let transfer_row = transfer_row.to_vec();
        *window.base.transfer_row.borrow_mut() = Some(transfer_row.clone());
        let mut prompt_y = -0.26;
        let mut total_y = -0.461;
        let mut text_y = -0.359;
        let mut slider_y = -0.28;
        let mut price_y = -0.41;
        if window.mode.get() == DealerKind::Ships {
            total_y = -0.424;
            prompt_y = -0.247;
            text_y = -0.337;
            slider_y = -0.263;
            price_y = -0.382;
        }
        let quantity_prompt = window.create_text(
            Some("QuantityPrompt"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.648, prompt_y, 0.0),
                hardpoint: None,
                width: 0.384,
                height: 0.06,
                ids: NeuroNetDealer::IDS_SELECT_QUANTITY,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let quantity_slider = window.create_scroll(
            Some("QuantitySlider"),
            Vector::new(0.494, slider_y, 0.0),
            0.314,
            0.019,
            ScrollRange {
                first: 0,
                last: NeuroNetInventoryBase::ROWS_PER_PAGE,
                page: 1,
            },
            true,
        );
        quantity_slider.ui_scroll_base().discrete.set(true);
        quantity_slider.ui_scroll_base().page.set(1.0);
        let quantity_text = window.create_text(
            Some("QuantityText"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.706, text_y, 0.0),
                hardpoint: None,
                width: 0.384,
                height: 0.06,
                ids: NeuroNetInventoryBase::IDS_QUANTITY_LABEL,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let quantity_price = window.create_text(
            Some("QuantityPrice"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.706, price_y, 0.0),
                hardpoint: None,
                width: 0.384,
                height: 0.06,
                ids: NeuroNetDealer::IDS_PRICE_LABEL,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let quantity_total = window.create_text(
            Some("QuantityTotal"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.706, total_y, 0.0),
                hardpoint: None,
                width: 0.384,
                height: 0.06,
                ids: NeuroNetDealer::IDS_TOTAL_LABEL,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let transfer_price = window.create_text(
            Some("TransferPriceText"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.864, price_y, 0.0),
                hardpoint: None,
                width: 0.384,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let quantity_total_text = window.create_text(
            Some("QuantityTotalText"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.864, total_y, 0.0),
                hardpoint: None,
                width: 0.384,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let message_text = window.create_text(
            Some("ErrorHelp"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.645, -0.072, 0.0),
                hardpoint: None,
                width: 0.352,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        message_text.block().set_wrap(true);
        let white = Rgba::new_u8_u8_u8_u8(0xFF, 0xFF, 0xFF, 0xFF);
        message_text.set_custom_color(white, true);
        let plus_minus = window.create_text(
            Some("PlusMinus"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.677, total_y, 0.0),
                hardpoint: None,
                width: 0.05,
                height: 0.06,
                ids: NeuroNetDealer::IDS_PLUS,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let quantity_edit = window.create_edit(
            Some("QuantityEdit"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.864, text_y, 0.0),
                hardpoint: None,
                width: 0.384,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
        );
        quantity_edit.start_editing(8);
        quantity_edit.set_digits_only();
        let mut continue_button: Option<Rc<dyn WindowControl>> = None;
        let mut continue_text: Option<Rc<dyn WindowControl>> = None;
        let mut ship_buy_problem: Option<Rc<dyn WindowControl>> = None;
        let mut back_button: Option<Rc<dyn WindowControl>> = None;
        let mut ship_price: Option<Rc<dyn WindowControl>> = None;
        if window.mode.get() == DealerKind::Ships {
            window.trade_in_pending.set(true);
            continue_button = Some(window.create_button(
                Some("ContinueButton"),
                WireButtonSpec {
                    sound: Some("ui_item_select"),
                    position: Vector::new(0.645, -0.473, 0.0),
                    size: Vector::new(0.134, 0.026, 0.0),
                    white: false,
                    tool_tip: NeuroNetDealer::IDS_PROCEED_TO_TRANSFER_TIP,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            continue_text = Some(window.create_text(
                Some("ContinueText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: Vector::new(0.643, -0.4816, 0.0),
                    hardpoint: None,
                    width: 0.265,
                    height: 0.06,
                    ids: NeuroNetDealer::IDS_CONTINUE,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            ));
            if Player::ship_archetype() != ArchetypeId::none() {
                back_button = Some(window.create_button_control(
                    Some("BackToShipDealer"),
                    ButtonSpec {
                        model: Some("Interface\\neuronet\\inventory\\INV_goback.3db"),
                        toggled_model: None,
                        sound: Some("ui_select_item"),
                        event_name: None,
                        offset: Vector::new(1.21, -0.04, 0.0),
                        hardpoint: None,
                        size: Vector::new(0.02, 0.02, 0.0),
                        no_mesh_render: false,
                        no_color_change: false,
                        tool_tip: NeuroNetDealer::IDS_BACK_TO_SHIPS_TIP,
                        toggled_tool_tip: StringId::None,
                    },
                    UserCommand::None,
                ));
                ship_price = Some(window.create_text(
                    Some("ShipDealerShipPrice"),
                    TextSpec {
                        font: Some("SubHeader"),
                        position: Vector::new(1.051, -0.072, 0.0),
                        hardpoint: None,
                        width: 0.403,
                        height: 0.03,
                        ids: NeuroNetDealer::IDS_SHIP_PRICE,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    false,
                ));
                let problem = window.create_text(
                    Some("ShipBuyProblem"),
                    TextSpec {
                        font: Some("SubHeader"),
                        position: Vector::new(0.474, -0.431, 0.0),
                        hardpoint: None,
                        width: 0.36,
                        height: 0.06,
                        ids: StringId::None,
                        justification: TextAlignment::Near,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                problem.block().set_wrap(true);
                problem.set_custom_color(white, true);
                ship_buy_problem = Some(problem);
            }
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            welcome_text,
            welcome_line,
            welcome_help,
            buy_text,
            buy_arrow,
            sell_text,
            sell_arrow,
            trade_button,
            transfer_row,
            transfer_quantity,
            transfer_price,
            quantity_prompt,
            quantity_slider,
            quantity_text,
            quantity_price,
            quantity_total,
            quantity_total_text,
            quantity_edit,
            message_text,
            plus_minus,
            continue_button,
            continue_text,
            ship_buy_problem,
            back_button,
            ship_price,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_continue_button(&self) -> Rc<dyn WindowControl> {
        self.continue_button
            .clone()
            .expect("The dealer has no continue button.")
    }
    pub fn required_continue_text(&self) -> Rc<dyn WindowControl> {
        self.continue_text
            .clone()
            .expect("The dealer has no continue text.")
    }
}

pub struct NeuroNetDealerSortedEquipment {
    pub this: Weak<Self>,
    pub good: Rc<LocationMarketGood>,
    pub equipment_class: Cell<ArchetypeClassType>,
    pub sorted_last: Cell<bool>,
    pub price: Cell<f32>,
}

impl NeuroNetDealerSortedEquipment {
    pub fn new(good: &Rc<LocationMarketGood>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            good: good.clone(),
            equipment_class: Cell::new(ArchetypeClassType::Root),
            sorted_last: Cell::new(false),
            price: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
