use crate::LoginManager;
use crate::Modal;
use crate::WaitResult;
use crate::common::FrameTiming;
use crate::common::Required;
use crate::common::ResourceStrings;
use crate::common::WString;
use crate::interface::BaseRichTextWindow;
use crate::interface::ButtonControl;
use crate::interface::EventIHandler;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::ListBox;
use crate::interface::LoadingScreen;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
use crate::interface::SavedGamePageButton;
use crate::interface::SavedGamePageChoice;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::UIListBox;
use crate::interface::UIPageIUIPage;
use crate::interface::UIPageMasterWindow;
use crate::interface::UIPageMasterWindowBase;
use crate::interface::UIPagePageLoader;
use crate::interface::UIScroll;
use crate::interface::UITextMessageButton;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNetLoadSave;
use crate::screens::same_object;
use glam::Vec3;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::CharacterId;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlReferenceNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::StyleNode;
use liberty_game::common::TextConversions;
use liberty_game::common::TextStyle;
use liberty_game::common::Universe;
use liberty_game::server::CharacterSetCharacterInfo;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PageCharacterSelectSingle {
    pub this: Weak<Self>,
    pub base: UIPageMasterWindowBase,
    pub loader: Rc<UIPagePageLoader>,
    pub next_state: Cell<IntroState>,
    controls: RefCell<Option<Rc<PageCharacterSelectSingleControlSet>>>,
    pub frames: RefCell<Vec<Option<Rc<StaticControl>>>>,
    pub big_box: RefCell<Option<Rc<StaticControl>>>,
    pub small_box: RefCell<Option<Rc<StaticControl>>>,
    pub time: Cell<f64>,
    pub closing: Cell<bool>,
    pub choice: Cell<SavedGamePageChoice>,
    pub character: RefCell<CharacterId>,
    pub asking: Cell<bool>,
    pub loading: Cell<bool>,
    pub money_text: Rc<dyn RenderDisplayList>,
    pub rank_text: Rc<dyn RenderDisplayList>,
    pub location_text: Rc<dyn RenderDisplayList>,
    pub ship_text: Rc<dyn RenderDisplayList>,
    pub title_text: Rc<dyn RenderDisplayList>,
    pub gone: Cell<bool>,
    pub load_now: Cell<bool>,
}

fn new_list() -> Rc<dyn RenderDisplayList> {
    RenderDisplayListBase::new_rc()
}

fn node(node: Rc<dyn RdlNode>) -> Rc<dyn RdlNode> {
    node
}

fn window<T: Window3D + ?Sized>(window: &Rc<T>) -> Rc<dyn Window3D> {
    window.window3d_rc()
}

