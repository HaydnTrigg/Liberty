use crate::LoginManager;
use crate::Modal;
use crate::WaitResult;
use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::interface::BaseRichTextWindow;
use crate::interface::EngineCharacter;
use crate::interface::EventIHandler;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::IntroState;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::NewCharacter;
use crate::interface::PilotPageButton;
use crate::interface::PilotPageChoice;
use crate::interface::RichText;
use crate::interface::RichTextAlignment;
use crate::interface::RichTextEditWindow;
use crate::interface::RichTextWindow;
use crate::interface::UIPageIUIPage;
use crate::interface::UIPageMasterWindow;
use crate::interface::UIPageMasterWindowBase;
use crate::interface::UIPagePageLoader;
use crate::interface::UIRichTextWindow;
use crate::interface::UITextEdit;
use crate::interface::UITextMessageButton;
use crate::interface::UIWindowDeform;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::screens::Chat;
use crate::screens::GeneralDialogs;
use glam::Vec3;
use liberty_engine::scene::animation::AnimationOptions;
use liberty_game::common::Archetype;
use liberty_game::common::IdString;
use liberty_game::common::JustifyNode;
use liberty_game::common::NewCharacterOptions;
use liberty_game::common::ParagraphNode;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlReferenceNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::StyleNode;
use liberty_game::common::TextJustify;
use liberty_game::common::TextNode;
use liberty_game::common::TextStyle;
use liberty_game::server::FixedField;
use liberty_game::server::NewCharacterRequest;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PagePilotSelect {
    pub this: Weak<Self>,
    pub base: UIPageMasterWindowBase,
    pub loader: Rc<UIPagePageLoader>,
    pub next_state: Cell<IntroState>,
    pub character: Rc<NewCharacter>,
    pub back_text: Rc<dyn RenderDisplayList>,
    pub time: Cell<f64>,
    pub closing: Cell<bool>,
    pub choice: Cell<PilotPageChoice>,
    pub frame_position: Cell<Vec3>,
    controls: RefCell<Option<Rc<PagePilotSelectControlSet>>>,
    pub name_label_text: Rc<dyn RenderDisplayList>,
    pub base_heading: Rc<dyn RenderDisplayList>,
    pub ship_heading: Rc<dyn RenderDisplayList>,
    pub money_heading: Rc<dyn RenderDisplayList>,
    pub package_text: Rc<dyn RenderDisplayList>,
    pub title_text: Rc<dyn RenderDisplayList>,
}

fn add_node(list: &Rc<dyn RenderDisplayList>, node: Rc<dyn RdlNode>) {
    list.render_display_list_base()
        .nodes
        .borrow_mut()
        .push(RdlEntry::new(&node));
}

fn append<T: RichTextWindow + ?Sized>(window: &T, node: Rc<dyn RdlNode>) {
    window.append_node(&node);
}

fn reference(list: &Rc<dyn RenderDisplayList>) -> Rc<dyn RdlNode> {
    RdlReferenceNode::new(list.clone())
}

