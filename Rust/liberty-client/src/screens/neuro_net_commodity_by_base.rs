use crate::bases::NavBar;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::common::utf16_length;
use crate::flight::Space;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::MouseRay;
use crate::interface::RichText;
use crate::interface::ScrollRange;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UIScroll;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::window_control_delete;
use crate::interface::window3_d_setup;
use crate::screens::CommodityBase;
use crate::screens::CommoditySetup;
use crate::screens::CommoditySortOrder;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::NeuroNetNavMap;
use crate::screens::Player;
use crate::screens::current;
use crate::screens::element;
use crate::screens::same_object;
use crate::screens::size_to_model;
use crate::screens::to_upper_invariant;
use indexmap::IndexMap;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseDataList;
use liberty_game::common::GoodList;
use liberty_game::common::ObjectId;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::StringId;
use liberty_game::common::Universe;
use liberty_game::common::UniverseBase;
use liberty_game::common::VisitState;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {

    static NEURO_NET_COMMODITY_BY_BASE_BASES: RefCell<Option<Rc<NeuroNetCommodityByBaseCommodityBases>>> = RefCell::new(Default::default());
}

pub struct NeuroNetCommodityByBase {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub archetype_id: Cell<ArchetypeId>,
    pub sort_order: Cell<CommoditySortOrder>,
    pub first_shown_base: Cell<i32>,
    controls: RefCell<Option<Rc<NeuroNetCommodityByBaseControlSet>>>,
}

