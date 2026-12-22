use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::flight::Space;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::screens::InventoryCategory;
use crate::screens::InventoryRow;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetInventory;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::cast_window_to;
use crate::screens::current;
use crate::screens::neuro_net_inventory_delete;
use crate::screens::neuro_net_inventory_handle_command;
use crate::screens::neuro_net_inventory_handle_message;
use crate::screens::neuro_net_inventory_setup;
use crate::screens::same_object;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ArchetypeId;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::StringId;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetScanner {
    pub this: Weak<Self>,
    pub base: NeuroNetInventoryBase,
    pub cargo: Rc<EquipmentItemList>,
}

impl NeuroNetScanner {
    pub const IDS_SCANNER_TITLE: StringId = StringId(3019);
    pub const SCANNER_POSITION: Vector = Vector::new(0.0, 0.076, -1.288);
    pub const VISIBLE_ROWS: u32 = 5;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NeuroNetInventoryBase::new(),
            cargo: EquipmentItemList::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_cargo(&self, cargo: &Rc<EquipmentItemList>, ship_archetype_id: ArchetypeId) {
        self.base.items.ship_archetype_id.set(ship_archetype_id);
        self.cargo.copy_from(cargo);
        self.update();
        self.follow_dealer_ship();
    }
    pub fn show_scan(&self) {
        self.show();
        self.follow_dealer_ship();
    }
    pub fn open(cargo: &Rc<EquipmentItemList>, ship_archetype_id: ArchetypeId) {
        NeuroNet::close_window();
        if !Self::may_open() {
            return;
        }

        let Some(window) = WindowManager::create_window(
            Some("NN_Scanner".to_string()),
            Some("NN_Scanner".to_string()),
            None,
            None,
        ) else {
            return;
        };

        if let Some(control) = window.as_control() {
            let scanner = cast_window_to::<NeuroNetScanner>(&control);
            scanner.move_to(Self::SCANNER_POSITION);
            scanner.set_cargo(cargo, ship_archetype_id);
            scanner.show_scan();
            InterfaceSound::play_or_restart(InterfaceSoundId::BeginScan);
        }
    }
    pub fn may_open() -> bool {
        Space::get_player().is_some()
            && WindowManager::find(Some("NeuroNetMissionMessage")).is_none()
            && WindowManager::find(Some("NN_Trade")).is_none()
            && !NeuroNet::is_window_open()
            && !WindowManager::neuro_net_dialog_open()
            && !FrameTiming::is_suspended()
            && !Letterbox::is_on()
    }
}

impl LinkTree<dyn Window3D> for NeuroNetScanner {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetScanner {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.cargo.delete();
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
        neuro_net_inventory_delete(self);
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
        let result = neuro_net_inventory_setup(self, parent, setup);
        if result {
            self.find_controls();
            if let Some(title) = current(&self.base.title) {
                title.replace_text_ids(Self::IDS_SCANNER_TITLE);
            }
            for control in [
                &self.base.jettison_button,
                &self.base.cash_text,
                &self.base.cargo_label,
            ] {
                if let Some(control) = current(control) {
                    control.hide();
                }
            }
            if let Some(full_cargo_bar) = current(&self.base.full_cargo_bar) {
                full_cargo_bar.hide();
                *self.base.full_cargo_bar.borrow_mut() = None;
            }
            self.select_category(InventoryCategory::Commodities, true);
        }
        self.add(UserCommand::Cancel);
        result
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if !Self::may_open() {
            self.handle_command(WindowCommand::Hide, None, 0);
            return;
        }

        self.update_own();

        let mut listed_count = 0u32;
        let mut first_listed_item: Option<Rc<EquipmentItem>> = None;
        for item in &current(&self.cargo.equip) {
            let added = self.add_row(
                &mut listed_count,
                InventoryRow {
                    archetype_id: item.get_archetype_id(),
                    category: self.get_category(Some(item)),
                    item_count: item.get_count(),
                    price: 0,
                    health: 0,
                    mountable: false,
                    mounted: false,
                    no_price: false,
                    highlighted: 1,
                    ids: StringId::None,
                    show_count: false,
                },
            );
            if first_listed_item.is_none() && added {
                first_listed_item = Some(item.clone());
            }
        }

        let shown_archetype_id = if self.base.show_ship.get() {
            self.base.items.ship_archetype_id.get()
        } else {
            first_listed_item.map_or(ArchetypeId::none(), |item| item.get_archetype_id())
        };
        self.show_information(shown_archetype_id, StringId::None);
        self.update_rows(listed_count);

        if listed_count != self.base.listed_row_count.get() {
            let scroll_bar = current(&self.base.scroll_bar);
            self.base.selected_row.set(-1);
            if let Some(scroll_bar) = &scroll_bar {
                scroll_bar.set_scroll_range(0, listed_count.wrapping_sub(1) as i32);
            }
            let first_shown_row = &self.base.first_shown_row;
            if first_shown_row.get() != 0
                && first_shown_row.get() + Self::VISIBLE_ROWS > listed_count
            {
                first_shown_row.set(listed_count.saturating_sub(Self::VISIBLE_ROWS));
                if let Some(scroll_bar) = &scroll_bar {
                    scroll_bar.set_scroll_position(first_shown_row.get().wrapping_mul(10) as i32);
                }
            }
            self.base.listed_row_count.set(listed_count);
            self.update();
        }

        for damage in current(&self.base.row_damage) {
            damage.expect("A row has no damage bar.").hide();
        }

        if self.base.selected_row.get() == -1 {
            self.base.show_ship.set(true);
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
        if command == WindowCommand::Hide {
            InterfaceSound::play_or_restart(InterfaceSoundId::EndScan);
            self.close();
            return true;
        }
        neuro_net_inventory_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::screens::neuro_net_inventory_draw(self)
    }
}

impl WindowControl for NeuroNetScanner {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn on_edit_changed(&self, text: Option<&str>) {
        crate::screens::neuro_net_inventory_on_edit_changed(self, text)
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked
            && same_object(sender, current(&self.base.close_button).as_ref())
        {
            self.handle_command(WindowCommand::Hide, None, 0);
            return true;
        }
        neuro_net_inventory_handle_message(self, message, sender, value)
    }
}

impl NeuroNetInventory for NeuroNetScanner {
    fn neuro_net_inventory_base(&self) -> &NeuroNetInventoryBase {
        &self.base
    }
    fn neuro_net_inventory_rc(&self) -> Rc<dyn NeuroNetInventory> {
        self.rc()
    }
    fn is_scanner(&self) -> bool {
        true
    }
}

impl IDataViewOwner for NeuroNetScanner {}

impl EventIHandler for NeuroNetScanner {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if NeuroNet::is_unavailable() || event != UserCommand::Cancel {
            return false;
        }
        InterfaceSound::play_or_restart(InterfaceSoundId::EndScan);
        self.close();
        true
    }
}
