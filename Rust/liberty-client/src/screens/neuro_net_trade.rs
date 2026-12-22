use crate::ClientMain;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::Required;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::HudStatus;
use crate::flight::HudTarget;
use crate::flight::HudTargetBase;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::RepairItems;
use crate::flight::Space;
use crate::interface::ButtonControl;
use crate::interface::ButtonControlBase;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IControlOwner;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::Object3D;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
use crate::interface::ScrollControl;
use crate::interface::ScrollControlSpec;
use crate::interface::ScrollPartSpec;
use crate::interface::ScrollThumbSpec;
use crate::interface::ShipViewControl;
use crate::interface::ShipViewSpec;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowKey;
use crate::interface::WindowManager;
use crate::interface::WindowSize;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_setup;
use crate::screens::Chat;
use crate::screens::Messaging;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::screens::TradeEquipmentList;
use crate::screens::TradeEquipmentListLine;
use crate::screens::TradeListHardpoints;
use crate::screens::TradeMode;
use crate::screens::cast_window_to;
use crate::screens::current;
use crate::screens::dim_box;
use crate::screens::draw_model_instance;
use crate::screens::first_material_library;
use crate::screens::same_object;
use crate::screens::size_to_model;
use crate::screens::styled_list;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::PartName;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::CacheString;
use liberty_game::common::EquipmentItem;
use liberty_game::common::GoodList;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::Ship;
use liberty_game::common::StringId;
use liberty_game::common::TextStyle;
use liberty_game::server::TradeResult;
use liberty_platform::FloatConversion;
use liberty_platform::VirtualKey;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NEURO_NET_TRADE_OPEN_WINDOW: RefCell<Option<Rc<NeuroNetTrade>>> = RefCell::new(Default::default());
    static NEURO_NET_TRADE_INSUFFICIENT_CARGO_SPACE_LINE: Cell<u32> = Cell::new(Default::default());
    static NEURO_NET_TRADE_INSUFFICIENT_CARGO_SPACE_LINE_INITIALIZED: Cell<bool> = Cell::new(Default::default());
    static NEURO_NET_TRADE_CURSOR_SHOWN: Cell<bool> = const { Cell::new(true) };
    static NEURO_NET_TRADE_SECONDS_SINCE_CURSOR_BLINK: Cell<f32> = Cell::new(Default::default());
    static NEURO_NET_TRADE_CONTROL_COUNT: Cell<i32> = Cell::new(Default::default());
}

pub struct NeuroNetTrade {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub digit_typed: Cell<bool>,
    pub quantity: Cell<i32>,
    pub middle_mode: Cell<TradeMode>,
    pub player_cargo: Cell<f64>,
    pub other_cargo: Cell<f64>,
    pub other_hold_size: Cell<f64>,
    pub other_nanobots: Cell<i32>,
    pub other_nanobot_limit: Cell<i32>,
    pub other_batteries: Cell<i32>,
    pub other_battery_limit: Cell<i32>,
    pub nanobots_offered: Cell<i32>,
    pub batteries_offered: Cell<i32>,
    pub picked_line: RefCell<Option<Rc<TradeEquipmentListLine>>>,
    pub picked_item: RefCell<Option<Rc<EquipmentItem>>>,
    pub other_ship_id: Cell<ObjectId>,
    pub hud_target_was_open: Cell<bool>,
    pub hud_status_was_open: Cell<bool>,
    pub own_ship: RefCell<Option<Rc<Ship>>>,
    pub other_ship: RefCell<Option<Rc<Ship>>>,
    controls: RefCell<Option<Rc<NeuroNetTradeControlSet>>>,
}