impl NeuroNetCommodityByBase {
    pub const ROW_COUNT: i32 = 13;
    const SETUP_COLUMNS: [NeuroNetCommodityByBaseSetupColumn; 4] = [
        NeuroNetCommodityByBaseSetupColumn {
            name: "CommodityByBasePriceTitle",
            x: -0.39,
            width: 0.1,
            ids: Self::IDS_PRICE_TITLE,
        },
        NeuroNetCommodityByBaseSetupColumn {
            name: "CommodityByBaseBaseTitle",
            x: -0.099,
            width: 0.26,
            ids: Self::IDS_BASE_TITLE,
        },
        NeuroNetCommodityByBaseSetupColumn {
            name: "CommodityByBaseSystemTitle",
            x: 0.176,
            width: 0.2,
            ids: Self::IDS_SYSTEM_TITLE,
        },
        NeuroNetCommodityByBaseSetupColumn {
            name: "CommodityByBaseBuySellTitle",
            x: -0.272,
            width: 0.1,
            ids: Self::IDS_STOCK_TITLE,
        },
    ];
    pub fn with_static_bases<R>(
        f: impl FnOnce(&RefCell<Option<Rc<NeuroNetCommodityByBaseCommodityBases>>>) -> R,
    ) -> R {
        NEURO_NET_COMMODITY_BY_BASE_BASES.with(f)
    }
    pub const IDS_BASES_TITLE: StringId = StringId(981);
    pub const IDS_PRICE_TITLE: StringId = StringId(982);
    pub const IDS_BASE_TITLE: StringId = StringId(972);
    pub const IDS_SYSTEM_TITLE: StringId = StringId(973);
    pub const IDS_STOCK_TITLE: StringId = StringId(984);
    pub const IDS_STOCKED: StringId = StringId(985);
    pub const IDS_NOT_STOCKED: StringId = StringId(986);
    pub const IDS_LINE_STOCKED: StringId = StringId(997);
    pub const IDS_LINE_BEST: StringId = StringId(989);
    pub const COLUMN_COUNT: i32 = 4;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            archetype_id: Cell::new(ArchetypeId::none()),
            sort_order: Cell::new(CommoditySortOrder::None),
            first_shown_base: Cell::new(0),
            controls: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn controls(&self) -> Rc<NeuroNetCommodityByBaseControlSet> {
        current(&self.controls).expect("The commodity window has no controls.")
    }
    fn set_controls(&self, value: Rc<NeuroNetCommodityByBaseControlSet>) {
        *self.controls.borrow_mut() = Some(value);
    }
    fn handle_click(&self, sender: Option<&Rc<dyn WindowControl>>) -> bool {
        let controls = self.controls();
        if same_object(sender, Some(&controls.close_button)) {
            WindowManager::destroy(Some(&self.window3_d_rc()));
            KeyMap::send_event(UserCommand::Inventory, false);
            return true;
        }
        for (column_index, column_title) in controls.column_titles.iter().enumerate() {
            if same_object(sender, Some(column_title)) {
                self.sort_by(CommoditySortOrder(column_index as i32 + 1));
                return false;
            }
        }
        for (row_index, row) in controls.rows.iter().enumerate() {
            if [&row.base_2, &row.price, &row.system, &row.stock]
                .into_iter()
                .any(|control| same_object(sender, Some(control)))
            {
                let space_object_id = element(
                    &Self::bases().bases,
                    self.first_shown_base.get() + row_index as i32,
                )
                .space_object_id;
                WindowManager::destroy(Some(&self.window3_d_rc()));
                NeuroNetNavMap::set_pending_system(space_object_id);
                return true;
            }
        }
        false
    }
    pub fn fill_rows(&self) {
        let controls = self.controls();
        let bases = current(&Self::bases().bases);
        let base_count = bases.len() as i32;
        for (row_index, row) in controls.rows.iter().enumerate() {
            let base_index = self.first_shown_base.get() + row_index as i32;
            let shown = base_index < base_count;
            row.base_2.set_shown(shown);
            row.price.set_shown(shown);
            row.system.set_shown(shown);
            row.stock.set_shown(shown);
            if !shown {
                continue;
            }

            let base = bases[base_index as usize];
            let price = NeuroNetInventoryBase::format_number(
                &mut String::new(),
                base.price,
                NeuroNetInventoryBase::IDS_CURRENCY_SYMBOL,
            );
            row.price.replace_text(price.as_deref());
            row.stock.replace_text_ids(if base.stocked {
                Self::IDS_STOCKED
            } else {
                Self::IDS_NOT_STOCKED
            });
            row.base_2
                .replace_text(Some(&Self::base_name(base.space_object_id)));
            row.system
                .replace_text(Some(&Self::system_name(base.space_object_id)));
        }

        let hidden_base_count = base_count - Self::ROW_COUNT;
        let scroll_bar = controls.scroll_bar.window3_d_base();
        scroll_bar.active.set(hidden_base_count > 0);
        scroll_bar.visible.set(hidden_base_count > 0);
        if hidden_base_count > 0 {
            controls
                .scroll_bar
                .set_scroll_range(0, hidden_base_count + 2);
        }
    }
    pub fn sort_by(&self, order: CommoditySortOrder) {
        if self.sort_order.get() != order {
            self.sort_order.set(order);
            Self::sort_bases(order);
        }
        self.fill_rows();
    }
    pub fn append_bases(list: &Rc<dyn RenderDisplayList>, archetype_id: ArchetypeId) {
        Self::list_bases(archetype_id);
        Self::sort_bases(CommoditySortOrder::Price);

        for (base_index, base) in current(&Self::bases().bases).iter().enumerate() {
            let price = NeuroNetInventoryBase::format_number(
                &mut String::new(),
                base.price,
                NeuroNetInventoryBase::IDS_CURRENCY_SYMBOL,
            )
            .unwrap_or_default();
            let mut text = format!(
                "\n{price} {}, {}",
                Self::base_name(base.space_object_id),
                Self::system_name(base.space_object_id)
            );
            if base.stocked {
                text.push_str(&ResourceStrings::load(
                    Self::IDS_LINE_STOCKED,
                    NeuroNet::BUFFER_SIZE,
                ));
            }
            if base_index == 0 {
                text.push_str(&ResourceStrings::load(
                    Self::IDS_LINE_BEST,
                    NeuroNet::BUFFER_SIZE,
                ));
            }
            RichText::read(&text, utf16_length(&text), list, false);
        }
    }
    pub fn bases() -> Rc<NeuroNetCommodityByBaseCommodityBases> {
        Self::with_static_bases(|cell| {
            cell.borrow_mut()
                .get_or_insert_with(NeuroNetCommodityByBaseCommodityBases::new)
                .clone()
        })
    }
    pub fn find_name(names: &IndexMap<ObjectId, String>, id: ObjectId) -> String {
        names.get(&id).cloned().unwrap_or_else(|| "???".to_string())
    }
    pub fn base_name(id: ObjectId) -> String {
        Self::find_name(&Self::bases().base_names.borrow(), id)
    }
    pub fn system_name(id: ObjectId) -> String {
        Self::find_name(&Self::bases().system_names.borrow(), id)
    }
    pub fn list_bases(archetype_id: ArchetypeId) {
        let list = Self::bases();
        list.bases.borrow_mut().clear();
        list.base_names.borrow_mut().clear();
        list.system_names.borrow_mut().clear();

        let mut next_base = Universe::get_first_base();
        while let Some(base) = next_base {
            Self::list_base(&list, &base, archetype_id);
            next_base = Universe::get_next_base();
        }
    }
    pub fn compare_price(left: CommodityBase, right: CommodityBase) -> i32 {
        right.price.cmp(&left.price) as i32
    }
    pub fn sort_bases(order: CommoditySortOrder) {
        let compare_names =
            |left: &str, right: &str| AsciiLowerCaseComparer::compare(left, right).cmp(&0);
        let compare_prices = |left: &CommodityBase, right: &CommodityBase| {
            Self::compare_price(*left, *right).cmp(&0)
        };
        let compare_base_names = |left: &CommodityBase, right: &CommodityBase| {
            compare_names(
                &Self::base_name(left.space_object_id),
                &Self::base_name(right.space_object_id),
            )
        };
        let compare = |left: &CommodityBase, right: &CommodityBase| match order {
            CommoditySortOrder::Price => {
                compare_prices(left, right).then_with(|| compare_base_names(left, right))
            }
            CommoditySortOrder::Base => compare_base_names(left, right),
            CommoditySortOrder::System => compare_names(
                &Self::system_name(left.space_object_id),
                &Self::system_name(right.space_object_id),
            )
            .then_with(|| compare_prices(left, right))
            .then_with(|| compare_base_names(left, right)),
            _ => right
                .stocked
                .cmp(&left.stocked)
                .then_with(|| compare_prices(left, right)),
        };

        let list = Self::bases();
        let mut bases = list.bases.take();
        bases.sort_by(compare);
        *list.bases.borrow_mut() = bases;
    }
    pub fn is_blocked() -> bool {
        if !Player::is_docked() {
            if Space::get_player().is_none() {
                return true;
            }
        } else if NavBar::is_vendor_open() || NavBar::is_animating() {
            return true;
        }

        ["NeuroNetMissionMessage", "NN_Trade", "NN_Scanner"]
            .into_iter()
            .any(|name| WindowManager::find(Some(name)).is_some())
            || NeuroNet::is_window_open()
            || WindowManager::neuro_net_dialog_open()
            || FrameTiming::is_suspended()
            || Letterbox::is_on()
            || !Mouse::is_enabled()
    }
    fn list_base(
        list: &Rc<NeuroNetCommodityByBaseCommodityBases>,
        base: &Rc<dyn UniverseBase>,
        archetype_id: ArchetypeId,
    ) {
        let space_object_id = base.get_space_object();
        let Some(system) = Universe::get_system(base.get_system()) else {
            return;
        };
        if space_object_id == ObjectId::none() || !NeuroNetNavMap::is_listed_name(base.get_name()) {
            return;
        }

        let mut visit = VisitState::default();
        Player::get_visited_state(space_object_id.value, &mut visit);
        visit |= base.get_visit();
        if !visit.contains(VisitState::Commodities) {
            return;
        }

        list.system_names
            .borrow_mut()
            .entry(space_object_id)
            .or_insert_with(|| ResourceStrings::load(system.get_name(), NeuroNet::BUFFER_SIZE));
        list.base_names
            .borrow_mut()
            .entry(space_object_id)
            .or_insert_with(|| ResourceStrings::load(base.get_name(), NeuroNet::BUFFER_SIZE));

        let Some(base_data) = BaseDataList::required().get_base_data(base.get_id()) else {
            return;
        };

        let mut entry = CommodityBase {
            space_object_id,
            price: 0,
            stocked: true,
        };
        let market_good = base_data
            .market
            .borrow()
            .get(&GoodList::get_good_id(archetype_id))
            .cloned();
        if let Some(market_good) = market_good {
            entry.price = FloatConversion::float_to_int(market_good.price.get());
            if market_good.stock.get() == 0 {
                entry.stocked = false;
            }
        } else if let Some(good) = GoodList::find_by_archetype(archetype_id) {
            entry.price = FloatConversion::float_to_int(good.price.get());
            entry.stocked = false;
        }
        list.bases.borrow_mut().push(entry);
    }
    pub fn set_color<T: WindowControl + ?Sized>(control: &Rc<T>, color: Rgba) {
        control.set_custom_color(color, true);
    }
}