impl PageCharacterSelectSingle {
    pub const LINES: i32 = 20;
    const LOAD_FRAME_MODEL: &str = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";
    pub fn new() -> Rc<Self> {
        let loader = UIPagePageLoader::new();
        let page = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIPageMasterWindowBase::new(None),
            loader,
            next_state: Cell::new(IntroState::default()),
            controls: RefCell::new(None),
            frames: RefCell::new(vec![None, None, None]),
            big_box: RefCell::new(None),
            small_box: RefCell::new(None),
            time: Cell::new(0.0),
            closing: Cell::new(false),
            choice: Cell::new(SavedGamePageChoice::default()),
            character: RefCell::new(CharacterId::default()),
            asking: Cell::new(false),
            loading: Cell::new(false),
            money_text: new_list(),
            rank_text: new_list(),
            location_text: new_list(),
            ship_text: new_list(),
            title_text: new_list(),
            gone: Cell::new(false),
            load_now: Cell::new(false),
        });
        *page.base.description.borrow_mut() = Some(page.loader.page.clone());
        page.time.set(1.0);
        page.choice.set(SavedGamePageChoice::None);
        page
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn page_windows(&self) -> Vec<Rc<dyn Window3D>> {
        let controls = self.controls();
        vec![
            window(&controls.money),
            window(&controls.rank),
            window(&controls.location),
            window(&controls.ship),
            window(&controls.load_character),
            window(&controls.delete_character_button),
            window(&controls.main_menu),
            window(&controls.scroll),
            window(&controls.descriptions),
            window(&controls.times),
            window(&controls.money_label),
            window(&controls.rank_label),
            window(&controls.location_label),
            window(&controls.ship_label),
            window(&controls.title),
        ]
    }
    pub fn show_none(&self) {
        let none = new_list();
        RichText::read("-", 1, &none, false);
        let controls = self.controls();
        for window in [
            &controls.ship,
            &controls.money,
            &controls.rank,
            &controls.location,
        ] {
            window.clear();
            window.append_node(&node(StyleNode::new_new_style_id(TextStyle::Label)));
            window.append(&none);
        }
    }
    pub fn set_label(
        label: &Rc<dyn RichTextWindow>,
        text: &Rc<dyn RenderDisplayList>,
        ids: StringId,
    ) {
        text.render_display_list_base().nodes.borrow_mut().clear();
        RichText::read_infocard(ids, text);
        label.clear();
        label.append_node(&node(StyleNode::new_new_style_id(TextStyle::Label)));
        label.append_node(&node(RdlReferenceNode::new(text.clone())));
    }
    pub fn update_scroll(&self) {
        let controls = self.controls();
        if controls.descriptions.list_box_base().count.get() - Self::LINES < 1 {
            controls.scroll.hide();
        } else {
            controls.scroll.show();
        }
    }
    pub fn set_value(window: &Rc<dyn RichTextWindow>, text: &str) {
        let list = new_list();
        RichText::read_text(text, text.encode_utf16().count() as u32, &list, false);
        window.append_node(&node(StyleNode::new_new_style_id(TextStyle::Label)));
        window.append(&list);
    }
    pub fn show_character_info(&self, character: Option<&Rc<CharacterSetCharacterInfo>>) {
        let controls = self.controls();
        let Some(character) = character else {
            self.show_none();
            controls.load_character.window3d_base().active.set(false);
            controls
                .delete_character_button
                .window3d_base()
                .active
                .set(false);
            controls.load_character.enabled.set(false);
            controls.delete_character_button.enabled.set(false);
            return;
        };

        controls.money.clear();
        Self::set_value(&controls.money, &(character.money.get() as i32).to_string());

        controls.rank.clear();
        Self::set_value(&controls.rank, &(character.rank.get() as i32).to_string());

        controls.ship.clear();
        if character.ship_archetype.get() != ArchetypeId::none()
            && let Some(ship_archetype) = Archetype::get_ship(character.ship_archetype.get())
        {
            let mut name =
                ResourceStrings::load(ship_archetype.archetype_root_base().ids_name.get(), 128);
            if name.is_empty() {
                name = String::new();
            }
            Self::set_value(&controls.ship, &name);
        }

        let system = Universe::get_system(character.system.get());
        controls.location.clear();
        if let Some(system) = system {
            let name = WString::new();
            WString::assign_resource(&name, system.get_name());
            let name_text = name.required_text();
            let window = controls.location.clone();
            Self::set_value(&window, &name_text);
        }

        controls.load_character.window3d_base().active.set(true);
        controls
            .delete_character_button
            .window3d_base()
            .active
            .set(true);
        controls.load_character.enabled.set(true);
        controls.delete_character_button.enabled.set(true);
    }
    pub fn close(&self, choice: SavedGamePageChoice) {
        for window in self.page_windows() {
            window.hide();
        }
        for frame in self.frames() {
            frame.show();
        }
        let controls = self.controls();
        controls.descriptions.list_box_base().selectable.set(false);
        controls.times.list_box_base().selectable.set(false);
        controls.load_character.enabled.set(false);
        controls.delete_character_button.enabled.set(false);
        controls.main_menu.enabled.set(false);
        self.choice.set(choice);
        self.closing.set(true);
        self.time.set(0.0);
        InterfaceSound::play(InterfaceSoundId::MotionSwish);
    }
    pub fn set_asking(&self, value: bool) {
        self.asking.set(value);
        let controls = self.controls();
        for window in [
            window(&controls.scroll),
            window(&controls.descriptions),
            window(&controls.times),
            window(&controls.main_menu),
            window(&controls.load_character),
            window(&controls.delete_character_button),
        ] {
            window.window3d_base().active.set(!value);
        }
        controls.main_menu.enabled.set(!value);
        controls.load_character.enabled.set(!value);
        controls.delete_character_button.enabled.set(!value);
    }
    pub fn selected_character(&self) -> Option<Rc<CharacterSetCharacterInfo>> {
        let descriptions = self.controls().descriptions.clone();
        descriptions.get_value(descriptions.list_box_base().selected.get())
    }
    pub async fn delete_character(&self, id: &CharacterId) {
        let controls = self.controls();
        controls.descriptions.list_box_base().count.set(0);
        controls.times.list_box_base().count.set(0);
        controls.scroll.set_range(0.0, 0.0);
        let login = LoginManager::instance();
        let mut result = login.destroy_character(id).await;
        if result == WaitResult::Received {
            controls.descriptions.set_selected(-1);
            controls.times.set_selected(-1);
            let mut first = 0.0;
            let mut last = 0.0;
            controls.scroll.get_range(&mut first, &mut last);
            controls.scroll.set_range(first, last - 1.0);
            self.show_character_info(None);
        } else if result == WaitResult::Cancelled {
            self.next_state.set(IntroState::Servers);
        } else {
            GeneralDialogs::show_error(ResourceStrings::IDS_CHARACTER_DESTROY_FAILED, false).await;
            self.time.set(-2.0);
            login.load_new_characters();
            result = login.request_characters().await;
            if result != WaitResult::Received {
                if result != WaitResult::Cancelled {
                    GeneralDialogs::show_error(ResourceStrings::IDS_CHARACTER_LIST_FAILED, false)
                        .await;
                }
                self.next_state.set(IntroState::Servers);
            }
        }
        self.fill();
    }
    pub fn fill(&self) {
        let controls = self.controls();
        controls.descriptions.list_box_base().count.set(0);
        controls.times.list_box_base().count.set(0);
        controls.scroll.set_page(Self::LINES as f32);
        controls.scroll.set_step(1.0);
        controls.scroll.show();

        let mut shown = 0;
        let login = LoginManager::instance();
        let count = login.get_character_count() as u32;
        for character_index in 0..count {
            let character = login.get_character(character_index as i32);
            let Some(character) = character else {
                continue;
            };
            if character.is_restart.get() {
                continue;
            }

            let description = NeuroNetLoadSave::get_description(&character);
            let time = TextConversions::file_time_to_text(
                (((character.file_time_high.get() as u64) << 32)
                    | character.file_time_low.get() as u64) as i64,
            );
            controls
                .descriptions
                .add(Some(&description), Some(&character));
            controls.times.add(Some(&time), Some(&character));
            shown += 1;
        }

        controls.scroll.set_range(0.0, shown as f32);
        controls.scroll.set_page(Self::LINES as f32);
        controls.scroll.set_step(1.0);
        controls.scroll.set_scroll_value(0.0);
        self.update_scroll();
        controls
            .descriptions
            .list_box_base()
            .top
            .set(FloatConversion::float_to_int(
                controls.scroll.ui_scroll_base().scroll_position.get(),
            ));
        controls
            .times
            .list_box_base()
            .top
            .set(FloatConversion::float_to_int(
                controls.scroll.ui_scroll_base().scroll_position.get(),
            ));
    }
    pub fn show_windows(&self) {
        let scroll = self
            .controls
            .borrow()
            .as_ref()
            .map(|controls| window(&controls.scroll));
        for window in self.page_windows() {
            let is_scroll = match &scroll {
                Some(scroll) => std::ptr::addr_eq(Rc::as_ptr(&window), Rc::as_ptr(scroll)),
                None => false,
            };
            if !is_scroll {
                window.show();
            }
        }
        self.update_scroll();
    }
    pub fn slide(&self) {
        let frames = self.frames.borrow().clone();
        for frame_index in 0..3 {
            let frame_x = (2 - frame_index) as f64 * 0.1 + self.time.get();
            let frame = frames[frame_index as usize]
                .clone()
                .unwrap_or_else(|| panic!("Object reference not set to an instance of an object."));
            frame.move_to(Vec3::new(
                if frame_x > 0.0 { 0.0 } else { frame_x as f32 },
                0.0,
                0.0,
            ));
        }
    }
    pub fn slide_boxes(&self) {
        self.big_box()
            .move_to(Vec3::new((self.time.get() * -1.5) as f32, 0.0, 0.0));
        self.small_box()
            .move_to(Vec3::new(0.0, self.time.get() as f32, 0.0));
    }
    pub fn load(&self, file: Option<&str>) -> bool {
        let this = self.window3d_rc();
        let frame = Self::create_frame(
            &this,
            "bImg",
            Self::LOAD_FRAME_MODEL,
            Vec3::new(-0.348, 0.195, -1.0),
        );
        self.frames.borrow_mut()[0] = Some(frame);
        let frame = Self::create_frame(
            &this,
            "bImg",
            Self::LOAD_FRAME_MODEL,
            Vec3::new(-0.349, 0.1105, -1.0),
        );
        self.frames.borrow_mut()[1] = Some(frame);
        let frame = Self::create_frame(
            &this,
            "bImg",
            Self::LOAD_FRAME_MODEL,
            Vec3::new(-0.349, 0.03, -1.0),
        );
        self.frames.borrow_mut()[2] = Some(frame);
        self.set_big_box(Self::create_frame(
            &this,
            "bigBox",
            "Interface\\NeuroNet\\Inventory\\FRONT_shortoptions_box.cmp",
            Vec3::new(0.02, -0.02, -0.98),
        ));
        self.set_small_box(Self::create_frame(
            &this,
            "smallBox",
            "Interface\\LoadSave\\FRONT_infowindow.cmp",
            Vec3::new(-0.35, -0.197, -1.0),
        ));
        self.loader.load(file)
    }
    pub fn controls(&self) -> Rc<PageCharacterSelectSingleControlSet> {
        self.controls
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The page is not set up."))
    }
    pub fn big_box(&self) -> Rc<StaticControl> {
        self.big_box
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The page is not loaded."))
    }
    pub fn set_big_box(&self, value: Rc<StaticControl>) {
        *self.big_box.borrow_mut() = Some(value);
    }
    pub fn small_box(&self) -> Rc<StaticControl> {
        self.small_box
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The page is not loaded."))
    }
    pub fn set_small_box(&self, value: Rc<StaticControl>) {
        *self.small_box.borrow_mut() = Some(value);
    }
    pub fn create_frame(
        parent: &Rc<dyn Window3D>,
        name: &str,
        model: &str,
        position: Vec3,
    ) -> Rc<StaticControl> {
        let frame = WindowManager::require_new_window::<StaticControl>(
            Some(name),
            "StaticControl",
            Some(parent),
            None,
        );
        frame.initialize(StaticSpec {
            model: Some(model),
            position,
            hardpoint: None,
            size: Vec3::new(0.0, 0.0, 0.0),
            z_enable: false,
            z_clear: false,
            no_mesh_render: false,
            no_wire_render: true,
            no_coloring: true,
            render_to_window: false,
            force_radius: 0,
        });
        frame
    }
    fn frames(&self) -> Vec<Rc<StaticControl>> {
        self.frames
            .borrow()
            .iter()
            .map(|frame| {
                frame.clone().unwrap_or_else(|| {
                    panic!("Object reference not set to an instance of an object.")
                })
            })
            .collect()
    }
}

