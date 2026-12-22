use crate::bases::LocationController;
use crate::bases::LocationMarket;
use crate::bases::LocationMarketGood;
use crate::bases::NavBar;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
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
use crate::interface::WireButtonControl;
use crate::interface::WireButtonSpec;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_setup;
use crate::interface::window3_d_update;
use crate::screens::InventoryItems;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::Player;
use crate::screens::current;
use crate::screens::element;
use crate::screens::same_object;
use crate::screens::share_button_sides;
use crate::screens::styled_list;
use crate::screens::to_upper_invariant;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::ResourceFormat;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::ArchetypeShip;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::GameMode;
use liberty_game::common::GoodId;
use liberty_game::common::GoodInfo;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::StringId;
use liberty_game::common::TextStyle;
use liberty_platform::FloatConversion;
use liberty_platform::VirtualKey;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetShipTrader {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    controls: RefCell<Option<Rc<NeuroNetShipTraderControlSet>>>,
    spendable_money: Cell<i32>,
    packages: RefCell<Vec<Rc<NeuroNetShipTraderPackage>>>,
    shown_package_count: Cell<i32>,
    chosen_package: Cell<i32>,
    hovered_package: Cell<i32>,
    start_next_drag: Cell<bool>,
    own_ship_class: Cell<i32>,
    base_feeling: Cell<f32>,
    shown_level: Cell<u32>,
}