impl NeuroNetTrade {
    pub fn with_open_window<R>(f: impl FnOnce(&RefCell<Option<Rc<NeuroNetTrade>>>) -> R) -> R {
        NEURO_NET_TRADE_OPEN_WINDOW.with(f)
    }
    pub fn static_insufficient_cargo_space_line() -> u32 {
        NEURO_NET_TRADE_INSUFFICIENT_CARGO_SPACE_LINE.with(Cell::get)
    }
    pub fn set_static_insufficient_cargo_space_line(value: u32) {
        NEURO_NET_TRADE_INSUFFICIENT_CARGO_SPACE_LINE.with(|cell| cell.set(value));
    }
    pub fn insufficient_cargo_space_line_initialized() -> bool {
        NEURO_NET_TRADE_INSUFFICIENT_CARGO_SPACE_LINE_INITIALIZED.with(Cell::get)
    }
    pub fn set_insufficient_cargo_space_line_initialized(value: bool) {
        NEURO_NET_TRADE_INSUFFICIENT_CARGO_SPACE_LINE_INITIALIZED.with(|cell| cell.set(value));
    }
    pub const NO_LIMIT: i32 = 50000000;
    pub const IDS_TRADE_TITLE: StringId = StringId(1876);
    pub const IDS_CARGO: StringId = StringId(1877);
    pub const IDS_ACCEPT_TRADE: StringId = StringId(1878);
    pub const IDS_GIVE: StringId = StringId(1879);
    pub const IDS_TAKE: StringId = StringId(1880);
    pub const IDS_ACCEPTED: StringId = StringId(1881);
    pub const IDS_NOT_ACCEPTED: StringId = StringId(1882);
    pub fn cursor_shown() -> bool {
        NEURO_NET_TRADE_CURSOR_SHOWN.with(Cell::get)
    }
    pub fn set_cursor_shown(value: bool) {
        NEURO_NET_TRADE_CURSOR_SHOWN.with(|cell| cell.set(value));
    }
    pub fn seconds_since_cursor_blink() -> f32 {
        NEURO_NET_TRADE_SECONDS_SINCE_CURSOR_BLINK.with(Cell::get)
    }
    pub fn set_seconds_since_cursor_blink(value: f32) {
        NEURO_NET_TRADE_SECONDS_SINCE_CURSOR_BLINK.with(|cell| cell.set(value));
    }
    pub fn control_count() -> i32 {
        NEURO_NET_TRADE_CONTROL_COUNT.with(Cell::get)
    }
    pub fn set_control_count(value: i32) {
        NEURO_NET_TRADE_CONTROL_COUNT.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        let trade = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            digit_typed: Cell::new(false),
            quantity: Cell::new(0),
            middle_mode: Cell::new(TradeMode::None),
            player_cargo: Cell::new(0.0),
            other_cargo: Cell::new(0.0),
            other_hold_size: Cell::new(0.0),
            other_nanobots: Cell::new(0),
            other_nanobot_limit: Cell::new(0),
            other_batteries: Cell::new(0),
            other_battery_limit: Cell::new(0),
            nanobots_offered: Cell::new(0),
            batteries_offered: Cell::new(0),
            picked_line: RefCell::new(None),
            picked_item: RefCell::new(None),
            other_ship_id: Cell::new(ObjectId::none()),
            hud_target_was_open: Cell::new(false),
            hud_status_was_open: Cell::new(false),
            own_ship: RefCell::new(None),
            other_ship: RefCell::new(None),
            controls: RefCell::new(None),
        });
        Self::with_open_window(|cell| cell.replace(Some(trade.clone())));
        trade
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_picked_line(&self) -> Rc<TradeEquipmentListLine> {
        current(&self.picked_line).expect("No line of the trade window is picked.")
    }
    fn required_picked_item(&self) -> Rc<EquipmentItem> {
        current(&self.picked_item).expect("No item of the trade window is picked.")
    }
    fn controls(&self) -> Rc<NeuroNetTradeControlSet> {
        current(&self.controls).expect("The trade window has no controls.")
    }
    #[cfg(feature = "testing")]
    pub fn control_set(&self) -> Rc<NeuroNetTradeControlSet> {
        self.controls()
    }
    fn accept_quantity(&self, controls: &Rc<NeuroNetTradeControlSet>) {
        let server = ClientMain::server();
        let client_id = Player::client_id();
        let picked_item = self.required_picked_item();
        let mut item = Some(picked_item.clone());
        let amount = controls.quantity_slider.scroll_position.get();
        let from_offer = same_object(
            self.required_picked_line().owner().as_ref(),
            Some(&controls.player_offer_list),
        );
        if picked_item.archetype_id.get() == ArchetypeId::none() {
            if from_offer {
                if amount < picked_item.count.get() {
                    let returned_amount = picked_item.count.get() - amount;
                    if controls.player_offer_list.add_money(-returned_amount) == 0 {
                        item = None;
                    }
                    controls.player_inventory_list.add_money(returned_amount);
                    server.set_trade_money(
                        client_id,
                        controls.player_offer_list.money.count.get() as u32,
                    );
                }
            } else if amount != 0 {
                server.set_trade_money(
                    client_id,
                    (controls.player_offer_list.money.count.get() + amount) as u32,
                );
                controls.player_offer_list.add_money(amount);
                if controls.player_inventory_list.add_money(-amount) == 0 {
                    item = None;
                }
            }
        } else if from_offer {
            if amount < picked_item.count.get() {
                let returned_item = EquipmentItem::duplicate(&picked_item);
                let returned_count = returned_item.count.get() - amount;
                if returned_item.archetype_id.get() == RepairItems::batteries_id() {
                    self.batteries_offered.set(amount);
                } else if returned_item.archetype_id.get() == RepairItems::nanobots_id() {
                    self.nanobots_offered.set(amount);
                }
                if returned_count > 0 {
                    returned_item.set_count(returned_count);
                    server.remove_trade_equipment(client_id, &returned_item);
                    item = controls
                        .player_offer_list
                        .remove_item(returned_item.id.get(), returned_item.count.get());
                    controls.player_inventory_list.add_item(&returned_item);
                    self.update_cargo();
                }
            }
        } else if amount != 0 {
            let offered_item = EquipmentItem::duplicate(&picked_item);
            offered_item.set_count(amount);
            server.add_trade_equipment(client_id, &offered_item);
            if offered_item.archetype_id.get() == RepairItems::batteries_id() {
                self.batteries_offered
                    .set(self.batteries_offered.get() + amount);
            } else if offered_item.archetype_id.get() == RepairItems::nanobots_id() {
                self.nanobots_offered
                    .set(self.nanobots_offered.get() + amount);
            }
            controls.player_offer_list.add_item(&offered_item);
            item = controls
                .player_inventory_list
                .remove_item(offered_item.id.get(), offered_item.count.get());
            self.update_cargo();
        }
        self.drop_pick(item.as_ref());
    }
    pub fn set_quantity(&self, quantity: i32) {
        let controls = self.controls();
        let slider = &controls.quantity_slider;
        let mut quantity = quantity;
        if quantity > slider.max_range.get() {
            quantity = slider.max_range.get();
        } else if quantity < slider.min_range.get() {
            quantity = slider.min_range.get();
        }
        let digits = quantity.to_string();
        let mut text = String::new();
        for (digit_index, digit) in digits.char_indices() {
            if digit_index != 0 && (digits.len() - digit_index).is_multiple_of(3) {
                text.push(',');
            }
            text.push(digit);
        }
        controls.quantity_text.replace_text(Some(&text));
        self.quantity.set(quantity);
    }
    pub fn set_mode(&self, mode: TradeMode) {
        let controls = self.controls();
        let typed = mode == TradeMode::QuantityTyped;
        let mode = if typed { TradeMode::Quantity } else { mode };
        self.middle_mode.set(mode);
        match mode {
            TradeMode::None => {
                controls.title_frame.hide();
                controls.title_arrow.hide();
                controls.title_text.hide();
                controls.quantity_item_line.hide();
                controls.quantity_title.hide();
                controls.quantity_frame.hide();
                controls.quantity_accept.hide();
                controls.quantity_reject.hide();
                controls.quantity_text.hide();
                controls.quantity_slider.hide();
                controls.player_offer_list.hide();
                controls.accept_trade_button.hide();
                controls.accept_trade_text.hide();
            }

            TradeMode::Offers => {
                controls.title_frame.hide();
                controls.title_arrow.show();
                controls.title_text.show();
                controls.quantity_item_line.hide();
                controls.quantity_title.hide();
                controls.quantity_frame.hide();
                controls.quantity_accept.hide();
                controls.quantity_reject.hide();
                controls.quantity_text.hide();
                controls.quantity_slider.hide();
                controls.player_offer_list.show();
                controls.player_offer_list.refresh();
                controls.accept_trade_button.show();
                controls.accept_trade_text.show();
            }

            TradeMode::Quantity => {
                controls.player_offer_list.hide();
                controls.accept_trade_button.hide();
                controls.accept_trade_text.hide();
                controls.title_frame.hide();
                controls.title_arrow.show();
                controls.title_text.show();
                controls
                    .quantity_item_line
                    .set_item(self.required_picked_item());
                controls.quantity_item_line.show();
                controls.quantity_title.show();
                controls.quantity_frame.show();
                controls.quantity_accept.show();
                controls.quantity_reject.show();
                controls.quantity_text.show();
                controls.quantity_slider.show();
                let picked = self.required_picked_item();
                let from_player = same_object(
                    self.required_picked_line().owner().as_ref(),
                    Some(&controls.player_inventory_list),
                );
                let mut movable_count;
                if from_player {
                    let item = EquipmentItem::duplicate(&picked);
                    item.set_count(1);
                    let unit_volume = item.get_cargo_space_occupied() as f64;
                    let room = if self.other_hold_size.get() != 0.0 {
                        self.other_hold_size.get() - self.other_cargo.get()
                    } else {
                        1000.0
                    };
                    let archetype_id = item.get_archetype_id();
                    if archetype_id == RepairItems::batteries_id() {
                        movable_count = self.other_battery_limit.get()
                            - self.other_batteries.get()
                            - self.batteries_offered.get();
                    } else if archetype_id == RepairItems::nanobots_id() {
                        movable_count = self.other_nanobot_limit.get()
                            - self.other_nanobots.get()
                            - self.nanobots_offered.get();
                    } else if current(&self.own_ship).is_some_and(|ship| {
                        ship.get_ammo_capacity_remaining_archetype_id(archetype_id) > -1
                    }) {
                        let offered_count = controls
                            .player_offer_list
                            .items
                            .find_matching_cargo(archetype_id, 1, 1.0)
                            .map_or(0, |offered| offered.get_count());
                        movable_count = match current(&self.other_ship) {
                            Some(ship) => {
                                ship.get_ammo_capacity_remaining_archetype_id(archetype_id)
                                    - offered_count
                            }
                            None => picked.get_count(),
                        };
                    } else {
                        movable_count = if unit_volume != 0.0 {
                            FloatConversion::double_to_int(room / unit_volume)
                        } else {
                            picked.get_count()
                        };
                    }
                    if movable_count < 0 {
                        movable_count = 0;
                    }
                } else {
                    movable_count = picked.get_count();
                }
                controls.quantity_slider.min_range.set(0);
                controls
                    .quantity_slider
                    .max_range
                    .set(picked.get_count().min(movable_count));
                if from_player && picked.get_count() == 1 {
                    controls.quantity_slider.hide();
                }
                if typed {
                    if controls.quantity_slider.scroll_position.get() > movable_count {
                        Messaging::say(Self::insufficient_cargo_space_line());
                    }
                } else {
                    self.digit_typed.set(false);
                }
                controls.quantity_slider.set_scroll_position(movable_count);
                self.set_quantity(movable_count);
                controls.quantity_title.replace_text_ids(if from_player {
                    Self::IDS_GIVE
                } else {
                    Self::IDS_TAKE
                });
                if movable_count < 1 {
                    Messaging::say(Self::insufficient_cargo_space_line());
                    self.drop_pick(Some(&picked));
                }
            }

            TradeMode::QuantityTyped => {}
        }
    }
    fn drop_pick(&self, item: Option<&Rc<EquipmentItem>>) {
        let side = Required::require(self.required_picked_line().owner().as_ref());
        if let Some(item) = item {
            item.selected.set(false);
        }
        *self.picked_line.borrow_mut() = None;
        *self.picked_item.borrow_mut() = None;
        side.refresh();
        self.set_mode(TradeMode::Offers);
    }
    fn update_cargo(&self) {
        let controls = self.controls();
        let offered = controls.player_offer_list.cargo_space_occupied.get();
        let received = controls.other_offer_list.cargo_space_occupied.get();
        if let Some(object) = ObjectDatabase::find_by_id(self.other_ship_id.get(), ObjectKind::Ship)
        {
            let ship = object.require_client::<ClientShip>().common_ship();
            self.other_cargo.set(
                self.other_hold_size.get() - ship.get_cargo_hold_remaining() as f64 - received
                    + offered,
            );
        }
        self.player_cargo
            .set(Player::get_cargo_space_occupied() as f64 - offered + received);
    }
    pub fn add_other_item(&self, item: &Rc<EquipmentItem>) {
        if current(&self.controls).is_some() {
            self.controls().other_offer_list.add_item(item);
            self.update_cargo();
        }
        if self.middle_mode.get() == TradeMode::Quantity {
            self.set_mode(TradeMode::QuantityTyped);
        }
    }
    pub fn remove_other_item(&self, item: &Rc<EquipmentItem>) {
        if let Some(controls) = current(&self.controls) {
            let list = &controls.other_offer_list;
            let remaining_item = list.remove_item(item.get_id(), item.get_count());
            self.update_cargo();
            if same_object(
                remaining_item.as_ref(),
                current(&list.infocard_item).as_ref(),
            ) {
                self.show_infocard(list, false);
                list.deselect();
                list.refresh();
            }
        }
        if self.middle_mode.get() == TradeMode::Quantity {
            self.set_mode(TradeMode::QuantityTyped);
        }
    }
    pub fn set_other_ship(&self, target: ObjectId) {
        let object = ObjectDatabase::find_by_id(target, ObjectKind::Ship);
        self.other_ship_id.set(target);
        if let Some(object) = object {
            let ship = object.require_client::<ClientShip>().common_ship();
            let archetype = ship.ship_archetype();
            *self.other_ship.borrow_mut() = Some(ship.clone());
            self.other_hold_size.set(archetype.hold_size.get() as f64);
            self.other_cargo
                .set(self.other_hold_size.get() - ship.get_cargo_hold_remaining() as f64);
            self.controls()
                .other_name_text
                .replace_text(ship.get_pilot_name().as_deref());
            let limit_of = |limit: i32| if limit == -1 { Self::NO_LIMIT } else { limit };
            self.other_nanobot_limit
                .set(limit_of(archetype.nanobot_limit.get()));
            self.other_nanobots
                .set(archetype.nanobot_limit.get() - ship.get_repair_kit_capacity_remaining());
            self.other_battery_limit
                .set(limit_of(archetype.shield_battery_limit.get()));
            self.other_batteries.set(
                archetype.shield_battery_limit.get() - ship.get_shield_battery_capacity_remaining(),
            );
        }
    }
    pub fn show_other_acceptance(&self, accept: bool) {
        show_acceptance(&self.controls().other_accept_text, accept);
    }
    pub fn show_own_acceptance(&self, accept: bool) {
        show_acceptance(&self.controls().player_accept_text, accept);
    }
    pub fn set_other_money(&self, money: u32) {
        self.controls().other_offer_list.set_money(money as i32);
    }
    pub fn show_infocard(&self, side: &Rc<TradeEquipmentList>, show: bool) {
        let mut model = CacheString::new();
        let mut material = CacheString::new();
        let mut ids_name = StringId::None;
        let mut ids_info = StringId::None;
        if show {
            let item = Required::require(current(&side.infocard_item).as_ref());
            Self::get_item_art(
                &item,
                &mut model,
                &mut material,
                &mut ids_name,
                &mut ids_info,
                true,
            );
        }
        let controls = self.controls();
        let is_player_side = Rc::ptr_eq(side, &controls.player_inventory_list);
        if is_player_side || Rc::ptr_eq(side, &controls.other_offer_list) {
            let (frame, close, view, title, text) = if is_player_side {
                (
                    &controls.player_infocard_frame,
                    &controls.player_infocard_close,
                    &controls.player_infocard_model,
                    &controls.player_infocard_title,
                    &controls.player_infocard_text,
                )
            } else {
                (
                    &controls.other_infocard_frame,
                    &controls.other_infocard_close,
                    &controls.other_infocard_model,
                    &controls.other_infocard_title,
                    &controls.other_infocard_text,
                )
            };
            side.icons_only.set(show);
            side.refresh();
            frame.set_shown(show);
            close.set_shown(show);
            view.set_shown(show);
            title.set_shown(show);
            if show {
                view.load(Some(&model.value), Some(&material.value), false, false);
                title.replace_text_ids(ids_name);
                let infocard = styled_list(TextStyle::System);
                RichText::read_infocard(ids_info, &infocard);
                text.clear();
                text.append(&infocard);
                text.show();
                text.show_scroll_bar(true);
                infocard.delete();
            } else {
                text.hide();
                text.show_scroll_bar(false);
            }
        }
        if current(&self.picked_line)
            .is_some_and(|line| same_object(line.owner().as_ref(), Some(side)))
        {
            self.required_picked_item().selected.set(show);
        }
    }
    pub fn close_trade(&self) {
        if self.hud_status_was_open.get()
            && let Some(hud_status) = HudStatus::with_instance(current)
            && !hud_status.hud_target_base_base().is_open.get()
        {
            hud_status.toggle();
        }
        if self.hud_target_was_open.get()
            && let Some(hud_target) = HudTarget::with_current(current)
            && !hud_target.hud_target_base_base().is_open.get()
        {
            hud_target.toggle();
        }
        Chat::set_message_window_layout(false);
        let window = self.window3_d_rc();
        WindowManager::set_parent(Some(&window), None);
        WindowManager::destroy(Some(&window));
    }
    pub fn insufficient_cargo_space_line() -> u32 {
        if !Self::insufficient_cargo_space_line_initialized() {
            Self::set_static_insufficient_cargo_space_line(NicknameId::create(Some(
                "insufficient_cargo_space",
            )));
            Self::set_insufficient_cargo_space_line_initialized(true);
        }
        Self::static_insufficient_cargo_space_line()
    }
    pub fn get_item_art(
        item: &Rc<EquipmentItem>,
        model: &mut CacheString,
        material: &mut CacheString,
        ids_name: &mut StringId,
        ids_info: &mut StringId,
        shop: bool,
    ) {
        let good = GoodList::find_by_archetype(item.get_archetype_id());
        model.clear();
        material.clear();
        let equipment = Archetype::get_equipment(item.get_archetype_id());
        if let Some(good) = good {
            if !shop {
                model.set_value(good.item_icon.borrow().value());
            } else {
                model.set_value(good.shop_archetype.borrow().value());
                material.set_value(good.material_library.borrow().value());
            }
            *ids_name = good.ids_name.get();
            *ids_info = good.ids_info.get();
        } else if let Some(equipment) = equipment {
            let root = equipment.archetype_root_base();
            *model = current(&root.archetype_file);
            if let Some(file) = first_material_library(&equipment) {
                material.set_value(file);
            }
            *ids_name = root.ids_name.get();
            *ids_info = root.ids_info.get();
        }
    }
    pub fn blink_cursor(text: &Rc<dyn TextControl>) {
        Self::set_seconds_since_cursor_blink(
            Self::seconds_since_cursor_blink() + FrameTiming::get_delta() as f32,
        );
        if Self::seconds_since_cursor_blink() > 0.5 {
            Self::set_seconds_since_cursor_blink(0.0);
            Self::set_cursor_shown(!Self::cursor_shown());
        }
        let content = text.block().text.required_text();
        if !content.is_empty() && content.ends_with('|') != Self::cursor_shown() {
            let new_text = if Self::cursor_shown() {
                format!("{content}|")
            } else {
                content[..content.len() - 1].to_string()
            };
            text.set_text(Some(&new_text));
        }
    }
    pub fn draw_cargo_fill(bar: &Rc<StaticControl>, fill: f64) {
        let fill = if fill > 1.0 { 1.0 } else { fill };
        bar.custom_colors.set(true);
        let size = bar.base.size.get();
        let fill_edge_x = (size.x as f64 * fill * 2.0 - size.x as f64) as f32;
        let bar_transform = bar
            .base
            .object
            .instance()
            .map_or(Transform::identity(), |instance| instance.transform());
        dim_box(bar_transform, size.x, fill_edge_x, size.y, 0.0);
        draw_model_instance(&**bar);
        OpenGl::disable(GlCapability::Blend);
    }
}