impl LinkTree<dyn Window3D> for PageCharacterSelectSingle {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for PageCharacterSelectSingle {
    fn window3d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.title_text.delete();
        self.ship_text.delete();
        self.location_text.delete();
        self.rank_text.delete();
        self.money_text.delete();
        self.loader.delete();
        crate::interface::ui_page_master_window_delete(self);
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::interface::ui_page_master_window_setup(self, parent, None);
        self.next_state.set(IntroState::None);
        *self.controls.borrow_mut() = Some(PageCharacterSelectSingleControlSet::new(&self.rc()));
        EventIHandler::add(self, UserCommand::Cancel);

        let controls = self.controls();
        if NeuroNetLoadSave::OFFERS_DOWNLOADS {
            let origin = controls.times.window3d_base().transform.get().translation;
            let column_width = NeuroNetLoadSave::make_download_column(
                controls.descriptions.as_ref(),
                controls.times.as_ref(),
                origin.z,
            );
            controls
                .times
                .move_to(origin - Vec3::new(column_width, 0.0, 0.0));
        }
        controls.scroll.set_colors(
            InterfaceColors::light_blue_alpha(),
            InterfaceColors::light_blue_alpha(),
        );
        controls.scroll.set_hot_colors(
            InterfaceColors::light_blue_alpha(),
            InterfaceColors::light_blue_alpha(),
        );
        controls.scroll.set_page(Self::LINES as f32);
        controls.scroll.set_step(1.0);
        controls
            .load_character
            .base_rich_text_window_base()
            .outline
            .set(false);
        controls
            .delete_character_button
            .base_rich_text_window_base()
            .outline
            .set(false);
        controls
            .main_menu
            .base_rich_text_window_base()
            .outline
            .set(false);
        self.asking.set(false);
        self.loading.set(false);
        self.time.set(-2.0);
        let login = LoginManager::instance();
        login.load_new_characters();
        let this = self.rc();
        Modal::run(async move {
            if login.request_characters().await == WaitResult::Received {
                this.fill();
            }

            controls.ship.clear();
            controls.load_character.show();
            controls.delete_character_button.show();
            controls.main_menu.show();
            controls.descriptions.list_box_base().frame.set(false);
            controls.descriptions.list_box_base().grid.set(true);
            controls.times.list_box_base().frame.set(false);
            controls.times.list_box_base().grid.set(true);
            this.show_character_info(None);
            for window in this.page_windows() {
                window.hide();
            }

            Self::set_label(
                &controls.money_label,
                &this.money_text,
                ResourceStrings::IDS_CREDITS_LABEL,
            );
            Self::set_label(
                &controls.rank_label,
                &this.rank_text,
                ResourceStrings::IDS_LEVEL_LABEL,
            );
            Self::set_label(
                &controls.location_label,
                &this.location_text,
                ResourceStrings::IDS_LOCATION_LABEL,
            );
            Self::set_label(
                &controls.ship_label,
                &this.ship_text,
                ResourceStrings::IDS_SHIP_LABEL,
            );
            this.title_text
                .render_display_list_base()
                .nodes
                .borrow_mut()
                .clear();
            RichText::read_infocard(ResourceStrings::IDS_LOAD_GAME, &this.title_text);
            controls.title.clear();
            controls
                .title
                .append_node(&node(StyleNode::new_new_style_id(TextStyle::Title)));
            controls
                .title
                .append_node(&node(RdlReferenceNode::new(this.title_text.clone())));

            this.show_none();
            controls.descriptions.list_box_base().lines.set(Self::LINES);
            controls.times.list_box_base().lines.set(Self::LINES);
        });
        true
    }
    fn on_close(&self) {
        self.window3d_base().active.set(false);
        self.window3d_base().visible.set(false);
        Intro::close_children(&self.window3d_rc());
        if let Some(controls) = self.controls.borrow().as_ref() {
            for button in &controls.downloads {
                button.delete();
            }
        }
        crate::interface::ui_page_master_window_on_close(self);
        EventIHandler::remove(self, UserCommand::Cancel);
        *self.controls.borrow_mut() = None;
    }
    fn update(&self) {
        self.update_own();

        let controls = self.controls();
        let mut over = -1;
        if controls.descriptions.list_box_base().mouse_over.get() != -1 {
            over = controls.descriptions.list_box_base().mouse_over.get();
        }
        if controls.times.list_box_base().mouse_over.get() != -1 {
            over = controls.times.list_box_base().mouse_over.get();
        }
        controls.descriptions.set_blink_line(over);
        controls.times.set_blink_line(over);
        if NeuroNetLoadSave::OFFERS_DOWNLOADS {
            NeuroNetLoadSave::place_downloads(controls.times.as_ref(), &controls.downloads);
        }

        if self.time.get() < 1.0 && !self.closing.get() {
            let mut time = self.time.get();
            Intro::slide_in(&mut time, 1.3);
            self.time.set(time);
            self.slide();
            if self.time.get() > 0.0 {
                self.big_box().move_to(Vec3::new(0.0, 0.0, 0.0));
                self.small_box().move_to(Vec3::new(0.0, 0.0, 0.0));
                self.show_windows();
                for frame in self.frames() {
                    frame.hide();
                }
                self.time.set(2.0);
            } else {
                self.slide_boxes();
            }
            if self.time.get() > -0.5 && self.time.get() < -0.1 {
                InterfaceSound::play(InterfaceSoundId::MotionSwish);
            }
        } else if self.closing.get() {
            self.time
                .set(self.time.get() - FrameTiming::get_delta() * 1.5);
            self.slide();
            if self.time.get() < -0.5 {
                for frame in self.frames() {
                    frame.hide();
                }
                self.closing.set(false);
                if self.choice.get() == SavedGamePageChoice::Load {
                    self.gone.set(true);
                } else {
                    self.next_state.set(IntroState::Menu);
                }
                self.time.set(-2.0);
            } else {
                self.slide_boxes();
            }
        }

        if self.load_now.get() {
            self.load_now.set(false);
            self.gone.set(false);
            if !self.loading.get() {
                LoadingScreen::set_clear(true);
                LoadingScreen::show();
                if let Some(character) = self.selected_character() {
                    self.loading.set(true);
                    *self.character.borrow_mut() = character.id.borrow().clone();
                    self.next_state.set(IntroState::StartingGame);
                }
            }
        }
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if command == WindowCommand::TextMessageButtonClicked {
            InterfaceSound::play_or_restart(InterfaceSoundId::SelectItem);
            match SavedGamePageButton(value) {
                SavedGamePageButton::Load => {
                    if !self.closing.get() {
                        self.close(SavedGamePageChoice::Load);
                    }
                    return true;
                }
                SavedGamePageButton::Delete => {
                    let descriptions = self.controls().descriptions.clone();
                    if self.asking.get() {
                        self.set_asking(false);
                        if descriptions.list_box_base().selected.get() != -1 {
                            let id = Required::require(self.selected_character().as_ref())
                                .id
                                .borrow()
                                .clone();
                            let this = self.rc();
                            Modal::run(async move { this.delete_character(&id).await });
                        }
                    } else {
                        self.set_asking(true);
                        if descriptions.list_box_base().selected.get() != -1 {
                            let description = NeuroNetLoadSave::get_description(
                                &Required::require(self.selected_character().as_ref()),
                            );
                            NeuroNetLoadSave::confirm_delete(
                                Some(&self.window3d_rc()),
                                &description,
                                None,
                            );
                        }
                    }
                    return true;
                }
                SavedGamePageButton::MainMenu => {
                    if !self.closing.get() {
                        self.close(SavedGamePageChoice::MainMenu);
                    }
                    return true;
                }
                SavedGamePageButton::Cancelled => {
                    if self.asking.get() {
                        self.set_asking(false);
                    }
                    return false;
                }
                _ => {}
            }
            return false;
        }

        match command {
            WindowCommand::ItemClicked => {
                let controls = self.controls();
                controls.descriptions.set_selected(value);
                controls.times.set_selected(value);
                self.show_character_info(controls.descriptions.get_value(value).as_ref());
                return false;
            }
            WindowCommand::ConfirmDeclined => {
                self.handle_command(
                    WindowCommand::TextMessageButtonClicked,
                    None,
                    SavedGamePageButton::Cancelled.0,
                );
                return true;
            }
            WindowCommand::ConfirmAccepted => {
                self.handle_command(
                    WindowCommand::TextMessageButtonClicked,
                    None,
                    SavedGamePageButton::Delete.0,
                );
                return true;
            }
            WindowCommand::ItemDoubleClicked => {
                if self.controls().descriptions.list_box_base().selected.get() != -1
                    && !self.closing.get()
                {
                    self.close(SavedGamePageChoice::Load);
                }
                return true;
            }
            WindowCommand::ButtonClicked => {
                let controls = self.controls();
                if let Some(line) = controls
                    .downloads
                    .iter()
                    .position(|button| same_object(sender, Some(button)))
                    && let Some(character) = controls
                        .descriptions
                        .get_value(controls.descriptions.list_box_base().top.get() + line as i32)
                {
                    NeuroNetLoadSave::download(&character);
                }
                return true;
            }
            WindowCommand::ScrollMoved => {
                let controls = self.controls();
                controls
                    .descriptions
                    .list_box_base()
                    .top
                    .set(FloatConversion::float_to_int(
                        controls.scroll.ui_scroll_base().scroll_position.get(),
                    ));
                controls
                    .times
                    .list_box_base()
                    .top
                    .set(FloatConversion::float_to_int(
                        controls.scroll.ui_scroll_base().scroll_position.get(),
                    ));
                return true;
            }
            _ => {}
        }
        false
    }
}

