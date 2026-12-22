use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::CargoBarControl;
use crate::interface::CargoBarSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::HardpointTypes;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::ScrollRange;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::ToggleButtonControl;
use crate::interface::UIScroll;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::WireButtonControl;
use crate::interface::WireButtonSpec;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_setup;
use crate::interface::window3_d_update;
use crate::screens::Messaging;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::Player;
use crate::screens::current;
use crate::screens::first_material_library;
use crate::screens::same_object;
use crate::screens::share_button_sides;
use crate::screens::size_to_model;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeEquippedObject;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseId;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GoodList;
use liberty_game::common::HardpointType;
use liberty_game::common::NicknameId;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetRepair {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    items: RefCell<Vec<Rc<NeuroNetRepairRepairItem>>>,
    scroll_position: Cell<i32>,
    controls: RefCell<Option<Rc<NeuroNetRepairControlSet>>>,
    hovered_row: Cell<i32>,
    equipment_version: Cell<i32>,
    groups_version: Cell<i32>,
    hull_status: Cell<f32>,
}

impl NeuroNetRepair {
    pub const ROW_COUNT: i32 = 9;
    pub const REPAIR_PRICE_SHARE: f32 = 0.3;
    pub const IDS_REPAIR_TIP: StringId = StringId(1080);
    pub const IDS_REPAIR: StringId = StringId(1063);
    pub const IDS_CHECK_TIP: StringId = StringId(1082);
    pub const IDS_ITEM_NAME: StringId = StringId(1014);
    pub const IDS_ITEM_PRICE: StringId = StringId(1038);
    pub const IDS_HEALTH_TIP: StringId = StringId(1084);
    pub const IDS_LIST_TITLE: StringId = StringId(1192);
    pub const IDS_TOGGLE_TIP: StringId = StringId(1081);
    pub const IDS_TOTAL_COST: StringId = StringId(1193);
    pub const IDS_NOT_ENOUGH_CASH: StringId = StringId(1194);
    pub const IDS_HULL: StringId = StringId(1064);
    pub const IDS_COLLISION_GROUP: StringId = StringId(1065);
    pub const BLACK_BOX: &str = "Interface\\NeuroNet\\Inventory\\repairblackbox.3db";
    pub const HEALTH_GOOD: Rgba = Rgba {
        r: 75,
        g: 194,
        b: 48,
        a: 255,
    };
    pub const HEALTH_DAMAGED: Rgba = Rgba {
        r: 245,
        g: 234,
        b: 38,
        a: 255,
    };
    pub const HEALTH_CRITICAL: Rgba = Rgba {
        r: 255,
        g: 38,
        b: 38,
        a: 255,
    };
    pub const GOOD_HEALTH_PERCENT: i32 = 70;
    pub const DAMAGED_HEALTH_PERCENT: i32 = 30;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            items: RefCell::new(Vec::new()),
            scroll_position: Cell::new(0),
            controls: RefCell::new(None),
            hovered_row: Cell::new(-1),
            equipment_version: Cell::new(-1),
            groups_version: Cell::new(-1),
            hull_status: Cell::new(-1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn get_total(&self) -> i32 {
        self.items
            .borrow()
            .iter()
            .filter(|item| item.checked.get())
            .fold(0i32, |total, item| total.wrapping_add(item.price))
    }
    fn update_total(&self) {
        self.controls()
            .total_cost
            .replace_text(Some(&self.get_total().to_string()));
    }
    fn update_cash(&self) {
        let mut text = String::new();
        NeuroNetInventoryBase::format_number(
            &mut text,
            Player::cash(),
            ResourceStrings::IDS_CREDITS_PREFIX,
        );
        self.controls().player_cash.replace_text(Some(&text));
    }
    fn detach(&self) {
        self.hide();
        WindowManager::set_parent(Some(&self.window3_d_rc()), None);
    }
    fn close(&self) {
        self.detach();
        NavBar::resume_pending_entry(false);
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    fn controls(&self) -> Rc<NeuroNetRepairControlSet> {
        current(&self.controls).expect("The repair window has no controls.")
    }
    fn set_controls(&self, value: Rc<NeuroNetRepairControlSet>) {
        *self.controls.borrow_mut() = Some(value);
    }
    fn build_list(&self) {
        self.items.borrow_mut().clear();
        let add = |item: Rc<NeuroNetRepairRepairItem>| self.items.borrow_mut().push(item);

        let locations = LocationController::instance();
        let repair_cost = locations
            .required_current_base_data()
            .ship_repair_cost
            .get();
        let hull_status = Player::hull_status();
        let mut price = 0;
        let ship = if Player::ship_archetype() != ArchetypeId::none() {
            Archetype::get_ship(Player::ship_archetype())
        } else {
            None
        };
        if let Some(ship) = &ship {
            price = FloatConversion::float_to_int(
                (1.0 - hull_status) * ship.archetype_root_base().hit_points.get() * repair_cost,
            );
        }
        if hull_status != 1.0 && price == 0 {
            price = 1;
        }
        if price > 0 {
            add(NeuroNetRepairRepairItem::new(
                NeuroNetRepairRepairType::RepairHull,
                0,
                Self::IDS_HULL,
                price,
                hull_status,
                None,
                None,
            ));
        }

        for group in Player::collision_groups() {
            if group.health == 1.0 {
                continue;
            }
            let mut name = Self::IDS_COLLISION_GROUP;
            let mut group_price = 0;
            if let Some(group_archetype) = ship
                .as_ref()
                .and_then(|ship| ship.get_group_by_id(group.id))
            {
                name = NeuroNet::get_part_name(group_archetype.r#type.get());
                group_price = FloatConversion::double_to_int(
                    (1.0 - group.health) as f64
                        * group_archetype.hit_points.get() as f64
                        * repair_cost as f64,
                );
            }
            if group_price == 0 {
                group_price = 1;
            }
            add(NeuroNetRepairRepairItem::new(
                NeuroNetRepairRepairType::RepairGroup,
                group.id,
                name,
                group_price,
                group.health,
                None,
                None,
            ));
        }

        let market = locations.require_market(locations.current_base.get());
        for mounted in &current(&Player::equipment().equip) {
            if HardpointTypes::of_equipment(mounted.get_archetype_id(), &mut None, &mut None)
                == HardpointType::Cargo
            {
                continue;
            }

            let good = GoodList::get_good_id(mounted.get_archetype_id());
            let good_price = FloatConversion::float_to_int(market.get_price(good)) as u32;
            let unit_cost =
                FloatConversion::float_to_int(good_price as f32 * Self::REPAIR_PRICE_SHARE) as u32;
            let cost = unit_cost as f32 * (1.0 - mounted.get_status()) * mounted.get_count() as f32;
            let Some(equipment_archetype) = Archetype::get_equipment(mounted.get_archetype_id())
            else {
                continue;
            };
            let ids_name = equipment_archetype.archetype_root_base().ids_name.get();
            if ids_name == StringId::None || mounted.get_status() == 1.0 {
                continue;
            }

            let mut model;
            let mut materials = None;
            if let Some(good_info) = GoodList::find_by_id(good) {
                model = good_info.item_icon.borrow().value();
                if model.is_empty() {
                    model = good_info.shop_archetype.borrow().value();
                    materials = first_material_library(&equipment_archetype);
                }
            } else {
                model = equipment_archetype
                    .archetype_root_base()
                    .archetype_file
                    .borrow()
                    .value();
                materials = first_material_library(&equipment_archetype);
            }

            let mut repair_price = FloatConversion::float_to_int(cost);
            if repair_price == 0 {
                repair_price = 1;
            }
            add(NeuroNetRepairRepairItem::new(
                NeuroNetRepairRepairType::RepairEquipment,
                mounted.get_id(),
                ids_name,
                repair_price,
                mounted.get_status(),
                Some(model),
                materials,
            ));
        }

        let last = self.items.borrow().len() as i32 - 1;
        self.controls().scroll.set_scroll_range(0, last);
    }
    fn refresh(&self) {
        let controls = self.controls();
        let items = current(&self.items);
        let first = self.scroll_position.get() as u32 as usize;
        for row in 0..Self::ROW_COUNT as usize {
            let item_name = &controls.item_names[row];
            let item_price = &controls.item_prices[row];
            let check_box = &controls.check_boxes[row];
            let small_icon = &controls.small_icons[row];
            let health_bar = &controls.health_bars[row];
            let item = items.get(first.saturating_add(row));
            let shown = item.is_some();
            let actives: [&Window3DBase; 6] = [
                item_name.window3_d_base(),
                item_price.window3_d_base(),
                check_box.window3_d_base(),
                controls.check_box_frames[row].window3_d_base(),
                controls.icon_frames[row].window3_d_base(),
                controls.text_areas[row].window3_d_base(),
            ];
            let Some(item) = item else {
                item_name.replace_text_ids(StringId::None);
                item_price.replace_text_ids(StringId::None);
                for base in actives {
                    base.active.set(shown);
                }
                health_bar.hide();
                check_box.state.set(true);
                small_icon.hide();
                continue;
            };
            for base in actives {
                base.active.set(shown);
            }
            small_icon.show();
            health_bar.show();

            item_name.replace_text_ids(item.ids_name);
            item_price.replace_text(Some(&item.price.to_string()));
            check_box.state.set(!item.checked.get());
            match &item.icon_model {
                None => small_icon.set_model(Self::BLACK_BOX.to_string(), None),
                Some(icon_model) => {
                    small_icon.set_model(icon_model.clone(), item.icon_materials.as_deref())
                }
            }

            health_bar.set_amount(100, item.health_percent);
            let color = if item.health_percent >= Self::GOOD_HEALTH_PERCENT {
                Self::HEALTH_GOOD
            } else if item.health_percent >= Self::DAMAGED_HEALTH_PERCENT {
                Self::HEALTH_DAMAGED
            } else {
                Self::HEALTH_CRITICAL
            };
            health_bar.color.set(color);
        }
    }
    fn repair(&self) {
        let total = self.get_total();
        if Player::cash() < total {
            return;
        }

        Player::request_remove_cash(total);
        let mut groups = Player::collision_groups();
        let equipment = EquipmentItemList::duplicate(&Player::equipment());
        let mut groups_changed = false;
        let mut equipment_changed = false;

        for item in &current(&self.items) {
            if !item.checked.get() {
                continue;
            }
            match item.r#type {
                NeuroNetRepairRepairType::RepairHull => Player::request_hull_status(1.0),
                NeuroNetRepairRepairType::RepairGroup => {
                    for group in groups.iter_mut().filter(|group| group.id == item.id) {
                        group.health = 1.0;
                        groups_changed = true;
                    }
                }
                NeuroNetRepairRepairType::RepairEquipment => {
                    for mounted in equipment
                        .equip
                        .borrow()
                        .iter()
                        .filter(|mounted| mounted.get_id() == item.id)
                    {
                        mounted.status.set(1.0);
                        equipment_changed = true;
                    }
                }
            }
        }

        if groups_changed {
            Player::request_collision_groups(&groups);
        }
        if equipment_changed {
            Player::request_equipment(&equipment);
        }
        self.update_cash();
    }
    pub fn is_needed() -> bool {
        if Player::hull_status() != 1.0 {
            return true;
        }
        if Player::collision_groups()
            .iter()
            .any(|group| group.health != 1.0)
        {
            return true;
        }
        current(&Player::equipment().equip).iter().any(|mounted| {
            mounted.get_status() != 1.0
                && HardpointTypes::of_equipment(mounted.get_archetype_id(), &mut None, &mut None)
                    != HardpointType::Cargo
        })
    }
}

impl LinkTree<dyn Window3D> for NeuroNetRepair {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetRepair {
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
        self.set_model(
            "Interface\\NeuroNet\\Inventory\\repair_bakgrnd.cmp".to_string(),
            None,
        );
        size_to_model(self);

        self.set_controls(NeuroNetRepairControlSet::new(&self.rc()));

        self.update_cash();
        self.add_cancel();
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if LocationController::instance().current_base.get() == BaseId::none() {
            WindowManager::destroy(Some(&self.window3_d_rc()));
            return;
        }

        window3_d_update(self);
        if self.equipment_version.get() != Player::equipment_version()
            || self.groups_version.get() != Player::collision_groups_version()
            || Player::hull_status() != self.hull_status.get()
        {
            self.equipment_version.set(Player::equipment_version());
            self.groups_version.set(Player::collision_groups_version());
            self.hull_status.set(Player::hull_status());
            self.build_list();
            self.refresh();
            self.update_total();
            self.update_cash();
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
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        if NeuroNet::is_unavailable() {
            return;
        }

        let controls = self.controls();
        let total = self.get_total();
        if total == 0 {
            controls.not_enough_cash.hide();
            controls.repair_button.hide();
            controls.repair_text.hide();
        } else {
            let not_enough = total > Player::cash();
            controls.not_enough_cash.set_shown(not_enough);
            controls.repair_button.set_shown(!not_enough);
            controls.repair_text.set_shown(!not_enough);
        }

        for window in self.window3_d_base().children() {
            window
                .window3_d_base()
                .z_order
                .set(NeuroNet::ORDER_CONTROLS);
            if self.hovered_row.get() >= 0 {
                let row = self.hovered_row.get() as usize;
                let control = window.as_control();
                if same_object(control.as_ref(), Some(&controls.check_box_frames[row]))
                    || same_object(control.as_ref(), Some(&controls.icon_frames[row]))
                    || same_object(control.as_ref(), Some(&controls.text_areas[row]))
                {
                    window.window3_d_base().z_order.set(NeuroNet::ORDER_HOVER);
                }
            }
        }

        share_button_sides(&controls.icon_frames);
        share_button_sides(&controls.text_areas);
        share_button_sides(&controls.check_box_frames);
        window_control_draw(self);
    }
}

impl WindowControl for NeuroNetRepair {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_at(&self, offset: Vector) {
        self.set_offset(offset);
        self.move_to(self.window3_d_base().transform.get().translation);
        InterfaceSound::play_or_restart(InterfaceSoundId::WindowOpen);
    }
    fn close_vendor_window(&self) {
        self.detach();
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        match message {
            ControlNotification::MouseEnter | ControlNotification::MouseLeave => {
                let controls = self.controls();
                for row in 0..Self::ROW_COUNT as usize {
                    let parts: [Rc<dyn WindowControl>; 4] = [
                        controls.check_box_frames[row].clone(),
                        controls.check_boxes[row].clone(),
                        controls.icon_frames[row].clone(),
                        controls.text_areas[row].clone(),
                    ];
                    if parts.iter().any(|part| same_object(sender, Some(part))) {
                        if message == ControlNotification::MouseEnter {
                            self.hovered_row.set(row as i32);
                        } else if self.hovered_row.get() == row as i32 {
                            self.hovered_row.set(-1);
                        }
                        for part in parts.iter().filter(|part| !same_object(sender, Some(part))) {
                            part.handle_message(message, None, 0);
                        }
                        break;
                    }
                }
            }

            ControlNotification::ToggleChanged => {
                let controls = self.controls();
                for row in 0..Self::ROW_COUNT {
                    let check_box = &controls.check_boxes[row as usize];
                    if same_object(sender, Some(check_box)) {
                        let index = self.scroll_position.get().wrapping_add(row) as u32 as usize;
                        if let Some(item) = self.items.borrow().get(index) {
                            item.checked.set(!check_box.state.get());
                        }
                    }
                }
                self.update_total();
            }

            ControlNotification::ScrollChanged => {
                if same_object(sender, Some(&self.controls().scroll)) {
                    self.scroll_position.set(value);
                    self.refresh();
                }
            }

            ControlNotification::Clicked => {
                let controls = self.controls();
                for row in 0..Self::ROW_COUNT as usize {
                    if same_object(sender, Some(&controls.icon_frames[row]))
                        || same_object(sender, Some(&controls.text_areas[row]))
                    {
                        let check_box = &controls.check_boxes[row];
                        check_box.state.set(!check_box.state.get());
                        let check_box: Rc<dyn WindowControl> = check_box.clone();
                        self.handle_message(
                            ControlNotification::ToggleChanged,
                            Some(&check_box),
                            0,
                        );
                        return false;
                    }
                }
                if same_object(sender, Some(&controls.repair_button)) {
                    self.repair();
                    Messaging::say(NicknameId::create(Some("repair_complete")));
                    return false;
                }
                if same_object(sender, Some(&controls.cancel_button)) {
                    self.close();
                    return false;
                }
                if same_object(sender, Some(&controls.toggle_checks)) {
                    for item in &current(&self.items) {
                        item.checked.set(!item.checked.get());
                    }
                    self.refresh();
                    self.update_total();
                }
            }
            _ => {}
        }
        false
    }
}

impl IDataViewOwner for NeuroNetRepair {}

impl EventIHandler for NeuroNetRepair {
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

pub struct NeuroNetRepairControlSet {
    pub this: Weak<Self>,
    pub repair_button: Rc<dyn WireButtonControl>,
    pub cancel_button: Rc<dyn ButtonControl>,
    pub check_boxes: Vec<Rc<ToggleButtonControl>>,
    pub check_box_frames: Vec<Rc<dyn WireButtonControl>>,
    pub icon_frames: Vec<Rc<dyn WireButtonControl>>,
    pub small_icons: Vec<Rc<StaticControl>>,
    pub text_areas: Vec<Rc<dyn WireButtonControl>>,
    pub item_names: Vec<Rc<dyn TextControl>>,
    pub item_prices: Vec<Rc<dyn TextControl>>,
    pub health_bars: Vec<Rc<CargoBarControl>>,
    pub scroll: Rc<dyn UIScroll>,
    pub toggle_checks: Rc<dyn ButtonControl>,
    pub total_cost: Rc<dyn TextControl>,
    pub repair_text: Rc<dyn TextControl>,
    pub player_cash: Rc<dyn TextControl>,
    pub not_enough_cash: Rc<dyn TextControl>,
}

impl NeuroNetRepairControlSet {
    pub fn new(window: &Rc<NeuroNetRepair>) -> Rc<Self> {
        let mut check_boxes = Vec::new();
        let mut check_box_frames = Vec::new();
        let mut icon_frames = Vec::new();
        let mut small_icons = Vec::new();
        let mut text_areas = Vec::new();
        let mut item_names = Vec::new();
        let mut item_prices = Vec::new();
        let mut health_bars = Vec::new();
        let repair_button = window.create_button(
            Some("RepairOkButton"),
            WireButtonSpec {
                sound: Some("ui_execute_transaction"),
                position: Vector::new(0.0, -0.204, 0.0),
                size: Vector::new(0.133, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetRepair::IDS_REPAIR_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        repair_button.hide();
        let repair_text = window.create_text(
            Some("RepairText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(0.0, -0.216, 0.0),
                hardpoint: None,
                width: 0.265,
                height: 0.06,
                ids: NeuroNetRepair::IDS_REPAIR,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        repair_text.hide();
        let cancel_button = window.create_button_control(
            Some("RepairCancelButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\X.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.22, 0.231, 0.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CANCEL,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        for row in 0..NeuroNetRepair::ROW_COUNT {
            let row_y = 0.141 - row as f32 * 0.0282;
            let check_y = 0.14 - row as f32 * 0.0282;
            let name = format!("RepairCheckBox{row}");
            check_boxes.push(window.create_toggle_button(
                Some(&name),
                ButtonSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\check.3db"),
                    toggled_model: Some(NeuroNetRepair::BLACK_BOX),
                    sound: Some("ui_select_item"),
                    event_name: None,
                    offset: Vector::new(-0.215, check_y, 0.0),
                    hardpoint: None,
                    size: Vector::new(0.014, 0.014, 0.0),
                    no_mesh_render: false,
                    no_color_change: true,
                    tool_tip: NeuroNetRepair::IDS_CHECK_TIP,
                    toggled_tool_tip: StringId::None,
                },
            ));
            let name = format!("RepairCheckBoxFrame{row}");
            check_box_frames.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vector::new(-0.215, check_y, 0.0),
                    size: Vector::new(0.014, 0.014, 0.0),
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("RepairIconFrames{row}");
            icon_frames.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vector::new(-0.176, row_y, 0.0),
                    size: Vector::new(0.014, 0.014, 0.0),
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("RepairSmallIcons{row}");
            let small_icon = window.create_static(
                Some(&name),
                StaticSpec {
                    model: Some(NeuroNetRepair::BLACK_BOX),
                    position: Vector::new(-0.176, row_y, -1.1),
                    hardpoint: None,
                    size: Vector::new(0.014, 0.014, 0.0),
                    z_enable: false,
                    z_clear: false,
                    no_mesh_render: false,
                    no_wire_render: true,
                    no_coloring: false,
                    render_to_window: true,
                    force_radius: 110,
                },
            );
            small_icon.window3_d_base().pickable.set(false);
            small_icons.push(small_icon);
            let name = format!("RepairTextArea{row}");
            text_areas.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vector::new(0.02, row_y, 0.0),
                    size: Vector::new(0.171, 0.014, 0.0),
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("RepairItemName{row}");
            item_names.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(-0.01, row_y, 0.0),
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids: NeuroNetRepair::IDS_ITEM_NAME,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                false,
            ));
            let name = format!("RepairItemPrice{row}");
            item_prices.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(0.136, row_y, 0.0),
                    hardpoint: None,
                    width: 0.105,
                    height: 0.03,
                    ids: NeuroNetRepair::IDS_ITEM_PRICE,
                    justification: TextAlignment::Far,
                    tool_tip: StringId::None,
                },
                false,
            ));
            let name = format!("RepairItemDamage{row}");
            let health_bar = window.create_cargobar(
                Some(&name),
                CargoBarSpec {
                    model: "",
                    offset: Vector::new(-0.176, 0.13 - row as f32 * 0.0282, 0.001),
                    hardpoint_name: None,
                    mouse_size: Vector::new(0.014, 0.002, 0.0),
                    label_ids: NeuroNetRepair::IDS_HEALTH_TIP,
                    color: InterfaceColors::green(),
                },
            );
            health_bar.frame.set(false);
            health_bars.push(health_bar);
        }
        let scroll = window.create_scroll(
            Some("RepairScroll"),
            Vector::new(0.19, 0.14, -1.0),
            0.018,
            0.23,
            ScrollRange {
                first: 0,
                last: 5,
                page: NeuroNetRepair::ROW_COUNT,
            },
            false,
        );
        window.create_text(
            Some("RepairList"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(0.01, 0.233, 0.0),
                hardpoint: None,
                width: 0.483,
                height: 0.03,
                ids: NeuroNetRepair::IDS_LIST_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let toggle_checks = window.create_button_control(
            Some("RepairToggleChecks"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\checktoggle.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(-0.215, -0.13, 0.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetRepair::IDS_TOGGLE_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let player_cash = window.create_text(
            Some("RepairPlayerCash"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.005, 0.192, 0.0),
                hardpoint: None,
                width: 0.488,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        window.create_text(
            Some("RepairTotalCostText"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(-0.067, -0.13, 0.0),
                hardpoint: None,
                width: 0.15,
                height: 0.03,
                ids: NeuroNetRepair::IDS_TOTAL_COST,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let total_cost = window.create_text(
            Some("RepairTotalCost"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.12, -0.13, 0.0),
                hardpoint: None,
                width: 0.15,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Far,
                tool_tip: StringId::None,
            },
            false,
        );
        let not_enough_cash = window.create_text(
            Some("RepairNotEnoughCash"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.005, -0.195, 0.0),
                hardpoint: None,
                width: 0.488,
                height: 0.03,
                ids: NeuroNetRepair::IDS_NOT_ENOUGH_CASH,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        not_enough_cash.hide();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            repair_button,
            cancel_button,
            check_boxes,
            check_box_frames,
            icon_frames,
            small_icons,
            text_areas,
            item_names,
            item_prices,
            health_bars,
            scroll,
            toggle_checks,
            total_cost,
            repair_text,
            player_cash,
            not_enough_cash,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NeuroNetRepairRepairType {
    #[default]
    RepairHull = 0,
    RepairGroup = 1,
    RepairEquipment = 2,
}

#[derive(Default)]
pub struct NeuroNetRepairRepairItem {
    pub this: Weak<Self>,
    pub r#type: NeuroNetRepairRepairType,
    pub id: u16,
    pub ids_name: StringId,
    pub price: i32,
    pub health_percent: i32,
    pub icon_model: Option<String>,
    pub icon_materials: Option<String>,
    pub checked: Cell<bool>,
}

impl NeuroNetRepairRepairItem {
    pub fn new(
        r#type: NeuroNetRepairRepairType,
        id: u16,
        ids_name: StringId,
        price: i32,
        health: f32,
        icon_model: Option<String>,
        icon_materials: Option<String>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#type,
            id,
            ids_name,
            price,
            health_percent: FloatConversion::float_to_int(health * 100.0),
            icon_model,
            icon_materials,
            checked: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