impl LinkTree<dyn Window3D> for NeuroNetTrade {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetTrade {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        if let Some(controls) = current(&self.controls) {
            controls.quantity_item_line.delete();
            controls.other_offer_list.delete();
            controls.player_offer_list.delete();
            controls.player_inventory_list.delete();
            *self.controls.borrow_mut() = None;
        }
        Self::with_open_window(|cell| cell.replace(None));
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
        window_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        if !window3_d_setup(self, parent, setup) {
            return false;
        }
        let player = Space::get_player().map(|player| player as Rc<dyn ICommonObjectLink>);
        *self.own_ship.borrow_mut() = Ship::cast_i_common_object_link_2(player.as_ref());
        self.player_cargo
            .set(Player::get_cargo_space_occupied() as f64);
        self.base.offset.set(Vector::new(0.0, -0.257, 0.0));
        self.set_model(
            "interface\\multiplayer\\trade\\TRADE_background.cmp".to_string(),
            None,
        );
        size_to_model(self);

        let controls = NeuroNetTradeControlSet::new(&self.rc());
        *self.controls.borrow_mut() = Some(controls);
        self.show_own_acceptance(false);
        self.show_other_acceptance(false);
        self.set_quantity(0);
        self.set_mode(TradeMode::None);
        self.set_mode(TradeMode::Offers);
        self.window3_d_base().z_order.set(1);
        if let Some(hud_status) = HudStatus::with_instance(current) {
            self.hud_status_was_open
                .set(hud_status.hud_target_base_base().is_open.get());
            if self.hud_status_was_open.get() {
                hud_status.toggle();
            }
        }
        if let Some(hud_target) = HudTarget::with_current(current) {
            self.hud_target_was_open
                .set(hud_target.hud_target_base_base().is_open.get());
            if self.hud_target_was_open.get() {
                hud_target.toggle();
            }
        }
        Chat::set_message_window_layout(true);
        true
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn on_key(&self, key: VirtualKey, state: WindowKey) -> bool {
        let mut handled = false;
        if self.middle_mode.get() == TradeMode::Quantity && (state.released || state.down) {
            if key == VirtualKey::Back {
                if state.released {
                    self.quantity.set(self.quantity.get() / 10);
                }
                handled = true;
            } else if key >= VirtualKey::D0 && key <= VirtualKey::D9 {
                handled = true;
                if state.released {
                    if !self.digit_typed.get() {
                        self.quantity.set(0);
                    }
                    let amount = self
                        .quantity
                        .get()
                        .wrapping_mul(10)
                        .wrapping_add(key.0 - VirtualKey::D0.0);
                    let controls = self.controls();
                    if amount >= controls.quantity_slider.min_range.get()
                        && amount <= controls.quantity_slider.max_range.get()
                    {
                        self.quantity.set(amount);
                    }
                }
            }
            self.digit_typed.set(true);
            if handled {
                self.controls()
                    .quantity_slider
                    .set_scroll_position(self.quantity.get());
                self.set_quantity(self.quantity.get());
            }
        }
        handled
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        NeuroNet::flush_controls();
        Self::blink_cursor(&self.controls().quantity_text);
        window_control_draw(self);
        let controls = self.controls();
        let player_cargo = self.player_cargo.get();
        Self::draw_cargo_fill(
            &controls.player_cargo_bar,
            if player_cargo > 0.00001 {
                player_cargo / Player::get_cargo_capacity() as f64
            } else {
                0.0
            },
        );
        let other_cargo = self.other_cargo.get();
        Self::draw_cargo_fill(
            &controls.other_cargo_bar,
            if other_cargo > 0.00001 {
                other_cargo / self.other_hold_size.get()
            } else {
                0.0
            },
        );
    }
}

impl WindowControl for NeuroNetTrade {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn get_hardpoint_transform(
        &self,
        hardpoint: Option<&str>,
        hardpoint_transform: &mut Transform,
    ) -> bool {
        if let Some(instance) = self.base.object.instance()
            && let Some(hardpoint_info) = instance
                .archetype()
                .try_get_hardpoint(&PartName::from_name(hardpoint.unwrap_or_default()))
        {
            *hardpoint_transform = Transform::new(hardpoint_info.orientation, hardpoint_info.point);
            hardpoint_transform.translation += self.base.offset.get();
            hardpoint_transform.translation.z = 0.0;
            return true;
        }
        *hardpoint_transform = Transform::identity();
        false
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        match message {
            ControlNotification::Clicked => {
                let controls = self.controls();
                let client_id = Player::client_id();
                if same_object(sender, Some(&controls.close_button)) {
                    ClientMain::server().terminate_trade(client_id, TradeResult::Stopped);
                    controls.close_button.window3_d_base().active.set(false);
                } else if same_object(sender, Some(&controls.player_infocard_close)) {
                    self.show_infocard(&controls.player_inventory_list, false);
                    controls.player_inventory_list.deselect();
                    controls.player_inventory_list.refresh();
                } else if same_object(sender, Some(&controls.other_infocard_close)) {
                    self.show_infocard(&controls.other_offer_list, false);
                    controls.other_offer_list.deselect();
                    controls.other_offer_list.refresh();
                } else if same_object(sender, Some(&controls.quantity_accept)) {
                    self.accept_quantity(&controls);
                } else if same_object(sender, Some(&controls.quantity_reject)) {
                    self.drop_pick(current(&self.picked_item).as_ref());
                } else if same_object(sender, Some(&controls.accept_trade_button)) {
                    self.show_own_acceptance(true);
                    ClientMain::server().accept_trade(client_id, true);
                } else if let Some(line) =
                    user_object::<TradeEquipmentListLine>(&Required::require(sender))
                    && line.shown.get()
                {
                    let side = line.owner();
                    if same_object(sender, line.infocard_button.as_ref())
                        || side.as_ref().is_some_and(|side| side.icons_only.get())
                    {
                        let line_item = current(&line.item);
                        let side = Required::require(side.as_ref());
                        side.deselect();
                        if let Some(line_item) = line_item {
                            line_item.selected.set(true);
                            *side.infocard_item.borrow_mut() = Some(line_item);
                        }
                        self.show_infocard(&side, true);
                        side.refresh();
                    } else if let Some(side) = side
                        && !Rc::ptr_eq(&side, &controls.other_offer_list)
                        && !same_object(
                            current(&line.item).as_ref(),
                            current(&self.picked_item).as_ref(),
                        )
                    {
                        if let Some(picked_item) = current(&self.picked_item) {
                            picked_item.selected.set(false);
                        }
                        *self.picked_item.borrow_mut() = current(&line.item);
                        *self.picked_line.borrow_mut() = Some(line);
                        self.required_picked_item().selected.set(true);
                        side.refresh();
                        self.set_mode(TradeMode::Quantity);
                    }
                }
            }

            ControlNotification::MouseEnter | ControlNotification::MouseLeave => {
                let control = Required::require(sender);
                if let Some(line) = user_object::<TradeEquipmentListLine>(&control)
                    && !same_object(Some(&control), line.infocard_button.as_ref())
                {
                    let enter = message == ControlNotification::MouseEnter;
                    let inside = cast_window_to::<ButtonControlBase>(&control).inside.get();
                    let icon_frame = line.icon_frame.button_control_base();
                    let info_frame = line.info_frame.button_control_base();
                    icon_frame.inside.set(inside);
                    info_frame.inside.set(inside);
                    icon_frame.hover.set(enter);
                    info_frame.hover.set(enter);
                    if icon_frame.selected.get() {
                        line.set_z_order(2);
                    } else {
                        line.set_z_order(if enter { 1 } else { 0 });
                    }
                }
            }

            ControlNotification::ScrollChanged => {
                if current(&self.controls)
                    .is_some_and(|controls| same_object(sender, Some(&controls.quantity_slider)))
                {
                    if self.quantity.get() != value {
                        self.set_quantity(value);
                    }
                } else if let Some(side) =
                    user_object::<TradeEquipmentList>(&Required::require(sender))
                    && side.first_shown_item.get() != value
                {
                    side.first_shown_item.set(value);
                    side.refresh();
                }
            }
            _ => {}
        }
        false
    }
}

impl IDataViewOwner for NeuroNetTrade {}

impl EventIHandler for NeuroNetTrade {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, _event: UserCommand) -> bool {
        true
    }
}