impl UIPageMasterWindow for PageCharacterSelectSingle {
    fn ui_page_master_window_base(&self) -> &UIPageMasterWindowBase {
        &self.base
    }
    fn ui_page_master_window_rc(&self) -> Rc<dyn UIPageMasterWindow> {
        self.rc()
    }
}

impl UIPageIUIPage for PageCharacterSelectSingle {
    fn find(&self, name: &str) -> Option<Rc<dyn Window3D>> {
        crate::interface::ui_page_master_window_find(self, name)
    }
}

impl EventIHandler for PageCharacterSelectSingle {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event == UserCommand::Cancel && !self.closing.get() {
            self.next_state.set(IntroState::Menu);
            return true;
        }
        crate::interface::ui_page_master_window_handle(self, event)
    }
}

pub struct PageCharacterSelectSingleControlSet {
    pub this: Weak<Self>,
    pub ship: Rc<dyn RichTextWindow>,
    pub load_character: Rc<UITextMessageButton>,
    pub delete_character_button: Rc<UITextMessageButton>,
    pub main_menu: Rc<UITextMessageButton>,
    pub money: Rc<dyn RichTextWindow>,
    pub rank: Rc<dyn RichTextWindow>,
    pub location: Rc<dyn RichTextWindow>,
    pub scroll: Rc<dyn UIScroll>,
    pub descriptions: Rc<UIListBox>,
    pub times: Rc<UIListBox>,
    pub money_label: Rc<dyn RichTextWindow>,
    pub rank_label: Rc<dyn RichTextWindow>,
    pub location_label: Rc<dyn RichTextWindow>,
    pub ship_label: Rc<dyn RichTextWindow>,
    pub title: Rc<dyn RichTextWindow>,
    pub downloads: Vec<Rc<dyn ButtonControl>>,
}