impl LinkTree<dyn Window3D> for NeuroNetCommodityByBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetCommodityByBase {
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
        _parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.archetype_id
            .set(Window3DBase::require_setup::<CommoditySetup>(setup).archetype_id);
        self.first_shown_base.set(0);
        self.sort_order.set(CommoditySortOrder::None);
        self.set_model(
            "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp".to_string(),
            None,
        );
        size_to_model(self);

        let title = self.create_text(
            Some("CommodityByBaseTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(-0.417, 0.258, 0.0),
                hardpoint: None,
                width: 0.837,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let mut text = ResourceStrings::load(Self::IDS_BASES_TITLE, NeuroNet::BUFFER_SIZE);
        if self.archetype_id.get() != ArchetypeId::none()
            && let Some(equipment) = Archetype::get_equipment(self.archetype_id.get())
        {
            text.push_str(" - ");
            text.push_str(&ResourceStrings::load(
                equipment.archetype_root_base().ids_name.get(),
                NeuroNet::BUFFER_SIZE,
            ));
        }
        title.replace_text(Some(&to_upper_invariant(&text)));

        self.set_controls(NeuroNetCommodityByBaseControlSet::new(&self.rc()));

        Self::list_bases(self.archetype_id.get());
        self.sort_by(CommoditySortOrder::Price);
        self.add(UserCommand::Cancel);
        self.set_offset(Vector::new(0.0, 0.076, -1.288));
        self.move_to(self.window3_d_base().transform.get().translation);
        window3_d_setup(self, self.window3_d_base().parent().as_ref(), None)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if Self::is_blocked() {
            WindowManager::destroy(Some(&self.window3_d_rc()));
            return;
        }
        self.update_own();

        let mut mouse_direction = Vector::default();
        MouseRay::pixel_direction(&mut mouse_direction);

        let controls = self.controls();
        for (column_index, title) in controls.column_titles.iter().enumerate() {
            if !title.window3_d_base().visible.get() {
                continue;
            }
            let mut color = InterfaceColors::light_blue();
            if self.sort_order.get() == CommoditySortOrder(column_index as i32 + 1) {
                color = InterfaceColors::yellow();
            } else if title.hit_test(mouse_direction) {
                color = InterfaceColors::blink();
            }
            Self::set_color(title, color);
        }

        for row in &controls.rows {
            if !row.base_2.window3_d_base().visible.get() {
                continue;
            }
            let mut color = InterfaceColors::light_blue();
            if [&row.base_2, &row.stock, &row.price, &row.system]
                .into_iter()
                .any(|control| control.hit_test(mouse_direction))
            {
                color = InterfaceColors::blink();
            }
            Self::set_color(&row.base_2, color);
            Self::set_color(&row.stock, color);
            Self::set_color(&row.price, color);
            Self::set_color(&row.system, color);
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
        crate::interface::window_control_draw(self)
    }
}

impl WindowControl for NeuroNetCommodityByBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        match message {
            ControlNotification::ScrollChanged => {
                if same_object(sender, Some(&self.controls().scroll_bar)) {
                    self.first_shown_base.set(value);
                    self.fill_rows();
                    return true;
                }
                self.handle_click(sender)
            }
            ControlNotification::Clicked => self.handle_click(sender),
            _ => false,
        }
    }
}