impl NeuroNetShipTrader {
    pub const PACKAGE_COUNT: i32 = 3;
    pub const SHIP_CLASS_NAMES: [StringId; 4] =
        [StringId(923), StringId(924), StringId(925), StringId(926)];
    pub const IDS_BUY_TIP: StringId = StringId(805);
    pub const IDS_BUY: StringId = StringId(922);
    pub const IDS_TITLE: StringId = StringId(1120);
    pub const IDS_CURRENT_SHIP: StringId = StringId(1582);
    pub const IDS_WELCOME_HELP: StringId = StringId(1157);
    pub const IDS_WELCOME: StringId = StringId(1143);
    pub const IDS_SHIP_DEALER: StringId = StringId(1165);
    pub const IDS_NOT_ENOUGH_MONEY: StringId = StringId(1178);
    pub const IDS_LEVEL_NEEDED: StringId = StringId(1563);
    pub const IDS_RANK_TOO_LOW: StringId = StringId(1564);
    pub const VIEW_YPR: Vector = Vector::new(162.581, -71.6442, 0.0);
    pub const CHOSEN_OWN_SHIP: i32 = -2;
    pub const SHIP_CLASS_COUNT: i32 = 4;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            controls: RefCell::new(None),
            spendable_money: Cell::new(0),
            packages: RefCell::new(
                (0..Self::PACKAGE_COUNT)
                    .map(|_| NeuroNetShipTraderPackage::new())
                    .collect(),
            ),
            shown_package_count: Cell::new(0),
            chosen_package: Cell::new(-1),
            hovered_package: Cell::new(-1),
            start_next_drag: Cell::new(true),
            own_ship_class: Cell::new(0),
            base_feeling: Cell::new(0.0),
            shown_level: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn shown_ship_class(ship: &Rc<ArchetypeShip>) -> i32 {
        let ship_class = ship.ship_class.get() as i32;
        if (0..Self::SHIP_CLASS_COUNT).contains(&ship_class) {
            ship_class
        } else {
            0
        }
    }
    fn close(&self) {
        NavBar::resume_pending_entry(false);
        NavBar::restore_entries();
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    fn buy(&self, package: i32) {
        WindowManager::destroy(Some(&self.window3_d_rc()));
        NavBar::show_inventory_item(package);
    }
    fn find_package(&self, control: Option<&Rc<dyn WindowControl>>) -> i32 {
        let controls = self.controls();
        (0..self.shown_package_count.get())
            .find(|&index| {
                same_object(control, Some(&controls.name_frames[index as usize]))
                    || same_object(control, Some(&controls.icon_frames[index as usize]))
            })
            .unwrap_or(-1)
    }
    fn controls(&self) -> Rc<NeuroNetShipTraderControlSet> {
        current(&self.controls).expect("The ship trader has no controls.")
    }
    fn set_controls(&self, value: Rc<NeuroNetShipTraderControlSet>) {
        *self.controls.borrow_mut() = Some(value);
    }
    fn choose(&self, index: i32) {
        let controls = self.controls();
        self.chosen_package.set(index);
        for package_index in 0..self.shown_package_count.get() {
            let selected = package_index == index;
            controls.name_frames[package_index as usize].set_selected(selected);
            controls.icon_frames[package_index as usize].set_selected(selected);
        }
        let own_ship_chosen = index == Self::CHOSEN_OWN_SHIP;
        if own_ship_chosen {
            let (button, frame) = controls.required_own_ship();
            button.set_selected(true);
            frame.set_selected(true);
        } else if let Some((button, frame)) = &controls.own_ship {
            button.set_selected(false);
            frame.set_selected(false);
        }
        controls.ship_view.show();
        controls.buy_button.show();
        controls.buy_text.show();
        controls.view_name.show();
        controls.view_class.show();
        controls.welcome.hide();
        controls.welcome_line.hide();
        controls.welcome_help.hide();

        let mut ship: Option<Rc<ArchetypeShip>> = None;
        let show_ship =
            |ship: &Rc<ArchetypeShip>, equipment: &Rc<EquipmentItemList>, ship_class: i32| {
                controls.ship_view.set_ship(ship.get_id(), true, false);
                controls.ship_view.set_equipment(Some(equipment));
                controls
                    .view_name
                    .replace_text_ids(ship.archetype_root_base().ids_name.get());
                controls
                    .view_class
                    .replace_text_ids(Self::SHIP_CLASS_NAMES[ship_class as usize]);
            };
        if !own_ship_chosen {
            let package = element(&self.packages, index);
            if let Some(package_good) = current(&package.info)
                && let Some(hull) = GoodList::find_by_id(package_good.hull_good_id.get())
            {
                let hull_ship = Archetype::require_ship(hull.ship_archetype_id.get());
                show_ship(&hull_ship, &package_good.loadout, package.ship_class.get());
                ship = Some(hull_ship);
            }
        } else {
            let own_ship = Archetype::require_ship(Player::ship_archetype());
            show_ship(&own_ship, &Player::equipment(), self.own_ship_class.get());
            ship = Some(own_ship);
        }
        let infocards = ship.map_or([StringId::None; 3], |ship| {
            [
                ship.ids_info1.get(),
                ship.ids_info2.get(),
                ship.ids_info3.get(),
            ]
        });

        let parts = [&controls.facts, &controls.statistics, &controls.values];
        for (part_index, part) in parts.into_iter().enumerate() {
            let list = styled_list(TextStyle::Text);
            RichText::read_infocard(infocards[part_index], &list);
            part.set_scroll(0, 0);
            part.clear();
            part.append(&list);
            if part_index > 0 {
                part.set_auto_scroll_bar(false);
            }
            list.delete();
        }
        controls.ship_view.set_ypr(Self::VIEW_YPR);
        controls.ship_view.set_drag_ypr(Self::VIEW_YPR);

        if own_ship_chosen {
            controls.buy_button.hide();
            controls.buy_text.hide();
            controls.error_help.hide();
            return;
        }
        let package = element(&self.packages, index);
        if package.state.get() == NeuroNetShipTraderPackageState::PackageLevelTooLow {
            let format = ResourceStrings::load(Self::IDS_LEVEL_NEEDED, 4096);
            controls
                .error_help
                .replace_text(Some(&ResourceFormat::format_wide(
                    &format,
                    &[package.required_level.get().into()],
                )));
        } else if package.state.get() == NeuroNetShipTraderPackageState::PackageRankTooLow {
            controls.error_help.replace_text_ids(Self::IDS_RANK_TOO_LOW);
        } else if package.price.get() > self.spendable_money.get() {
            controls
                .error_help
                .replace_text_ids(Self::IDS_NOT_ENOUGH_MONEY);
        } else {
            controls.error_help.hide();
            controls.buy_button.show();
            controls.buy_text.show();
            return;
        }
        controls.error_help.show();
        controls.buy_button.hide();
        controls.buy_text.hide();
    }
    fn update_packages(&self) {
        let level = Player::rank_level() as i32;
        self.shown_level.set(level as u32);
        let locations = LocationController::instance();
        let market = locations.require_market(locations.current_base.get());
        let shown_package_count = self.shown_package_count.get();
        let chosen_market_index = if self.chosen_package.get() >= 0 {
            element(&self.packages, self.chosen_package.get())
                .market_index
                .get()
        } else {
            -1
        };
        for package_index in 0..shown_package_count {
            let package = element(&self.packages, package_index);
            package
                .state
                .set(NeuroNetShipTraderPackageState::PackageForSale);
            let required_level = market.get_required_level(package.good_id.get());
            let rank = market.get_required_reputation(package.good_id.get());
            package
                .required_level
                .set(FloatConversion::float_to_int(required_level));
            if (0..999).contains(&level) && (level as f32) < required_level {
                if GameMode::is_single_player() {
                    package
                        .state
                        .set(NeuroNetShipTraderPackageState::PackageLevelTooLow);
                }
            } else if rank > self.base_feeling.get() {
                package
                    .state
                    .set(NeuroNetShipTraderPackageState::PackageRankTooLow);
            }
        }

        self.packages.borrow_mut()[..shown_package_count as usize]
            .sort_by_key(|package| package.state.get());

        let controls = self.controls();
        for package_index in 0..shown_package_count {
            let package = element(&self.packages, package_index);
            let index = package_index as usize;
            let mut buffer = String::new();
            if let Some(icon) = &controls.ship_icons[index] {
                icon.set_model(
                    current(&package.icon_model).expect("The package has no icon."),
                    None,
                );
            }
            controls.names[index].replace_text_ids(package.ids_name.get());
            controls.class_texts[index]
                .replace_text_ids(Self::SHIP_CLASS_NAMES[package.ship_class.get() as usize]);
            NeuroNetInventoryBase::format_number(
                &mut buffer,
                package.price.get(),
                NeuroNetInventoryBase::IDS_CURRENCY_SYMBOL,
            );
            controls.price_texts[index].replace_text(Some(&buffer));

            let grayed = package.state.get() != NeuroNetShipTraderPackageState::PackageForSale;
            let dark = Rgba::new_u8_u8_u8_u8(0x80, 0x80, 0x80, 0xFF);
            controls.name_frames[index].set_custom_color(dark, grayed);
            controls.icon_frames[index].set_custom_color(dark, grayed);
            let light = Rgba::new_u8_u8_u8_u8(0xC0, 0xC0, 0xC0, 0xFF);
            controls.names[index].set_custom_color(light, grayed);
            controls.class_texts[index].set_custom_color(light, grayed);
            controls.price_texts[index].set_custom_color(light, grayed);
        }

        if chosen_market_index >= 0
            && let Some(package_index) = (0..shown_package_count).find(|&index| {
                element(&self.packages, index).market_index.get() == chosen_market_index
            })
        {
            self.choose(package_index);
        }
    }
}

impl LinkTree<dyn Window3D> for NeuroNetShipTrader {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetShipTrader {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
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
        let locations = LocationController::instance();
        let market = locations.require_market(locations.current_base.get());
        let mut ship_goods = Vec::new();
        self.shown_package_count
            .set(market.find_goods(&mut ship_goods, GoodType::Ship));
        if self.shown_package_count.get() == 0 {
            return false;
        }
        self.hovered_package.set(-1);
        self.chosen_package.set(-1);
        self.start_next_drag.set(true);
        self.set_model(
            "Interface\\NeuroNet\\Inventory\\INV_biginforcard.cmp".to_string(),
            None,
        );
        self.base.size.set(WindowSize::new_x_y_z(0.66, 0.64, 0.0));
        self.base
            .mouse_area_offset
            .set(Vector::new(0.64, -0.27, 0.0));
        self.set_controls(NeuroNetShipTraderControlSet::new(
            &self.rc(),
            &market,
            &ship_goods,
        ));