impl PageCharacterSelectSingleControlSet {
    pub fn new(page: &Rc<PageCharacterSelectSingle>) -> Rc<Self> {
        let ship = page.require_window::<dyn RichTextWindow>("CharacterShip");
        let load_character = page.require_window::<UITextMessageButton>("LoadCharacter");
        let delete_character_button = page.require_window::<UITextMessageButton>("DeleteCharacter");
        let main_menu = page.require_window::<UITextMessageButton>("MainMenu");
        let money = page.require_window::<dyn RichTextWindow>("CharacterMoney");
        let rank = page.require_window::<dyn RichTextWindow>("CharacterRank");
        let location = page.require_window::<dyn RichTextWindow>("CharacterLocation");
        let scroll = page.require_window::<dyn UIScroll>("CharScroll");
        let descriptions = page.require_window::<UIListBox>("CharSelDesc");
        let times = page.require_window::<UIListBox>("CharSelTime");
        let money_label = page.require_window::<dyn RichTextWindow>("MoneyLabel");
        let rank_label = page.require_window::<dyn RichTextWindow>("RankLabel");
        let location_label = page.require_window::<dyn RichTextWindow>("LocationLabel");
        let ship_label = page.require_window::<dyn RichTextWindow>("ShipLabel");
        let title = page.require_window::<dyn RichTextWindow>("ScreenTitle");
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship,
            load_character,
            delete_character_button,
            main_menu,
            money,
            rank,
            location,
            scroll,
            descriptions,
            times,
            money_label,
            rank_label,
            location_label,
            ship_label,
            title,
            downloads: NeuroNetLoadSave::create_downloads(
                &page.window3d_rc(),
                PageCharacterSelectSingle::LINES,
            ),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
