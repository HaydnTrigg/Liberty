use crate::ClientMain;
use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::ModelLoader;
use crate::common::SwappedMaterial;
use crate::common::TextAlignment;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextWindow;
use crate::interface::ScrollRange;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UIScroll;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCast;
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
use crate::screens::KnowledgeMap;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::screens::read_rich_text;
use crate::screens::same_object;
use crate::screens::share_button_sides;
use crate::screens::styled_list;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ArchetypeId;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::FormattedText;
use liberty_game::common::MissionVendorAcceptance;
use liberty_game::common::MissionVendorProperties;
use liberty_game::common::StringId;
use liberty_game::common::TextStyle;
use liberty_game::server::MissionVendorEmptyReason;
use liberty_platform::Log;
use liberty_rendering::materials::MaterialSet;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NEURO_NET_MISSION_VENDOR_EMPTY_REASON: Cell<MissionVendorEmptyReason> = Cell::new(Default::default());

}

pub struct NeuroNetMissionVendor {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub position: Cell<Vector>,
    pub mission_accepted: Cell<bool>,
    pub material_library: RefCell<MaterialSet>,
    pub video_name: RefCell<String>,
    pub video_material: Rc<SwappedMaterial>,
    pub first_row: Cell<i32>,
    pub selected_mission: Cell<i32>,
    pub server_answer: Rc<FormattedText>,
    pub missions: RefCell<Vec<Rc<MissionVendorProperties>>>,
    pub mission_count: Cell<i32>,
    pub mission_type_icons: RefCell<Vec<String>>,
    pub close_button: RefCell<Option<Rc<dyn ButtonControl>>>,
    pub hover_row: Cell<i32>,
    pub selected_row: Cell<i32>,
    pub no_missions: Cell<bool>,
    board: RefCell<Option<Rc<NeuroNetMissionVendorMissionBoard>>>,
}