impl IDataViewOwner for NeuroNetCommodityByBase {}

impl EventIHandler for NeuroNetCommodityByBase {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if NeuroNet::is_unavailable() || event != UserCommand::Cancel {
            return false;
        }
        WindowManager::destroy(Some(&self.window3_d_rc()));
        true
    }
}

pub struct NeuroNetCommodityByBaseRow {
    pub this: Weak<Self>,
    pub price: Rc<dyn WindowControl>,
    pub stock: Rc<dyn WindowControl>,
    pub base_2: Rc<dyn WindowControl>,
    pub system: Rc<dyn WindowControl>,
}

impl NeuroNetCommodityByBaseRow {
    pub fn new(
        price: Rc<dyn WindowControl>,
        stock: Rc<dyn WindowControl>,
        base: Rc<dyn WindowControl>,
        system: Rc<dyn WindowControl>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            price,
            stock,
            base_2: base,
            system,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct NeuroNetCommodityByBaseSetupColumn {
    pub name: &'static str,
    pub x: f32,
    pub width: f32,
    pub ids: StringId,
}

#[derive(Default)]
pub struct NeuroNetCommodityByBaseCommodityBases {
    pub this: Weak<Self>,
    pub bases: RefCell<Vec<CommodityBase>>,
    pub base_names: RefCell<IndexMap<ObjectId, String>>,
    pub system_names: RefCell<IndexMap<ObjectId, String>>,
}

impl NeuroNetCommodityByBaseCommodityBases {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            bases: RefCell::new(Default::default()),
            base_names: RefCell::new(Default::default()),
            system_names: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct NeuroNetCommodityByBaseControlSet {
    pub this: Weak<Self>,
    pub close_button: Rc<dyn ButtonControl>,
    pub column_titles: Vec<Rc<dyn TextControl>>,
    pub rows: Vec<Rc<NeuroNetCommodityByBaseRow>>,
    pub scroll_bar: Rc<dyn UIScroll>,
}

impl NeuroNetCommodityByBaseControlSet {
    pub fn new(window: &Rc<NeuroNetCommodityByBase>) -> Rc<Self> {
        let mut column_titles = Vec::new();
        let mut rows = Vec::new();
        let close_button = window.create_button_control(
            Some("CommodityByBaseCloseButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.401, 0.237, 0.0),
                hardpoint: None,
                size: Vector::new(0.018, 0.018, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        for column in &NeuroNetCommodityByBase::SETUP_COLUMNS {
            let column_title = window.create_text(
                Some(column.name),
                TextSpec {
                    font: Some("SubHeader"),
                    position: Vector::new(column.x, 0.19, 0.0),
                    hardpoint: None,
                    width: column.width,
                    height: 0.03,
                    ids: column.ids,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            );
            column_title.set_clickable(true);
            column_titles.push(column_title);
        }
        for row_index in 0..NeuroNetCommodityByBase::ROW_COUNT {
            let row_top = 0.153 - row_index as f32 * 0.03;
            let name = format!("CommodityByBasePrice{row_index}");
            let price = window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(-0.39, row_top, 0.0),
                    hardpoint: None,
                    width: 0.1,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            );
            price.set_clickable(true);
            let name = format!("CommodityByBuySellPrice{row_index}");
            let stock = window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(-0.272, row_top, 0.0),
                    hardpoint: None,
                    width: 0.1,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            );
            stock.set_clickable(true);
            let name = format!("CommodityByBaseBase{row_index}");
            let base_name = window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(-0.099, row_top, 0.0),
                    hardpoint: None,
                    width: 0.26,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            );
            base_name.set_clickable(true);
            let name = format!("CommodityByBaseSystem{row_index}");
            let system_name = window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(0.176, row_top, 0.0),
                    hardpoint: None,
                    width: 0.2,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            );
            system_name.set_clickable(true);
            rows.push(NeuroNetCommodityByBaseRow::new(
                price,
                stock,
                base_name,
                system_name,
            ));
        }
        let scroll_bar = window.create_scroll(
            Some("CommodityByBaseScroll"),
            Vector::new(0.391, 0.232, -1.288),
            0.019,
            0.406,
            ScrollRange {
                first: 0,
                last: 5,
                page: 3,
            },
            false,
        );
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            close_button,
            column_titles,
            rows,
            scroll_bar,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