impl PagePilotSelect {
    pub const IDS_NAME_TIP: StringId = StringId(2776);
    pub const IDS_BACK_TIP: StringId = StringId(2780);
    pub const IDS_SELECT_TIP: StringId = StringId(2781);
    pub const IDS_NAME_IN_USE: StringId = StringId(1848);
    pub const IDS_BACK: StringId = StringId(393257);
    pub const IDS_NAME_LABEL: StringId = StringId(393324);
    pub const IDS_BASE_HEADING: StringId = StringId(393323);
    pub const IDS_SHIP_HEADING: StringId = StringId(393326);
    pub const IDS_MONEY_HEADING: StringId = StringId(393315);
    pub const IDS_TITLE: StringId = StringId(393268);
    pub const NAME_INVALID_CHARACTERS: &str = " \t\r\n";
    pub const HIGENEKO: &str = "ひげねこ";
    pub fn new(character: Rc<NewCharacter>) -> Rc<Self> {
        let loader = UIPagePageLoader::new();
        let page = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIPageMasterWindowBase::new(None),
            loader,
            next_state: Cell::new(IntroState::default()),
            character,
            back_text: RenderDisplayListBase::new_rc(),
            time: Cell::new(0.0),
            closing: Cell::new(false),
            choice: Cell::new(PilotPageChoice::None),
            frame_position: Cell::new(Vec3::default()),
            controls: RefCell::new(None),
            name_label_text: RenderDisplayListBase::new_rc(),
            base_heading: RenderDisplayListBase::new_rc(),
            ship_heading: RenderDisplayListBase::new_rc(),
            money_heading: RenderDisplayListBase::new_rc(),
            package_text: RenderDisplayListBase::new_rc(),
            title_text: RenderDisplayListBase::new_rc(),
        });
        *page.base.description.borrow_mut() = Some(page.loader.page.clone());
        page
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn request(&self) -> Rc<NewCharacterRequest> {
        self.character.request.borrow().clone()
    }
    pub fn controls(&self) -> Rc<PagePilotSelectControlSet> {
        self.controls
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The page is not set up."))
    }
    pub fn load(&self, filename: Option<&str>) -> bool {
        if self.loader.load(filename) {
            self.setup(None, None);
            return true;
        }
        false
    }
    pub fn is_done(&self) -> bool {
        self.next_state.get() != IntroState::None
    }
    pub fn update_text(&self) {
        let controls = self.controls();
        let request = self.request();
        let name = request.name.borrow().clone();
        controls.character_name.reset_text(&name);

        let description = &controls.starting_description;
        description.clear();
        append(
            &**description,
            StyleNode::new_new_style_id(TextStyle::CenteredHeading),
        );
        append(&**description, reference(&self.base_heading));
        append(&**description, ParagraphNode::new());
        append(&**description, StyleNode::new_new_style_id(TextStyle::Text));
        append(&**description, JustifyNode::new(TextJustify::Center));
        append(
            &**description,
            reference(&Chat::get_base_name(request.base_2.get())),
        );
        append(&**description, ParagraphNode::new());
        append(&**description, ParagraphNode::new());

        let database = NewCharacterOptions::with_the_database(|database| database.borrow().clone());
        if let Some(package) = database.find_package(request.package.get()) {
            append(
                &**description,
                StyleNode::new_new_style_id(TextStyle::CenteredHeading),
            );
            append(&**description, reference(&self.money_heading));
            append(&**description, ParagraphNode::new());
            append(&**description, StyleNode::new_new_style_id(TextStyle::Text));
            append(&**description, JustifyNode::new(TextJustify::Center));
            let money = package.money.get().to_string();
            append(&**description, TextNode::new_new_text_length(&money, -1));
            append(&**description, ParagraphNode::new());
            append(&**description, ParagraphNode::new());

            append(
                &**description,
                StyleNode::new_new_style_id(TextStyle::CenteredHeading),
            );
            append(&**description, reference(&self.ship_heading));
            append(&**description, ParagraphNode::new());
            append(&**description, StyleNode::new_new_style_id(TextStyle::Text));
            append(&**description, JustifyNode::new(TextJustify::Center));
            let ship = package.ship.borrow().clone();
            append(
                &**description,
                reference(&Chat::get_ship_name(Archetype::get_ship_id(
                    IdString::new_name(Some(&ship)),
                ))),
            );
            append(&**description, ParagraphNode::new());
            append(&**description, ParagraphNode::new());

            self.package_text
                .render_display_list_base()
                .nodes
                .borrow_mut()
                .clear();
            if RichText::read_infocard(package.description_string_id.get(), &self.package_text) {
                append(&**description, StyleNode::new_new_style_id(TextStyle::Text));
                append(&**description, JustifyNode::new(TextJustify::Left));
                append(&**description, reference(&self.package_text));
            }
        }

        if let Some(pilot) = database.find_pilot(request.pilot.get()) {
            let costume = pilot.base_costume.borrow().clone();
            controls.base_costume.set_costume(Some(&costume));
            let animations = pilot.body_anims.borrow().clone();
            Self::restart_animations(&controls.base_costume.character, &animations);
        } else {
            Log::warning("Failed to retrieve pilot information.");
        }
    }
    fn start_creating(&self) {
        let this = self.rc();
        Modal::run(async move { this.create().await });
    }
    pub async fn create(&self) {
        let controls = self.controls();
        let request = self.request();
        Self::read_name(&controls.character_name, &request);
        if request.name.borrow().is_empty() {
            return;
        }

        match LoginManager::instance()
            .create_new_character(&request)
            .await
        {
            WaitResult::Received => {
                self.choice.set(PilotPageChoice::Created);
                self.closing.set(true);
                self.slide_out();
            }
            WaitResult::NameTaken => {
                GeneralDialogs::show_error(Self::IDS_NAME_IN_USE, false).await;
            }
            _ => {
                self.choice.set(PilotPageChoice::Failed);
                self.closing.set(true);
                self.slide_out();
            }
        }
    }
    pub fn slide_out(&self) {
        let controls = self.controls();
        self.closing.set(true);
        self.time.set(0.0);
        controls.character_name.hide();
        controls.base_costume.hide();
        controls.name_label.hide();
        controls.starting_description.hide();
        controls.title.hide();
        controls.back.enabled.set(false);
        controls.select_ship.enabled.set(false);
        controls.back.base_rich_text_window_base().frozen.set(true);
        controls
            .select_ship
            .base_rich_text_window_base()
            .frozen
            .set(true);
        controls
            .character_name
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        controls
            .back
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        controls
            .select_ship
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        InterfaceSound::play(InterfaceSoundId::MotionSwish);
    }
    pub fn read_name(edit: &Rc<UITextEdit>, request: &Rc<NewCharacterRequest>) {
        let mut name = request.name.borrow().clone();
        edit.get_text(&mut name, NewCharacterRequest::MAX_NAME_LENGTH + 1);
        *request.name.borrow_mut() = FixedField::text(&name, NewCharacterRequest::MAX_NAME_LENGTH);
        if name == "higeneko" {
            name = Self::HIGENEKO.to_string();
            *request.name.borrow_mut() = name.clone();
            edit.reset_text(&name);
        }
    }
    pub fn read_text(ids: StringId, list: &Rc<dyn RenderDisplayList>) {
        list.render_display_list_base().nodes.borrow_mut().clear();
        RichText::read_infocard(ids, list);
        RichText::remove_last_paragraph(list);
    }
    pub fn play_animations(character: &Rc<EngineCharacter>, names: &[String]) {
        for name in names {
            character.play(
                Some(name),
                0.0,
                0.0,
                1.0,
                AnimationOptions {
                    r#loop: true,
                    ..Default::default()
                },
            );
        }
    }
    pub fn restart_animations(character: &Rc<EngineCharacter>, names: &[String]) {
        Self::play_animations(character, names);
        character.advance(0.1);
        character.stop();
        Self::play_animations(character, names);
    }
}