fn user_object<T: IControlOwner>(control: &Rc<dyn WindowControl>) -> Option<Rc<T>> {
    let owner: Rc<dyn Any> = current(&control.window_control_base().user_object)?;
    Some(
        owner
            .downcast::<T>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid.")),
    )
}

fn show_acceptance(text: &Rc<dyn TextControl>, accept: bool) {
    text.replace_text_ids(if accept {
        NeuroNetTrade::IDS_ACCEPTED
    } else {
        NeuroNetTrade::IDS_NOT_ACCEPTED
    });
    text.text_control_base().color.set(if accept {
        Rgba::new_u8_u8_u8_u8(0, 255, 0, 192)
    } else {
        Rgba::new_u8_u8_u8_u8(255, 0, 0, 192)
    });
}

fn size_mouse_area(area: &Cell<WindowSize>, mesh: &Rc<Object3D>) {
    let mut size = area.get();
    size.set(mesh);
    area.set(size);
}

pub struct NeuroNetTradeControlSet {
    pub this: Weak<Self>,
    pub title_frame: Rc<StaticControl>,
    pub title_arrow: Rc<StaticControl>,
    pub title_text: Rc<dyn TextControl>,
    pub player_name_text: Rc<dyn TextControl>,
    pub other_name_text: Rc<dyn TextControl>,
    pub player_accept_text: Rc<dyn TextControl>,
    pub other_accept_text: Rc<dyn TextControl>,
    pub player_cargo_bar: Rc<StaticControl>,
    pub other_cargo_bar: Rc<StaticControl>,
    pub quantity_item_line: Rc<TradeEquipmentListLine>,
    pub quantity_title: Rc<dyn TextControl>,
    pub quantity_frame: Rc<StaticControl>,
    pub quantity_text: Rc<dyn TextControl>,
    pub quantity_accept: Rc<dyn ButtonControl>,
    pub quantity_reject: Rc<dyn ButtonControl>,
    pub quantity_slider: Rc<ScrollControl>,
    pub accept_trade_button: Rc<dyn ButtonControl>,
    pub accept_trade_text: Rc<dyn TextControl>,
    pub player_infocard_frame: Rc<StaticControl>,
    pub player_infocard_close: Rc<dyn ButtonControl>,
    pub player_infocard_model: Rc<dyn ShipViewControl>,
    pub player_infocard_title: Rc<dyn TextControl>,
    pub player_infocard_text: Rc<dyn RichTextWindow>,
    pub other_infocard_frame: Rc<StaticControl>,
    pub other_infocard_close: Rc<dyn ButtonControl>,
    pub other_infocard_model: Rc<dyn ShipViewControl>,
    pub other_infocard_title: Rc<dyn TextControl>,
    pub other_infocard_text: Rc<dyn RichTextWindow>,
    pub close_button: Rc<dyn ButtonControl>,
    pub other_offer_list: Rc<TradeEquipmentList>,
    pub player_inventory_list: Rc<TradeEquipmentList>,
    pub player_offer_list: Rc<TradeEquipmentList>,
}