impl NeuroNetMissionVendor {
    pub fn empty_reason() -> MissionVendorEmptyReason {
        NEURO_NET_MISSION_VENDOR_EMPTY_REASON.with(Cell::get)
    }
    pub fn set_empty_reason(value: MissionVendorEmptyReason) {
        NEURO_NET_MISSION_VENDOR_EMPTY_REASON.with(|cell| cell.set(value));
    }
    pub const ROW_COUNT: i32 = 5;
    pub const IDS_CLOSE_TIP: StringId = StringId(1838);
    pub const IDS_TITLE: StringId = StringId(1835);
    pub const IDS_ACCEPT: StringId = StringId(1001);
    pub const IDS_ACCEPT_TIP: StringId = StringId(817);
    pub const IDS_ROW_TIP: StringId = StringId(1836);
    pub const IDS_NO_MISSION_CHOSEN: StringId = StringId(1839);
    pub const IDS_REWARD: StringId = StringId(1842);
    pub const IDS_NO_REWARD: StringId = StringId(1857);
    pub const IDS_EMPTY_NO_SHIP: StringId = StringId(944);
    pub const IDS_EMPTY_REASON1: StringId = StringId(900);
    pub const IDS_EMPTY_REASON2: StringId = StringId(901);
    pub const IDS_EMPTY_REASON3: StringId = StringId(902);
    pub const IDS_EMPTY: StringId = StringId(976);
    pub const NO_MISSION_ICON: &str = "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db";
    pub const MISSION_ICONS: [&str; 6] = [
        "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroy.3db",
        "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroyinstall.3db",
        "Interface\\NeuroNet\\MissionVendor\\MV_missionassassinate.3db",
        "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroycontra.3db",
        "Interface\\NeuroNet\\MissionVendor\\MV_missionbounty.3db",
        "Interface\\NeuroNet\\MissionVendor\\MV_missionretrieve.3db",
    ];
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            position: Cell::new(Vector::default()),
            mission_accepted: Cell::new(false),
            material_library: RefCell::new(MaterialSet::none()),
            video_name: RefCell::new(String::new()),
            video_material: SwappedMaterial::new(),
            first_row: Cell::new(0),
            selected_mission: Cell::new(0),
            server_answer: FormattedText::new(),
            missions: RefCell::new(Vec::new()),
            mission_count: Cell::new(0),
            mission_type_icons: RefCell::new(Vec::new()),
            close_button: RefCell::new(None),
            hover_row: Cell::new(-1),
            selected_row: Cell::new(0),
            no_missions: Cell::new(false),
            board: RefCell::new(None),
        });
        window.clear_video();
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn mission_icon(&self, mission: &Rc<MissionVendorProperties>) -> (String, StringId) {
        let kind = mission.mission_type.get().0 as u32;
        match self.mission_type_icons.borrow().get(kind as usize) {
            Some(icon) => (
                icon.clone(),
                StringId(FormattedStringIds::IDS_MISSION_TITLE.0.wrapping_add(kind)),
            ),
            None => (Self::NO_MISSION_ICON.to_string(), StringId::None),
        }
    }
    fn selected_mission(&self) -> Rc<MissionVendorProperties> {
        self.missions.borrow()[self.selected_mission.get() as usize].clone()
    }
    pub fn clear_video(&self) {
        self.video_name.borrow_mut().clear();
        self.video_material.reset();
    }
    pub fn release_video(&self) {
        self.video_material.release();
        self.clear_video();
    }
    fn board(&self) -> Rc<NeuroNetMissionVendorMissionBoard> {
        self.board
            .borrow()
            .clone()
            .expect("The job board has no mission list.")
    }
    pub fn close(&self) {
        NavBar::resume_pending_entry(false);
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    pub fn build_list(&self) {
        let controller = LocationController::instance();
        let list = controller.get_missions(controller.current_base.get());
        let count = list.count();
        let missions: Vec<Rc<MissionVendorProperties>> =
            (0..count).map(|_| MissionVendorProperties::new()).collect();
        self.mission_count.set(count);
        for (mission, record) in missions.iter().zip(list.records.borrow().iter()) {
            mission.copy_from(record);
        }
        *self.missions.borrow_mut() = missions;
        self.first_row.set(0);
        self.selected_mission.set(0);
        self.board()
            .scroll
            .set_scroll_range(0, self.mission_count.get() - 1);
    }
    pub fn refresh(&self) {
        let board = self.board();
        let missions = self.missions.borrow().clone();
        let mut buffer = String::new();
        let mut row = 0usize;

        for mission_index in self.first_row.get()..self.mission_count.get() {
            let mission = &missions[mission_index as usize];
            board.row_icons[row].window3_d_base().active.set(true);
            board.row_icon_frames[row].window3_d_base().active.set(true);
            board.row_boxes[row].window3_d_base().active.set(true);
            board.row_destinations[row]
                .window3_d_base()
                .active
                .set(true);
            board.row_titles[row].window3_d_base().active.set(true);
            board.row_rewards[row].window3_d_base().active.set(true);
            board.row_icons[row].show();
            board.row_icon_frames[row].show();
            board.row_boxes[row].show();
            board.row_destinations[row].show();
            board.row_titles[row].show();
            board.row_rewards[row].show();

            let (icon_name, tip) = self.mission_icon(mission);
            board.row_icons[row].set_model(icon_name, None);
            board.row_icon_frames[row].set_tool_tip(tip);
            board.row_boxes[row].set_tool_tip(tip);

            mission.destination.format(&mut buffer, 1024);
            board.row_destinations[row].replace_text(Some(&buffer));
            mission.title.format(&mut buffer, 1024);
            board.row_titles[row].replace_text(Some(&buffer));
            Self::format_reward(mission, &mut buffer, 1024);
            board.row_rewards[row].replace_text(Some(&buffer));

            let shown = mission_index == self.selected_mission.get();
            board.row_icon_frames[row].set_selected(shown);
            board.row_boxes[row].set_selected(shown);

            row += 1;
            if row >= Self::ROW_COUNT as usize {
                break;
            }
        }

        for row in row..Self::ROW_COUNT as usize {
            board.row_icons[row].window3_d_base().active.set(false);
            board.row_icon_frames[row]
                .window3_d_base()
                .active
                .set(false);
            board.row_boxes[row].window3_d_base().active.set(false);
            board.row_destinations[row]
                .window3_d_base()
                .active
                .set(false);
            board.row_titles[row].window3_d_base().active.set(false);
            board.row_rewards[row].window3_d_base().active.set(false);
            board.row_icons[row].hide();
            board.row_icon_frames[row].hide();
            board.row_boxes[row].hide();
            board.row_destinations[row].hide();
            board.row_titles[row].hide();
            board.row_rewards[row].hide();
            board.row_icons[row].set_model(Self::NO_MISSION_ICON.to_string(), None);
            board.row_boxes[row].replace_text_ids(StringId::None);
            board.row_destinations[row].replace_text_ids(StringId::None);
            board.row_titles[row].replace_text_ids(StringId::None);
            board.row_rewards[row].replace_text_ids(StringId::None);
        }
    }
    pub fn show_mission(&self) {
        let board = self.board();
        let mut buffer = String::new();

        if self.selected_mission.get() == -1 {
            board
                .reject_text
                .replace_text_ids(Self::IDS_NO_MISSION_CHOSEN);
            board.mission_destination.replace_text_ids(StringId::None);
            board.mission_title.replace_text_ids(StringId::None);
            board.mission_reward.replace_text_ids(StringId::None);
            self.server_answer.format(&mut buffer, 1024);
            Self::show_text(&board.mission_text, &buffer);
            return;
        }

        let mission = self.selected_mission();
        mission.destination.format(&mut buffer, 1024);
        board.mission_destination.replace_text(Some(&buffer));
        mission.title.format(&mut buffer, 1024);
        board.mission_title.replace_text(Some(&buffer));
        Self::format_reward(&mission, &mut buffer, 1024);
        board.mission_reward.replace_text(Some(&buffer));
        board.reject_text.replace_text_ids(StringId::None);
        mission.text.format(&mut buffer, 1024);
        Self::show_text(&board.mission_text, &buffer);
        self.show_video();
    }
    pub fn show_video(&self) {
        let mission = self.selected_mission();
        let texture = mission.get_icon_texture();
        self.release_video();
        if let Some(texture) = texture {
            *self.video_name.borrow_mut() = texture.clone();
            if !self
                .video_material
                .set_material_str("MV_vidmaterial".to_string())
            {
                Log::error("Cannot find material MV_vidmaterial in vendor");
            }
            self.video_material.swap(
                Some(&texture),
                Some("Interface\\NeuroNet\\MissionVendor\\MissionVendor.txm"),
            );
        }

        let board = self.board();
        let (icon_name, tip) = self.mission_icon(&mission);
        board.mission_icon.set_model(icon_name, None);
        board.mission_icon.set_tool_tip(tip);
        board.mission_icon.show();
    }
    pub fn select_mission(&self) {
        self.refresh();
        self.show_mission();
        if self.selected_mission.get() != -1 {
            let mission = self.selected_mission();
            KnowledgeMap::learn_text(&mission.destination);
            KnowledgeMap::learn_text(&mission.title);
            KnowledgeMap::learn_text(&mission.text);
        }
    }
    pub fn acceptance(acceptance: &Rc<MissionVendorAcceptance>) {
        let Some(vendor) = WindowManager::find_by_type(Some("NN_MissionVendor")) else {
            return;
        };
        let vendor =
            NeuroNetMissionVendor::cast_window(&vendor).expect("Specified cast is not valid.");
        if acceptance.accepted.get() {
            vendor.mission_accepted.set(true);
            return;
        }
        vendor.selected_mission.set(-1);
        vendor.server_answer.destroy();
        vendor.server_answer.copy_from(&acceptance.text);
        vendor.select_mission();
    }
    pub fn format_reward(mission: &Rc<MissionVendorProperties>, buffer: &mut String, count: i32) {
        let reward = FormattedText::new();
        if mission.reward.get() != 0 {
            reward.begin_mad_lib(Self::IDS_REWARD);
            reward.append_int(mission.reward.get());
        } else {
            reward.begin_mad_lib(Self::IDS_NO_REWARD);
        }
        reward.format(buffer, count);
    }
    pub fn show_text(window: &Rc<dyn RichTextWindow>, text: &str) {
        let list = styled_list(TextStyle::Text);
        read_rich_text(&list, text);
        window.clear();
        window.append(&list);
        window.set_scroll(0, 0);
        list.delete();
    }
}