impl LinkTree<dyn Window3D> for PagePilotSelect {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for PagePilotSelect {
    fn window3d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.title_text.delete();
        self.package_text.delete();
        self.money_heading.delete();
        self.ship_heading.delete();
        self.base_heading.delete();
        self.name_label_text.delete();
        self.back_text.delete();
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

        *self.controls.borrow_mut() = Some(PagePilotSelectControlSet::new(&self.rc()));
        self.add(UserCommand::Cancel);
        let controls = self.controls();

        controls
            .character_name
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(Self::IDS_NAME_TIP);
        controls
            .back
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(Self::IDS_BACK_TIP);
        controls
            .select_ship
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(Self::IDS_SELECT_TIP);

        Self::read_text(Self::IDS_BACK, &self.back_text);
        Self::read_text(Self::IDS_NAME_LABEL, &self.name_label_text);
        Self::read_text(Self::IDS_BASE_HEADING, &self.base_heading);
        Self::read_text(Self::IDS_SHIP_HEADING, &self.ship_heading);
        Self::read_text(Self::IDS_MONEY_HEADING, &self.money_heading);
        Self::read_text(Self::IDS_TITLE, &self.title_text);

        append(&*controls.name_label, JustifyNode::new(TextJustify::Center));
        append(
            &*controls.name_label,
            StyleNode::new_new_style_id(TextStyle::Text),
        );
        append(&*controls.name_label, reference(&self.name_label_text));

        controls.title.clear();
        append(
            &*controls.title,
            StyleNode::new_new_style_id(TextStyle::Title),
        );
        append(&*controls.title, reference(&self.title_text));