impl NeuroNetTradeControlSet {
    pub fn new(window: &Rc<NeuroNetTrade>) -> Rc<Self> {
        let zero = Vector::new(0.0, 0.0, 0.0);
        let title_frame = window.create_static(
            Some(&NeuroNetTradeControlName::new(Some("TitleFrame")).text),
            StaticSpec {
                model: Some("Interface\\multiplayer\\trade\\TRADE_tradetitlebox.3db"),
                position: zero,
                hardpoint: Some("hp_title_frame"),
                size: zero,
                z_enable: true,
                z_clear: true,
                no_mesh_render: true,
                no_wire_render: false,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        title_frame.hide();
        let title_arrow = window.create_static(
            Some(&NeuroNetTradeControlName::new(Some("TitleArrow")).text),
            StaticSpec {
                model: Some("Interface\\multiplayer\\trade\\TRADE_transactiondirection.3db"),
                position: zero,
                hardpoint: Some("hp_title_arrow"),
                size: zero,
                z_enable: true,
                z_clear: true,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let title_text = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("TitleText")).text),
            TextSpec {
                font: Some("PageHeader"),
                position: zero,
                hardpoint: Some("hp_title_text"),
                width: 0.172,
                height: 0.051,
                ids: NeuroNetTrade::IDS_TRADE_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let player_name_text = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("PlayerName")).text),
            TextSpec {
                font: Some("TradePlayerName"),
                position: zero,
                hardpoint: Some("hp_player_name"),
                width: 0.415,
                height: 0.039,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let other_name_text = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("TargetName")).text),
            TextSpec {
                font: Some("TradePlayerName"),
                position: zero,
                hardpoint: Some("hp_target_name"),
                width: 0.415,
                height: 0.039,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        player_name_text.replace_text(Some(&Player::with_name(|name| name.borrow().clone())));
        other_name_text.replace_text(Some("Target Name"));
        let player_accept_text = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("PlayerAcceptedText")).text),
            TextSpec {
                font: Some("SubHeader"),
                position: zero,
                hardpoint: Some("hp_player_accepted"),
                width: 0.415,
                height: 0.029,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let other_accept_text = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("TargetAcceptedText")).text),
            TextSpec {
                font: Some("SubHeader"),
                position: zero,
                hardpoint: Some("hp_target_accepted"),
                width: 0.415,
                height: 0.029,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let player_cargo_bar = window.create_static(
            Some(&NeuroNetTradeControlName::new(Some("PlayerCargoBarFull")).text),
            StaticSpec {
                model: Some("Interface\\multiplayer\\trade\\TRADE_cargofull.3db"),
                position: zero,
                hardpoint: Some("hp_player_cargo_capacity"),
                size: zero,
                z_enable: true,
                z_clear: true,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        size_to_model(&*player_cargo_bar);
        player_cargo_bar
            .mesh_color
            .set(Rgba::new_u8_u8_u8_u8(255, 0, 0, 192));
        player_cargo_bar
            .wire_color
            .set(Rgba::new_u8_u8_u8_u8(255, 0, 0, 192));
        window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("PlayerCargoText")).text),
            TextSpec {
                font: Some("SubHeader"),
                position: zero,
                hardpoint: Some("hp_player_cargo_text"),
                width: player_cargo_bar.base.size.get().x * 2.0,
                height: 0.051,
                ids: NeuroNetTrade::IDS_CARGO,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        window.create_static(
            Some(&NeuroNetTradeControlName::new(Some("PlayerCargoBarFull")).text),
            StaticSpec {
                model: Some("Interface\\multiplayer\\trade\\TRADE_cargoempty.3db"),
                position: zero,
                hardpoint: Some("hp_player_cargo_capacity"),
                size: zero,
                z_enable: true,
                z_clear: true,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        player_cargo_bar.hide();
        let other_cargo_bar = window.create_static(
            Some(&NeuroNetTradeControlName::new(Some("TargetCargoBarFull")).text),
            StaticSpec {
                model: Some("Interface\\multiplayer\\trade\\TRADE_cargofull.3db"),
                position: zero,
                hardpoint: Some("hp_target_cargo_capacity"),
                size: zero,
                z_enable: true,
                z_clear: true,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        size_to_model(&*other_cargo_bar);
        other_cargo_bar
            .mesh_color
            .set(Rgba::new_u8_u8_u8_u8(255, 0, 0, 192));
        other_cargo_bar
            .wire_color
            .set(Rgba::new_u8_u8_u8_u8(255, 0, 0, 192));
        other_cargo_bar.hide();
        window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("TargetCargoText")).text),
            TextSpec {
                font: Some("SubHeader"),
                position: zero,
                hardpoint: Some("hp_traget_cargo_text"),
                width: other_cargo_bar.base.size.get().x * 2.0,
                height: 0.051,
                ids: NeuroNetTrade::IDS_CARGO,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        window.create_static(
            Some(&NeuroNetTradeControlName::new(Some("TargetCargoBarFull")).text),
            StaticSpec {
                model: Some("Interface\\multiplayer\\trade\\TRADE_cargoempty.3db"),
                position: zero,
                hardpoint: Some("hp_target_cargo_capacity"),
                size: zero,
                z_enable: true,
                z_clear: true,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let mut center_list_transform = Transform::identity();
        window
            .get_hardpoint_transform(Some("hp_center_inventory_list"), &mut center_list_transform);
        let parent: Rc<dyn WindowControl> = window.clone();
        let quantity_item_line = TradeEquipmentListLine::new(
            None,
            false,
            &parent,
            center_list_transform.translation + Vector::new(0.015, -0.032, 0.0),
        );
        let quantity_title = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("QuantTitTxt")).text),
            TextSpec {
                font: Some("ItemName"),
                position: zero,
                hardpoint: Some("hp_quantity_title"),
                width: 0.415,
                height: 0.051,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let quantity_frame = window.create_static(
            Some(&NeuroNetTradeControlName::new(Some("QuantFrame")).text),
            StaticSpec {
                model: Some("Interface\\multiplayer\\trade\\TRADE_quantitybox.3db"),
                position: zero,
                hardpoint: Some("hp_quantity_number_frame"),
                size: zero,
                z_enable: true,
                z_clear: true,
                no_mesh_render: true,
                no_wire_render: false,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        size_to_model(&*quantity_frame);
        let quantity_text = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("QuantText")).text),
            TextSpec {
                font: Some("ItemName"),
                position: Vector::new(0.0, 0.01, 0.0),
                hardpoint: Some("hp_quantity_number_frame"),
                width: quantity_frame.base.size.get().x * 2.0,
                height: quantity_frame.base.size.get().y,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let quantity_accept = window.create_button_control(
            Some(&NeuroNetTradeControlName::new(Some("QuantAccept")).text),
            ButtonSpec {
                model: Some("interface\\multiplayer\\trade\\TRADE_executetransaction.3db"),
                toggled_model: Some("interface\\multiplayer\\trade\\TRADE_executetransaction.3db"),
                sound: None,
                event_name: None,
                offset: zero,
                hardpoint: Some("hp_center_add_accept"),
                size: zero,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: StringId::None,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        size_to_model(&*quantity_accept);
        let quantity_reject = window.create_button_control(
            Some(&NeuroNetTradeControlName::new(Some("QuantReject")).text),
            ButtonSpec {
                model: Some("interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db"),
                toggled_model: Some("interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db"),
                sound: None,
                event_name: None,
                offset: zero,
                hardpoint: Some("hp_center_add_cancel"),
                size: zero,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: StringId::None,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        size_to_model(&*quantity_reject);
        let quantity_slider = window.create_scroll_control(
            Some(&NeuroNetTradeControlName::new(Some("QuantScrollBar")).text),
            ScrollControlSpec {
                back: ScrollPartSpec {
                    mesh: Some("interface\\multiplayer\\trade\\TRADE_quantityscrollbar.3db"),
                    offset: zero,
                    hardpoint: Some("hp_center_quantity_bar"),
                    mouse: zero,
                    no_mesh_render: true,
                },
                next_button: ScrollPartSpec {
                    mesh: Some("interface\\multiplayer\\trade\\TRADE_rightarrow.3db"),
                    offset: zero,
                    hardpoint: Some("hp_center_quantity_right"),
                    mouse: zero,
                    no_mesh_render: false,
                },
                previous_button: ScrollPartSpec {
                    mesh: Some("interface\\multiplayer\\trade\\TRADE_leftarrow.3db"),
                    offset: zero,
                    hardpoint: Some("hp_center_quantity_left"),
                    mouse: zero,
                    no_mesh_render: false,
                },
                thumb: ScrollThumbSpec {
                    mesh: Some("interface\\multiplayer\\trade\\TRADE_quantityscrollhandle.3db"),
                    first_offset: zero,
                    last_offset: zero,
                    first_hardpoint: Some("hp_center_quantity_thumb_left"),
                    last_hardpoint: Some("hp_center_quantity_thumb_right"),
                    mouse: zero,
                    no_mesh_render: false,
                },
                min_range: 0,
                max_range: 100,
                page_size: 1,
                slider_behavior: false,
            },
        );
        size_mouse_area(&quantity_slider.back_mouse, &quantity_slider.back_mesh);
        size_mouse_area(
            &quantity_slider.next_button_mouse,
            &quantity_slider.next_button_mesh,
        );
        size_mouse_area(
            &quantity_slider.previous_button_mouse,
            &quantity_slider.previous_button_mesh,
        );
        size_mouse_area(&quantity_slider.thumb_mouse, &quantity_slider.thumb_mesh);
        let accept_trade_button = window.create_button_control(
            Some(&NeuroNetTradeControlName::new(Some("AcceptTradeFrame")).text),
            ButtonSpec {
                model: Some("interface\\multiplayer\\trade\\TRADE_accepttradebox.3db"),
                toggled_model: Some("interface\\multiplayer\\trade\\TRADE_accepttradebox.3db"),
                sound: None,
                event_name: None,
                offset: zero,
                hardpoint: Some("hp_center_trade_accept"),
                size: zero,
                no_mesh_render: true,
                no_color_change: false,
                tool_tip: StringId::None,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        size_to_model(&*accept_trade_button);
        let accept_trade_text = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("AcceptTradeText")).text),
            TextSpec {
                font: Some("ButtonText"),
                position: zero,
                hardpoint: Some("hp_center_trade_accept"),
                width: accept_trade_button.window_control_base().size.get().x * 2.0,
                height: accept_trade_button.window_control_base().size.get().y * 2.0,
                ids: NeuroNetTrade::IDS_ACCEPT_TRADE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let player_infocard_frame = window.create_static(
            Some(&NeuroNetTradeControlName::new(Some("PICFrame")).text),
            StaticSpec {
                model: Some("Interface\\multiplayer\\trade\\TRADE_infoframe.3db"),
                position: Vector::new(0.002, -0.007, 0.0),
                hardpoint: Some("hp_player_infocard_center"),
                size: zero,
                z_enable: false,
                z_clear: true,
                no_mesh_render: true,
                no_wire_render: false,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        player_infocard_frame.hide();
        let player_infocard_close = window.create_button_control(
            Some(&NeuroNetTradeControlName::new(Some("PICClose")).text),
            ButtonSpec {
                model: Some("interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db"),
                toggled_model: Some("interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db"),
                sound: None,
                event_name: None,
                offset: zero,
                hardpoint: Some("hp_player_infocard_close"),
                size: zero,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: StringId::None,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        size_to_model(&*player_infocard_close);
        player_infocard_close.hide();
        let player_infocard_model = window.create_ship_view(
            Some(&NeuroNetTradeControlName::new(Some("PICModel")).text),
            ShipViewSpec {
                rotation_speed: Vector::new(0.0, 0.0, 30.0),
                offset: zero,
                ypr: Vector::new(0.0, 270.0, 0.0),
                view_size: Vector::new(0.13, -0.047, 0.0),
                hardpoint: Some("hp_player_infocard_model"),
                rectangle_color: Rgba::new_u8_u8_u8_u8(0, 0, 0, 0),
                wire_color: Rgba::new_u8_u8_u8_u8(0, 0, 0, 0),
            },
        );
        player_infocard_model.hide();
        let player_infocard_title = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("PICTitle")).text),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(0.095, 0.0125, 0.0),
                hardpoint: Some("hp_player_infocard_itemname"),
                width: 0.255,
                height: 0.01,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        player_infocard_title.hide();
        let player_infocard_text = player_infocard_frame.make_child::<dyn RichTextWindow>(
            Some(&NeuroNetTradeControlName::new(Some("PICInfo")).text),
            "RichTextWin",
            None,
        );
        player_infocard_text.set_size(0.23, 0.205);
        player_infocard_text.set_position(Vector::new(-0.124, 0.0325, 0.0));
        player_infocard_text.hide();
        let other_infocard_frame = window.create_static(
            Some(&NeuroNetTradeControlName::new(Some("TICFrame")).text),
            StaticSpec {
                model: Some("Interface\\multiplayer\\trade\\TRADE_infoframe.3db"),
                position: Vector::new(0.01, -0.007, 0.0),
                hardpoint: Some("hp_target_infocard_center"),
                size: zero,
                z_enable: false,
                z_clear: true,
                no_mesh_render: true,
                no_wire_render: false,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        other_infocard_frame.hide();
        let other_infocard_close = window.create_button_control(
            Some(&NeuroNetTradeControlName::new(Some("TICClose")).text),
            ButtonSpec {
                model: Some("interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db"),
                toggled_model: Some("interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db"),
                sound: None,
                event_name: None,
                offset: Vector::new(0.01, 0.0, 0.0),
                hardpoint: Some("hp_target_infocard_close"),
                size: zero,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: StringId::None,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        size_to_model(&*other_infocard_close);
        other_infocard_close.hide();
        let other_infocard_model = window.create_ship_view(
            Some(&NeuroNetTradeControlName::new(Some("TICModel")).text),
            ShipViewSpec {
                rotation_speed: Vector::new(0.0, 0.0, 30.0),
                offset: Vector::new(0.01, 0.0, 0.0),
                ypr: Vector::new(0.0, 270.0, 0.0),
                view_size: Vector::new(0.13, -0.047, 0.0),
                hardpoint: Some("hp_target_infocard_model"),
                rectangle_color: Rgba::new_u8_u8_u8_u8(0, 0, 0, 0),
                wire_color: Rgba::new_u8_u8_u8_u8(0, 0, 0, 0),
            },
        );
        other_infocard_model.hide();
        let other_infocard_title = window.create_text(
            Some(&NeuroNetTradeControlName::new(Some("TICTitle")).text),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(0.105, 0.0125, 0.0),
                hardpoint: Some("hp_target_infocard_itemname"),
                width: 0.255,
                height: 0.01,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        other_infocard_title.hide();
        let other_infocard_text = other_infocard_frame.make_child::<dyn RichTextWindow>(
            Some(&NeuroNetTradeControlName::new(Some("TICInfo")).text),
            "RichTextWin",
            None,
        );
        other_infocard_text.set_size(0.23, 0.205);
        other_infocard_text.set_position(Vector::new(-0.117, 0.0325, 0.0));
        other_infocard_text.hide();
        let close_button = window.create_button_control(
            Some(&NeuroNetTradeControlName::new(Some("TradeClose")).text),
            ButtonSpec {
                model: Some("interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db"),
                toggled_model: Some("interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db"),
                sound: None,
                event_name: None,
                offset: zero,
                hardpoint: Some("hp_tradecancel"),
                size: zero,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: StringId::None,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        size_to_model(&*close_button);
        let other_offer_list = TradeEquipmentList::new(
            &parent,
            TradeListHardpoints {
                list: Some("hp_target_inventory_list"),
                back: Some("hp_target_scroll_bar"),
                previous: Some("hp_target_scroll_up"),
                next: Some("hp_target_scroll_down"),
                thumb_first: Some("hp_target_thumb_top"),
                thumb_last: Some("hp_target_thumb_bottom"),
            },
            true,
            false,
        );
        let player_inventory_list = TradeEquipmentList::new(
            &parent,
            TradeListHardpoints {
                list: Some("hp_player_inventory_list"),
                back: Some("hp_player_scroll_bar"),
                previous: Some("hp_player_scroll_up"),
                next: Some("hp_player_scroll_down"),
                thumb_first: Some("hp_player_scroll_thumb_top"),
                thumb_last: Some("hp_player_scroll_thumb_bottom"),
            },
            true,
            true,
        );
        player_inventory_list.fill_from_player();
        let player_offer_list = TradeEquipmentList::new(
            &parent,
            TradeListHardpoints {
                list: Some("hp_center_inventory_list"),
                back: Some("hp_center_scroll_bar"),
                previous: Some("hp_center_scroll_up"),
                next: Some("hp_center_scroll_down"),
                thumb_first: Some("hp_center_thumb_top"),
                thumb_last: Some("hp_center_thumb_down"),
            },
            false,
            true,
        );
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            title_frame,
            title_arrow,
            title_text,
            player_name_text,
            other_name_text,
            player_accept_text,
            other_accept_text,
            player_cargo_bar,
            other_cargo_bar,
            quantity_item_line,
            quantity_title,
            quantity_frame,
            quantity_text,
            quantity_accept,
            quantity_reject,
            quantity_slider,
            accept_trade_button,
            accept_trade_text,
            player_infocard_frame,
            player_infocard_close,
            player_infocard_model,
            player_infocard_title,
            player_infocard_text,
            other_infocard_frame,
            other_infocard_close,
            other_infocard_model,
            other_infocard_title,
            other_infocard_text,
            close_button,
            other_offer_list,
            player_inventory_list,
            player_offer_list,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct NeuroNetTradeControlName {
    pub this: Weak<Self>,
    pub text: String,
}

impl NeuroNetTradeControlName {
    pub fn new(kind: Option<&str>) -> Rc<Self> {
        let text = format!(
            "{}-{:06}",
            kind.unwrap_or_default(),
            NeuroNetTrade::control_count()
        );
        NeuroNetTrade::set_control_count(NeuroNetTrade::control_count() + 1);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            text,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