impl LinkTree<dyn Window3D> for NeuroNetMissionVendor {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetMissionVendor {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.server_answer.destroy();
        let missions = self.missions.borrow().clone();
        for mission in missions.iter().rev() {
            mission.delete();
        }
        self.release_video();
        self.material_library.replace(MaterialSet::none()).dispose();
        self.server_answer.delete();
        self.video_material.delete();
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
        self.base.size.set(Vector::new(0.43, 0.3, 0.0).into());
        self.base
            .mouse_area_offset
            .set(Vector::new(0.0, 0.033, -1.0));
        self.position.set(Vector::new(0.0, -0.1, -1.498));
        let position = self.position.get();
        let zero = Vector::new(0.0, 0.0, 0.0);
        let background = self.create_static(
            Some("MissionVendorBackground"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp"),
                position,
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let close_button = self.create_button_control(
            Some("MissionVendorCloseButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: position + Vector::new(0.584, 0.455, 0.0),
                hardpoint: None,
                size: Vector::new(0.025, 0.025, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetMissionVendor::IDS_CLOSE_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        self.create_text(
            Some("MissionVendorTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: position + Vector::new(-0.6, 0.486, 0.0),
                hardpoint: None,
                width: 1.2,
                height: 0.03,
                ids: NeuroNetMissionVendor::IDS_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        *self.close_button.borrow_mut() = Some(close_button);

        let controller = LocationController::instance();
        let base = controller.required_current_room().base_2.get();
        let list = controller.get_missions(base);
        if list.count() == 0 {
            self.no_missions.set(true);
            let ids = if Player::ship_archetype() == ArchetypeId::none() {
                Self::IDS_EMPTY_NO_SHIP
            } else {
                match Self::empty_reason() {
                    MissionVendorEmptyReason::NoFaction => Self::IDS_EMPTY_REASON1,
                    MissionVendorEmptyReason::NoDifficulty => Self::IDS_EMPTY_REASON2,
                    MissionVendorEmptyReason::NotCreated => Self::IDS_EMPTY_REASON3,
                    MissionVendorEmptyReason::HasOffers | MissionVendorEmptyReason::Failed => {
                        Self::IDS_EMPTY
                    }
                    _ => StringId::None,
                }
            };
            self.create_text(
                Some("MissionVendorNoMissions"),
                TextSpec {
                    font: Some("SubHeader"),
                    position: Vector::new(-0.54, -0.01, position.z),
                    hardpoint: None,
                    width: 1.055,
                    height: 0.03,
                    ids,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            );
            self.add_cancel();
            return window3_d_setup(self, parent, setup);
        }

        let board = NeuroNetMissionVendorMissionBoard::new(&self.rc(), background);
        *self.board.borrow_mut() = Some(board);
        self.base.base.z_order.set(NeuroNet::ORDER_CONTROLS);

        *self.mission_type_icons.borrow_mut() = Self::MISSION_ICONS
            .iter()
            .map(|icon| icon.to_string())
            .collect();

        self.build_list();
        self.select_mission();
        self.add_cancel();
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        window3_d_update(self);
        if self.mission_accepted.get() {
            self.mission_accepted.set(false);
            self.close();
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
        if !self.no_missions.get() {
            let board = self.board();
            let shown_row = self.selected_mission.get() - self.first_row.get();
            let hovered_row = self.hover_row.get() - self.first_row.get();
            let is_row = |window: &Rc<dyn Window3D>, row: i32| {
                let control = window.as_control();
                same_object(control.as_ref(), Some(&board.row_icon_frames[row as usize]))
                    || same_object(control.as_ref(), Some(&board.row_boxes[row as usize]))
            };
            for window in self.window3_d_base().children() {
                let z_order = &window.window3_d_base().z_order;
                z_order.set(NeuroNet::ORDER_CONTROLS);
                if (0..Self::ROW_COUNT).contains(&hovered_row) && is_row(&window, hovered_row) {
                    z_order.set(NeuroNet::ORDER_HOVER);
                }
                if self.selected_row.get() >= 0
                    && (0..Self::ROW_COUNT).contains(&shown_row)
                    && is_row(&window, shown_row)
                {
                    z_order.set(NeuroNet::ORDER_SELECTED);
                }
            }
            share_button_sides(&board.row_icon_frames);
            share_button_sides(&board.row_boxes);
            board
                .background
                .window3_d_base()
                .z_order
                .set(NeuroNet::ORDER_BACKGROUND);
            board
                .mission_text
                .window3_d_base()
                .z_order
                .set(NeuroNet::ORDER_TEXT);
        }
        window_control_draw(self);
    }
}

impl WindowControl for NeuroNetMissionVendor {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn close_vendor_window(&self) {
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        let board = self.board.borrow().clone();
        let is_row = |row_index: i32| {
            board.as_ref().is_some_and(|board| {
                same_object(sender, Some(&board.row_icon_frames[row_index as usize]))
                    || same_object(sender, Some(&board.row_boxes[row_index as usize]))
            })
        };
        match message {
            ControlNotification::ScrollChanged => {
                if same_object(sender, board.as_ref().map(|board| &board.scroll))
                    && value != self.first_row.get()
                {
                    self.first_row.set(value);
                    self.refresh();
                }
                false
            }
            ControlNotification::MouseEnter | ControlNotification::MouseLeave => {
                for row_index in 0..Self::ROW_COUNT {
                    if message == ControlNotification::MouseEnter {
                        self.hover_row.set(self.first_row.get() + row_index);
                    } else if self.hover_row.get() == self.first_row.get() + row_index {
                        self.hover_row.set(-1);
                    }
                    if let Some(board) = &board
                        && is_row(row_index)
                    {
                        let frame = &board.row_icon_frames[row_index as usize];
                        let row_box = &board.row_boxes[row_index as usize];
                        if !same_object(sender, Some(frame)) {
                            frame.handle_message(message, None, 0);
                        }
                        if !same_object(sender, Some(row_box)) {
                            row_box.handle_message(message, None, 0);
                        }
                        return false;
                    }
                }
                false
            }
            ControlNotification::Clicked => {
                let close_button = self.close_button.borrow().clone();
                if same_object(sender, close_button.as_ref()) {
                    self.close();
                    return false;
                }
                if same_object(sender, board.as_ref().map(|board| &board.accept_button)) {
                    if self.selected_mission.get() >= 0 {
                        let mission = self.selected_mission();
                        ClientMain::server().mission_response(
                            mission.offer_id.get(),
                            mission.response_type.get(),
                            true,
                            Player::client_id(),
                        );
                    }
                    return false;
                }

                self.selected_row.set(-1);
                for row_index in 0..Self::ROW_COUNT {
                    if is_row(row_index) {
                        self.selected_row.set(row_index);
                        break;
                    }
                }
                self.selected_mission
                    .set(self.first_row.get() + self.selected_row.get());
                self.select_mission();
                false
            }
            _ => false,
        }
    }
}

impl IDataViewOwner for NeuroNetMissionVendor {}

impl EventIHandler for NeuroNetMissionVendor {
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

pub struct NeuroNetMissionVendorMissionBoard {
    pub this: Weak<Self>,
    pub background: Rc<StaticControl>,
    pub accept_button: Rc<dyn WireButtonControl>,
    pub row_icons: Vec<Rc<StaticControl>>,
    pub row_icon_frames: Vec<Rc<dyn WireButtonControl>>,
    pub row_boxes: Vec<Rc<dyn WireButtonControl>>,
    pub row_destinations: Vec<Rc<dyn TextControl>>,
    pub row_titles: Vec<Rc<dyn TextControl>>,
    pub row_rewards: Vec<Rc<dyn TextControl>>,
    pub scroll: Rc<dyn UIScroll>,
    pub mission_destination: Rc<dyn TextControl>,
    pub mission_title: Rc<dyn TextControl>,
    pub mission_reward: Rc<dyn TextControl>,
    pub mission_text: Rc<dyn RichTextWindow>,
    pub reject_text: Rc<dyn TextControl>,
    pub mission_icon: Rc<StaticControl>,
}

impl NeuroNetMissionVendorMissionBoard {
    pub fn new(window: &Rc<NeuroNetMissionVendor>, background: Rc<StaticControl>) -> Rc<Self> {
        let zero = Vector::new(0.0, 0.0, 0.0);
        let mut row_icons = Vec::new();
        let mut row_icon_frames = Vec::new();
        let mut row_boxes = Vec::new();
        let mut row_destinations = Vec::new();
        let mut row_titles = Vec::new();
        let mut row_rewards = Vec::new();

        window.create_static(
            Some("MissionVendorHeadlinesFrame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db"),
                position: window.position.get() + Vector::new(-0.215, 0.217, 0.0),
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        window.create_static(
            Some("MissionVendorStoryFrame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db"),
                position: window.position.get() + Vector::new(-0.006, -0.149, 0.0),
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        window.create_static(
            Some("MissionVendorVideoFrame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db"),
                position: window.position.get() + Vector::new(0.364, 0.288, 0.0),
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        *window.material_library.borrow_mut() = ModelLoader::load_material_library(Some(
            "Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db",
        ));
        window.create_static(
            Some("MissionVendorVideoScreen"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db"),
                position: window.position.get() + Vector::new(0.364, 0.288, 0.0),
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        window.create_text(
            Some("MissionVendorAcceptText"),
            TextSpec {
                font: Some("ButtonText"),
                position: window.position.get() + Vector::new(0.237, 0.105, 0.0),
                hardpoint: None,
                width: 0.277,
                height: 0.03,
                ids: NeuroNetMissionVendor::IDS_ACCEPT,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let accept_button = window.create_button(
            Some("MissionVendorAcceptButton"),
            WireButtonSpec {
                sound: Some("ui_execute_transaction"),
                position: window.position.get() + Vector::new(0.37, 0.078, 0.0),
                size: Vector::new(0.133, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetMissionVendor::IDS_ACCEPT_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let top = window.position.get() + Vector::new(-0.39, 0.36, 0.0);
        for row_index in 0..NeuroNetMissionVendor::ROW_COUNT {
            let row = top - Vector::new(0.0, row_index as f32 * 0.0615, 0.0);
            let name = format!("MissionVendorSummaryIcon{row_index}");
            row_icons.push(window.create_static(
                Some(&name),
                StaticSpec {
                    model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db"),
                    position: row + Vector::new(-0.125, 0.0, 0.0),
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
            ));
            let name = format!("MissionVendorIconFrame{row_index}");
            row_icon_frames.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: row + Vector::new(-0.125, 0.0, 0.0),
                    size: Vector::new(0.03, 0.03, 0.0),
                    white: false,
                    tool_tip: NeuroNetMissionVendor::IDS_ROW_TIP,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("MissionVendorSummaryBox{row_index}");
            row_boxes.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: None,
                    position: row + Vector::new(0.185, 0.0, 0.0),
                    size: Vector::new(0.245, 0.031, 0.0),
                    white: false,
                    tool_tip: NeuroNetMissionVendor::IDS_ROW_TIP,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("MissionVendorSummaryDest{row_index}");
            row_destinations.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("NewsMission"),
                    position: row + Vector::new(0.19500001, 0.017, 0.0),
                    hardpoint: None,
                    width: 0.49,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                false,
            ));
            let name = format!("MissionVendorSummaryTitle{row_index}");
            row_titles.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("NewsMission"),
                    position: row + Vector::new(0.19500001, -0.009, 0.0),
                    hardpoint: None,
                    width: 0.49,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                false,
            ));
            let name = format!("MissionVendorSummaryReward{row_index}");
            row_rewards.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("NewsMission"),
                    position: row + Vector::new(0.293, 0.004, 0.0),
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Far,
                    tool_tip: StringId::None,
                },
                false,
            ));
        }
        let scroll = window.create_scroll(
            Some("MissionVendorSummaryScroll"),
            window.position.get() + Vector::new(0.09, 0.39699998, 0.0),
            0.019,
            0.317,
            ScrollRange {
                first: 0,
                last: 5,
                page: 5,
            },
            false,
        );
        let reject_text = window.create_text(
            Some("MissionVendorMissionReject"),
            TextSpec {
                font: Some("Normal"),
                position: window.position.get() + Vector::new(-0.493, 0.0085, 0.0),
                hardpoint: None,
                width: 0.7,
                height: 0.03,
                ids: NeuroNetMissionVendor::IDS_NO_MISSION_CHOSEN,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            true,
        );
        let mission_destination = window.create_text(
            Some("MissionVendorMissionDest"),
            TextSpec {
                font: Some("NewsMission"),
                position: window.position.get() + Vector::new(-0.494, 0.022, 0.0),
                hardpoint: None,
                width: 0.7,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            true,
        );
        let mission_title = window.create_text(
            Some("MissionVendorMissionTitle"),
            TextSpec {
                font: Some("NewsMission"),
                position: window.position.get() + Vector::new(-0.494, -0.006, 0.0),
                hardpoint: None,
                width: 0.7,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            true,
        );
        let mission_reward = window.create_text(
            Some("MissionVendorMissionReward"),
            TextSpec {
                font: Some("NewsMission"),
                position: window.position.get() + Vector::new(0.348, 0.009, 0.0),
                hardpoint: None,
                width: 0.2,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Far,
                tool_tip: StringId::None,
            },
            true,
        );
        let mission_text = window.create_rich_text(
            Some("MissionVendorMissionFullText"),
            1.08,
            0.27,
            window.position.get() + Vector::new(-0.556, -0.051, 0.0),
            true,
        );
        let mission_icon = window.create_static(
            Some("MissionVendorIcon"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db"),
                position: Vector::new(-0.535, -0.111, window.position.get().z),
                hardpoint: None,
                size: Vector::new(0.03, 0.03, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );

        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            background,
            accept_button,
            row_icons,
            row_icon_frames,
            row_boxes,
            row_destinations,
            row_titles,
            row_rewards,
            scroll,
            mission_destination,
            mission_title,
            mission_reward,
            mission_text,
            reject_text,
            mission_icon,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