        controls.base_costume.distance.set(-6.0);
        controls.base_costume.floor_height.set(-0.9);
        let window_camera = WindowManager::camera();
        let window_pane = window_camera.pane();
        let width = (window_pane.right - window_pane.left) as f32
            / DisplayManager::widening(Rc::as_ptr(&window_camera), window_pane);
        let camera = controls.base_costume.camera.clone();
        let pane = camera.pane();
        camera.set_fov_x((pane.right - pane.left) as f32 * window_camera.fov_x() / width);
        camera.set_clip(1.0, 100.0);

        controls
            .back
            .text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        add_node(&controls.back.text, reference(&self.back_text));
        controls.back.rebuild();

        controls.starting_description.set_auto_scroll_bar(true);
        self.update_text();

        let name = &controls.character_name;
        name.focus();
        name.set_max_length(NewCharacterRequest::MAX_NAME_LENGTH);
        name.add_filter_characters(
            Some(Self::NAME_INVALID_CHARACTERS),
            Self::NAME_INVALID_CHARACTERS.len() as i32 + 1,
        );
        name.set_use_style(true);
        add_node(
            &name.rich_text_edit_window_base().style,
            StyleNode::new_new_style_id(TextStyle::Text),
        );
        add_node(
            &name.rich_text_edit_window_base().prefix,
            JustifyNode::new(TextJustify::Center),
        );
        add_node(
            &name.rich_text_edit_window_base().prefix,
            TextNode::new_new_text_length(" ", -1),
        );
        name.base_rich_text_window_base().outline.set(true);
        name.set_outline_color(InterfaceColors::light_blue_alpha());
        name.set_vertical_align(RichTextAlignment::Center);
        name.rich_text_window_base().wrap.set(false);

        self.time.set(-1.0);
        self.choice.set(PilotPageChoice::None);
        self.closing.set(false);
        self.frame_position.set(
            controls
                .data_frame
                .window3d_base()
                .transform
                .get()
                .translation,
        );

        name.hide();
        controls.base_costume.hide();
        controls.name_label.hide();
        controls.starting_description.hide();
        controls.title.hide();
        controls.back.base_rich_text_window_base().frozen.set(true);
        controls
            .select_ship
            .base_rich_text_window_base()
            .frozen
            .set(true);
        true
    }
    fn on_close(&self) {
        self.remove(UserCommand::Cancel);
        crate::interface::ui_page_master_window_on_close(self);
    }
    fn update(&self) {
        let controls = self.controls();
        controls
            .select_ship
            .window3d_base()
            .active
            .set(controls.character_name.has_text());
        controls
            .select_ship
            .enabled
            .set(controls.select_ship.window3d_base().active.get());

        if self.time.get() <= 1.0 && !self.closing.get() {
            let elapsed = FrameTiming::get_delta() as f32;
            if elapsed < 0.5 {
                self.time.set(self.time.get() + f64::from(elapsed) * 1.5);
            }
            if self.time.get() < 0.0 {
                let time = self.time.get();
                let left = Vec3::new(time as f32, 0.0, 0.0);
                let right = Vec3::new((-time) as f32, 0.0, 0.0);
                let down = Vec3::new(0.0, time as f32, 0.0);
                controls.back.set_model_offset(left);
                controls.select_ship.set_model_offset(right);
                controls
                    .data_frame
                    .move_to(self.frame_position.get() + down);
            } else {
                let none = Vec3::new(0.0, 0.0, 0.0);
                controls.back.set_model_offset(none);
                controls.select_ship.set_model_offset(none);
                controls.data_frame.move_to(self.frame_position.get());
                controls.character_name.show();
                controls.base_costume.show();
                controls.name_label.show();
                controls.starting_description.show();
                controls.title.show();
                controls.back.base_rich_text_window_base().frozen.set(false);
                controls
                    .select_ship
                    .base_rich_text_window_base()
                    .frozen
                    .set(false);
                controls
                    .character_name
                    .base_rich_text_window_base()
                    .has_tip
                    .set(true);
                controls.back.base_rich_text_window_base().has_tip.set(true);
                controls
                    .select_ship
                    .base_rich_text_window_base()
                    .has_tip
                    .set(true);
                self.time.set(2.0);
            }
            if self.time.get() > -0.8 && self.time.get() < -0.1 {
                InterfaceSound::play(InterfaceSoundId::MotionSwish);
            }
        }

        if self.closing.get() && self.choice.get() != PilotPageChoice::None {
            self.time
                .set(self.time.get() - FrameTiming::get_delta() * 1.5);
            let time = self.time.get();
            let left = Vec3::new(time as f32, 0.0, 0.0);
            let right = Vec3::new((-time) as f32, 0.0, 0.0);
            let down = Vec3::new(0.0, time as f32, 0.0);
            controls.back.set_model_offset(left);
            controls.select_ship.set_model_offset(right);
            controls
                .data_frame
                .move_to(self.frame_position.get() + down);
            if self.time.get() <= -0.9 {
                match self.choice.get() {
                    PilotPageChoice::Failed => self.next_state.set(IntroState::Servers),
                    PilotPageChoice::Back | PilotPageChoice::Created => {
                        self.next_state.set(IntroState::CharacterMade)
                    }
                    PilotPageChoice::None => {}
                }
                self.closing.set(false);
            }
        }

        crate::interface::window3d_update(self);
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if mouse_event.r#type.get() == WindowEventType::Pressed {
            let controls = self.controls();
            controls.character_name.unfocus(false);
            if controls
                .character_name
                .hit_test(WindowManager::mouse_position())
            {
                controls.character_name.focus();
            }
        }
        false
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if command == WindowCommand::TextMessageButtonClicked {
            InterfaceSound::play_or_restart(InterfaceSoundId::SelectItem);
            Self::read_name(&self.controls().character_name, &self.request());
            match PilotPageButton(value) {
                PilotPageButton::Back => {
                    self.choice.set(PilotPageChoice::Back);
                    self.slide_out();
                    return true;
                }
                PilotPageButton::Next => {
                    self.start_creating();
                    return true;
                }
                _ => {}
            }
            return false;
        }