        let spendable_money = Player::cash()
            .wrapping_add(InventoryItems::get_items_value(
                &Player::equipment(),
                0,
                None,
            ))
            .wrapping_add(InventoryItems::get_ship_value(Player::ship_archetype()));
        self.spendable_money.set(spendable_money);
        self.window3_d_base().z_order.set(100);
        self.set_offset(Vector::new(-0.64, 0.33, -1.288));
        self.move_to(self.window3_d_base().transform.get().translation);
        self.base_feeling
            .set(NeuroNetInventoryBase::get_base_feeling());
        if GameMode::is_single_player() {
            Player::request_rank_level();
        }
        self.update_packages();
        self.add_cancel();
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        window3_d_update(self);
        if Player::rank_level() != self.shown_level.get() {
            self.update_packages();
        }
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn on_key(&self, key: VirtualKey, state: WindowKey) -> bool {
        if state.down && key == VirtualKey::Escape {
            self.close();
        }
        false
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
        let controls = self.controls();
        let is_package_control = |window: &Rc<dyn Window3D>, package: i32| {
            let control = window.as_control();
            same_object(
                control.as_ref(),
                Some(&controls.name_frames[package as usize]),
            ) || same_object(
                control.as_ref(),
                Some(&controls.icon_frames[package as usize]),
            )
        };
        for window in self.window3_d_base().children() {
            window.window3_d_base().z_order.set(0);
            if self.hovered_package.get() >= 0
                && is_package_control(&window, self.hovered_package.get())
            {
                window.window3_d_base().z_order.set(1);
            }
            if self.chosen_package.get() >= 0
                && is_package_control(&window, self.chosen_package.get())
            {
                window.window3_d_base().z_order.set(2);
            }
        }
        share_button_sides(&controls.name_frames[..self.shown_package_count.get() as usize]);
        share_button_sides(&controls.icon_frames[..self.shown_package_count.get() as usize]);
        window_control_draw(self);

        if controls.ship_view.hit_test(WindowManager::mouse_position()) {
            if Mouse::left_down() || Mouse::right_down() {
                controls.ship_view.drag(self.start_next_drag.get());
                self.start_next_drag.set(false);
            } else {
                self.start_next_drag.set(true);
            }
        }
    }
}

impl WindowControl for NeuroNetShipTrader {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn close_vendor_window(&self) {
        self.close();
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        match message {
            ControlNotification::MouseEnter | ControlNotification::MouseLeave => {
                let controls = self.controls();
                if let Some((button, frame)) = &controls.own_ship {
                    if same_object(sender, Some(button)) {
                        frame.handle_message(message, None, 0);
                        return false;
                    }
                    if same_object(sender, Some(frame)) {
                        button.handle_message(message, None, 0);
                        return false;
                    }
                }
                let package_index = self.find_package(sender);
                if package_index >= 0 {
                    let name_frame = &controls.name_frames[package_index as usize];
                    let icon_frame = &controls.icon_frames[package_index as usize];
                    if !same_object(sender, Some(name_frame)) {
                        name_frame.handle_message(message, None, 0);
                    }
                    if !same_object(sender, Some(icon_frame)) {
                        icon_frame.handle_message(message, None, 0);
                    }
                    self.hovered_package
                        .set(if message == ControlNotification::MouseEnter {
                            package_index
                        } else {
                            -1
                        });
                }
                false
            }

            ControlNotification::DoubleClicked => {
                let package_index = self.find_package(sender);
                if package_index < 0 {
                    return false;
                }
                let package = element(&self.packages, package_index);
                if package.price.get() > self.spendable_money.get()
                    || package.state.get() != NeuroNetShipTraderPackageState::PackageForSale
                {
                    return false;
                }
                let market_index = package.market_index.get();
                NavBar::resume_pending_entry(false);
                NavBar::restore_entries();
                self.buy(market_index);
                true
            }

            ControlNotification::Clicked => {
                let controls = self.controls();
                if same_object(sender, Some(&controls.close_button)) {
                    self.close();
                    return true;
                }
                if same_object(sender, Some(&controls.buy_button)) {
                    self.buy(
                        element(&self.packages, self.chosen_package.get())
                            .market_index
                            .get(),
                    );
                    return true;
                }
                let package_index = self.find_package(sender);
                if package_index >= 0 {
                    self.choose(package_index);
                    return true;
                }
                if let Some((button, frame)) = &controls.own_ship
                    && (same_object(sender, Some(button)) || same_object(sender, Some(frame)))
                {
                    self.choose(Self::CHOSEN_OWN_SHIP);
                    return true;
                }
                false
            }
            _ => false,
        }
    }
}

impl IDataViewOwner for NeuroNetShipTrader {}

impl EventIHandler for NeuroNetShipTrader {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event == UserCommand::StackableCancel {
            self.close();
            return true;
        }
        false
    }
}

pub struct NeuroNetShipTraderControlSet {
    pub this: Weak<Self>,
    pub close_button: Rc<dyn ButtonControl>,
    pub name_frames: Vec<Rc<dyn WireButtonControl>>,
    pub icon_frames: Vec<Rc<dyn WireButtonControl>>,
    pub ship_icons: Vec<Option<Rc<StaticControl>>>,
    pub names: Vec<Rc<dyn TextControl>>,
    pub price_texts: Vec<Rc<dyn TextControl>>,
    pub class_texts: Vec<Rc<dyn TextControl>>,
    pub ship_view: Rc<dyn ShipViewControl>,
    pub facts: Rc<dyn RichTextWindow>,
    pub statistics: Rc<dyn RichTextWindow>,
    pub values: Rc<dyn RichTextWindow>,
    pub buy_button: Rc<dyn WireButtonControl>,
    pub view_name: Rc<dyn TextControl>,
    pub view_class: Rc<dyn TextControl>,
    pub buy_text: Rc<dyn TextControl>,
    pub cash: Rc<dyn TextControl>,
    pub welcome: Rc<dyn TextControl>,
    pub welcome_line: Rc<StaticControl>,
    pub welcome_help: Rc<dyn TextControl>,
    pub error_help: Rc<dyn TextControl>,
    pub own_ship: Option<(Rc<dyn WireButtonControl>, Rc<dyn WireButtonControl>)>,
}

impl NeuroNetShipTraderControlSet {
    pub fn new(
        window: &Rc<NeuroNetShipTrader>,
        market: &Rc<LocationMarket>,
        ship_goods: &[Rc<LocationMarketGood>],
    ) -> Rc<Self> {
        let mut name_frames: Vec<Rc<dyn WireButtonControl>> = Vec::new();
        let mut icon_frames: Vec<Rc<dyn WireButtonControl>> = Vec::new();
        let mut ship_icons = Vec::new();
        let mut names = Vec::new();
        let mut price_texts = Vec::new();
        let mut class_texts = Vec::new();
        let mut buffer = String::new();
        let zero = Vector::new(0.0, 0.0, 0.0);

        let close_button = window.create_button_control(
            Some("ShipTraderCancelButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\X.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(1.25, -0.04, 0.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CANCEL,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );

        if window.shown_package_count.get() > NeuroNetShipTrader::PACKAGE_COUNT {
            window
                .shown_package_count
                .set(NeuroNetShipTrader::PACKAGE_COUNT);
        }
        for package_index in 0..window.shown_package_count.get() {
            let package = element(&window.packages, package_index);
            let mut ids_name = StringId::None;
            let mut price = 0i32;
            let mut ship_icon = None;
            package.market_index.set(package_index);
            package
                .good_id
                .set(ship_goods[package_index as usize].entry.good_id.get());
            let info = GoodList::find_by_id(package.good_id.get());
            *package.info.borrow_mut() = info.clone();
            package.ship_class.set(0);
            if let Some(info) = info
                && let Some(hull) = GoodList::find_by_id(info.hull_good_id.get())
            {
                let ship = Archetype::require_ship(hull.ship_archetype_id.get());
                package
                    .ship_class
                    .set(NeuroNetShipTrader::shown_ship_class(&ship));
                ids_name = ship.archetype_root_base().ids_name.get();
                price = FloatConversion::float_to_int(market.get_price(hull.good_id.get()));
                for part in &current(&info.loadout.equip) {
                    let good = GoodList::get_good_id(part.get_archetype_id());
                    if good.is_valid() {
                        let value = FloatConversion::float_to_int(
                            market.get_price(good) * part.get_status(),
                        );
                        price = price.wrapping_add(value.wrapping_mul(part.get_count()));
                    }
                }

                if let Some(ship_good) =
                    GoodList::get().find_by_ship_archetype(hull.ship_archetype_id.get())
                {
                    let item_icon = ship_good.item_icon.borrow().value();
                    let name = format!("ShipTraderShipMesh{package_index}");
                    let icon = window.create_static(
                        Some(&name),
                        StaticSpec {
                            model: Some(&item_icon),
                            position: Vector::new(
                                0.277,
                                0.13 - package_index as f32 * 0.068,
                                -1.288,
                            ),
                            hardpoint: None,
                            size: Vector::new(0.036, 0.041, 0.0),
                            z_enable: false,
                            z_clear: false,
                            no_mesh_render: false,
                            no_wire_render: true,
                            no_coloring: true,
                            render_to_window: true,
                            force_radius: 80,
                        },
                    );
                    icon.window3_d_base().pickable.set(false);
                    ship_icon = Some(icon);
                    *package.icon_model.borrow_mut() = Some(item_icon);
                }
            }
            ship_icons.push(ship_icon);

            let row_offset = package_index as f32 * 0.068;
            let name = format!("ShipTraderShipNameIconFrame{package_index}");
            icon_frames.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vector::new(0.916, -0.2 - row_offset, 0.0),
                    size: Vector::new(0.035, 0.0335, 0.0),
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("ShipTraderShipNameFrame{package_index}");
            name_frames.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vector::new(1.098, -0.2 - row_offset, 0.0),
                    size: Vector::new(0.138, 0.034, 0.0),
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("ShipTraderShipName{package_index}");
            names.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(0.97, -0.167 - row_offset, 0.0),
                    hardpoint: None,
                    width: 0.264,
                    height: 0.03,
                    ids: ids_name,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ));
            package.ids_name.set(ids_name);
            let name = format!("ShipTraderShipClass{package_index}");
            class_texts.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(0.97, -0.195 - row_offset, 0.0),
                    hardpoint: None,
                    width: 0.15,
                    height: 0.03,
                    ids: NeuroNetShipTrader::SHIP_CLASS_NAMES[package.ship_class.get() as usize],
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ));
            let name = format!("ShipTraderShipPrice{package_index}");
            let price_text = window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(1.078, -0.195 - row_offset, 0.0),
                    hardpoint: None,
                    width: 0.153,
                    height: 0.03,
                    ids: ids_name,
                    justification: TextAlignment::Far,
                    tool_tip: StringId::None,
                },
                true,
            );
            NeuroNetInventoryBase::format_number(
                &mut buffer,
                price,
                NeuroNetInventoryBase::IDS_CURRENCY_SYMBOL,
            );
            price_text.replace_text(Some(&buffer));
            price_texts.push(price_text);
            package.price.set(price);
        }

        let ship_view = window.create_ship_view(
            Some("ShipTrader3DShip"),
            ShipViewSpec {
                rotation_speed: zero,
                offset: Vector::new(0.005, 0.078, -1.288),
                ypr: zero,
                view_size: Vector::new(0.18, -0.162, 0.0),
                hardpoint: None,
                rectangle_color: Rgba::new_u8_u8_u8_u8(12, 220, 255, 255),
                wire_color: Rgba::new_u8_u8_u8_u8(255, 255, 255, 255),
            },
        );
        let view_name = window.create_text(
            Some("ShipTraderViewName"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(0.647, -0.031, 0.0),
                hardpoint: None,
                width: 0.367,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let view_class = window.create_text(
            Some("ShipTraderViewClass"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(0.647, -0.07, 0.0),
                hardpoint: None,
                width: 0.367,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let buy_button = window.create_button(
            Some("ShipTraderBuyButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(0.642, -0.472, 0.0),
                size: Vector::new(0.15, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetShipTrader::IDS_BUY_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let buy_text = window.create_text(
            Some("ShipTraderBuytext"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(0.64, -0.465, 0.0),
                hardpoint: None,
                width: 0.198,
                height: 0.03,
                ids: NeuroNetShipTrader::IDS_BUY,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let facts = window.create_rich_text(
            Some("ShipInfoCard_Facts"),
            0.4,
            0.2,
            Vector::new(-0.42, -0.164, -1.0),
            true,
        );
        let statistics = window.create_rich_text(
            Some("ShipInfoCard_Stats"),
            0.24,
            0.2,
            Vector::new(0.01, -0.164, -1.0),
            true,
        );
        let values = window.create_rich_text(
            Some("ShipInfoCard_Values"),
            0.14,
            0.2,
            Vector::new(0.27, -0.164, -1.0),
            true,
        );
        let cash = window.create_text(
            Some("PlayerCash"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.23, -0.137, 0.0),
                hardpoint: None,
                width: 0.413,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        NeuroNetInventoryBase::format_number(
            &mut buffer,
            Player::cash(),
            ResourceStrings::IDS_CREDITS_PREFIX,
        );
        cash.replace_text(Some(&buffer));
        window.create_text(
            Some("ShipTraderTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(1.07, -0.085, 0.0),
                hardpoint: None,
                width: 0.422,
                height: 0.03,
                ids: NeuroNetShipTrader::IDS_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );

        let mut own_ship = None;
        let ship_archetype_id = Player::ship_archetype();
        if ship_archetype_id != ArchetypeId::none() {
            window.create_text(
                Some("ShipTraderCurrentShipText"),
                TextSpec {
                    font: Some("PageHeader"),
                    position: Vector::new(0.235, -0.085, 0.0),
                    hardpoint: None,
                    width: 0.41,
                    height: 0.03,
                    ids: NeuroNetShipTrader::IDS_CURRENT_SHIP,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            );
            if let Some(ship) = Archetype::get_ship(ship_archetype_id) {
                if let Some(ship_good) = GoodList::get().find_by_ship_archetype(ship_archetype_id) {
                    let item_icon = ship_good.item_icon.borrow().value();
                    let own_ship_model = window.create_static(
                        Some("ShipTraderCurrentShipMesh"),
                        StaticSpec {
                            model: Some(&item_icon),
                            position: Vector::new(-0.557, 0.13, -1.288),
                            hardpoint: None,
                            size: Vector::new(0.035, 0.041, 0.0),
                            z_enable: false,
                            z_clear: false,
                            no_mesh_render: false,
                            no_wire_render: true,
                            no_coloring: true,
                            render_to_window: true,
                            force_radius: 80,
                        },
                    );
                    own_ship_model.window3_d_base().pickable.set(false);
                }
                own_ship = Some((
                    window.create_button(
                        Some("ShipTraderCurrentShip"),
                        WireButtonSpec {
                            sound: Some("ui_item_select"),
                            position: Vector::new(0.082, -0.2, 0.0),
                            size: Vector::new(0.035, 0.0335, 0.0),
                            white: false,
                            tool_tip: StringId::None,
                            command: UserCommand::None,
                            sides: None,
                        },
                    ),
                    window.create_button(
                        Some("ShipTraderCurrentShipFrame"),
                        WireButtonSpec {
                            sound: Some("ui_item_select"),
                            position: Vector::new(0.264, -0.2, 0.0),
                            size: Vector::new(0.138, 0.034, 0.0),
                            white: false,
                            tool_tip: StringId::None,
                            command: UserCommand::None,
                            sides: None,
                        },
                    ),
                ));
                window.create_text(
                    Some("ShipTraderCurrentShipName"),
                    TextSpec {
                        font: Some("ItemName"),
                        position: Vector::new(0.135, -0.167, 0.0),
                        hardpoint: None,
                        width: 0.26,
                        height: 0.03,
                        ids: ship.archetype_root_base().ids_name.get(),
                        justification: TextAlignment::Near,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                window
                    .own_ship_class
                    .set(NeuroNetShipTrader::shown_ship_class(&ship));
                window.create_text(
                    Some("ShipTraderCurrentShipClass"),
                    TextSpec {
                        font: Some("ItemName"),
                        position: Vector::new(0.135, -0.198, 0.0),
                        hardpoint: None,
                        width: 0.146,
                        height: 0.03,
                        ids: NeuroNetShipTrader::SHIP_CLASS_NAMES
                            [window.own_ship_class.get() as usize],
                        justification: TextAlignment::Near,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                let value = InventoryItems::get_ship_value(ship_archetype_id);
                let text = window.create_text(
                    Some("ShipTraderCurrentShipPrice"),
                    TextSpec {
                        font: Some("ItemName"),
                        position: Vector::new(0.258, -0.198, 0.0),
                        hardpoint: None,
                        width: 0.14,
                        height: 0.03,
                        ids: FormattedStringIds::IDS_SPACE,
                        justification: TextAlignment::Far,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                NeuroNetInventoryBase::format_number(
                    &mut buffer,
                    value,
                    NeuroNetInventoryBase::IDS_CURRENCY_SYMBOL,
                );
                text.replace_text(Some(&buffer));
            }
        }
        ship_view.hide();
        buy_button.hide();
        buy_text.hide();
        view_name.hide();
        view_class.hide();

        let welcome = window.create_text(
            Some("WelcomeText"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(0.645, -0.061, 0.0),
                hardpoint: None,
                width: 0.37,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        welcome.block().set_wrap(true);
        let welcome_line = window.create_static(
            Some("WelcomeLine"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\partitionline.3db"),
                position: Vector::new(0.0, 0.159, -1.288),
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let welcome_help = window.create_text(
            Some("WelcomeHelp"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.657, -0.217, 0.0),
                hardpoint: None,
                width: 0.35,
                height: 0.06,
                ids: NeuroNetShipTrader::IDS_WELCOME_HELP,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        welcome_help.block().set_wrap(true);
        let base_name = LocationController::instance().get_base_name();
        if base_name != StringId::None {
            let dealer = ResourceStrings::load(NeuroNetShipTrader::IDS_SHIP_DEALER, 64);
            let base = ResourceStrings::load(base_name, 64);
            let format = ResourceStrings::load(NeuroNetShipTrader::IDS_WELCOME, 63);
            let text = ResourceFormat::format_wide(&format, &[base.into(), dealer.into()]);
            welcome.replace_text(Some(&to_upper_invariant(&text)));
        }
        let error_help = window.create_text(
            Some("ErrorHelp"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.657, -0.438, 0.0),
                hardpoint: None,
                width: 0.37,
                height: 0.06,
                ids: NeuroNetShipTrader::IDS_NOT_ENOUGH_MONEY,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        error_help.hide();
        error_help.block().set_wrap(true);
        error_help.set_custom_color(Rgba::new_u8_u8_u8_u8(255, 255, 255, 255), true);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            close_button,
            name_frames,
            icon_frames,
            ship_icons,
            names,
            price_texts,
            class_texts,
            ship_view,
            facts,
            statistics,
            values,
            buy_button,
            view_name,
            view_class,
            buy_text,
            cash,
            welcome,
            welcome_line,
            welcome_help,
            error_help,
            own_ship,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_own_ship(&self) -> (Rc<dyn WireButtonControl>, Rc<dyn WireButtonControl>) {
        self.own_ship
            .clone()
            .expect("The window shows no ship of the player.")
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NeuroNetShipTraderPackageState {
    #[default]
    PackageForSale = 0,
    PackageLevelTooLow = 1,
    PackageRankTooLow = 2,
}

#[derive(Default)]
pub struct NeuroNetShipTraderPackage {
    pub this: Weak<Self>,
    pub good_id: Cell<GoodId>,
    pub info: RefCell<Option<Rc<GoodInfo>>>,
    pub price: Cell<i32>,
    pub ship_class: Cell<i32>,
    pub state: Cell<NeuroNetShipTraderPackageState>,
    pub required_level: Cell<i32>,
    pub icon_model: RefCell<Option<String>>,
    pub ids_name: Cell<StringId>,
    pub market_index: Cell<i32>,
}

impl NeuroNetShipTraderPackage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            good_id: Cell::new(Default::default()),
            info: RefCell::new(Default::default()),
            price: Cell::new(Default::default()),
            ship_class: Cell::new(Default::default()),
            state: Cell::new(Default::default()),
            required_level: Cell::new(Default::default()),
            icon_model: RefCell::new(Default::default()),
            ids_name: Cell::new(Default::default()),
            market_index: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