        match command {
            WindowCommand::EditCancelled => {
                self.choice.set(PilotPageChoice::Back);
                self.slide_out();
                true
            }
            WindowCommand::EditEntered => {
                self.start_creating();
                true
            }
            _ => false,
        }
    }
}

impl UIPageMasterWindow for PagePilotSelect {
    fn ui_page_master_window_base(&self) -> &UIPageMasterWindowBase {
        &self.base
    }
    fn ui_page_master_window_rc(&self) -> Rc<dyn UIPageMasterWindow> {
        self.rc()
    }
}

impl UIPageIUIPage for PagePilotSelect {
    fn find(&self, name: &str) -> Option<Rc<dyn Window3D>> {
        crate::interface::ui_page_master_window_find(self, name)
    }
}

impl EventIHandler for PagePilotSelect {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event == UserCommand::Cancel {
            self.choice.set(PilotPageChoice::Back);
            self.slide_out();
            return true;
        }
        crate::interface::ui_page_master_window_handle(self, event)
    }
}

pub struct PagePilotSelectControlSet {
    pub this: Weak<Self>,
    pub data_frame: Rc<dyn Window3D>,
    pub base_costume: Rc<UIWindowDeform>,
    pub back: Rc<UITextMessageButton>,
    pub select_ship: Rc<UITextMessageButton>,
    pub character_name: Rc<UITextEdit>,
    pub starting_description: Rc<UIRichTextWindow>,
    pub title: Rc<UIRichTextWindow>,
    pub name_label: Rc<UIRichTextWindow>,
}

impl PagePilotSelectControlSet {
    pub fn new(page: &Rc<PagePilotSelect>) -> Rc<Self> {
        let data_frame = page.require_window::<dyn Window3D>("DataFrame");
        let base_costume = page.require_window::<UIWindowDeform>("BaseCostume");
        let back = page.require_window::<UITextMessageButton>("Back");
        let select_ship = page.require_window::<UITextMessageButton>("SelectShip");
        let character_name = page.require_window::<UITextEdit>("CharacterName");
        let starting_description = page.require_window::<UIRichTextWindow>("StartingDesc");
        let title = page.require_window::<UIRichTextWindow>("Title");
        let name_label = page.require_window::<UIRichTextWindow>("NameLabel");
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            data_frame,
            base_costume,
            back,
            select_ship,
            character_name,
            starting_description,
            title,
            name_label,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
