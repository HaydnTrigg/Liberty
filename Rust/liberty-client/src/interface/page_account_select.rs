use crate::Modal;
use crate::common::FrameTiming;
use crate::common::ResourceStrings;
use crate::interface::AccountPageButton;
use crate::interface::BaseRichTextWindow;
use crate::interface::EditCase;
use crate::interface::EventIHandler;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::PageChoice;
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
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::screens::GeneralDialogs;
use liberty_engine::mathematics::Vector;
use liberty_game::common::JustifyNode;
use liberty_game::common::PlayerAccount;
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
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PageAccountSelect {
    pub this: Weak<Self>,
    pub base: UIPageMasterWindowBase,
    pub loader: Rc<UIPagePageLoader>,
    pub next_state: Cell<IntroState>,
    pub time: Cell<f64>,
    pub closing: Cell<bool>,
    pub choice: Cell<PageChoice>,
    pub account_box_position: Cell<Vector>,
    controls: RefCell<Option<Rc<PageAccountSelectControlSet>>>,
    pub explain_text: Rc<dyn RenderDisplayList>,
}

fn add_node(list: &Rc<dyn RenderDisplayList>, node: Rc<dyn RdlNode>) {
    list.render_display_list_base()
        .nodes
        .borrow_mut()
        .push(RdlEntry::new(&node));
}

impl PageAccountSelect {
    const ACCOUNT_KEY_CHARACTERS: &str = "0123456789-ABCDEF";
    const IDS_ACCOUNT_ID_TIP: StringId = StringId(2762);
    const IDS_NEW_ACCOUNT_TIP: StringId = StringId(2766);
    const IDS_ACCOUNT_ID_EXPLANATION: StringId = StringId(393221);
    const IDS_INVALID_ACCOUNT_ID: StringId = StringId(1898);
    const MAX_ACCOUNT_ID_LENGTH: i32 = 40;
    pub fn new() -> Rc<Self> {
        let loader = UIPagePageLoader::new();
        let page = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIPageMasterWindowBase::new(None),
            loader,
            next_state: Cell::new(IntroState::default()),
            time: Cell::new(0.0),
            closing: Cell::new(false),
            choice: Cell::new(PageChoice::None),
            account_box_position: Cell::new(Vector::default()),
            controls: RefCell::new(None),
            explain_text: RenderDisplayListBase::new_rc(),
        });
        *page.base.description.borrow_mut() = Some(page.loader.page.clone());
        page
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn slide(&self) {
        let controls = self.controls();
        let time = self.time.get();
        let right = Vector::new(time as f32, 0.0, 0.0);
        let left = Vector::new((-time) as f32, 0.0, 0.0);
        let upward = Vector::new(0.0, time as f32, 0.0);
        Intro::set_offset(&(controls.back.clone() as Rc<dyn WindowControl>), right);
        Intro::set_offset(
            &(controls.select_server.clone() as Rc<dyn WindowControl>),
            left,
        );
        controls
            .account_box
            .move_to(self.account_box_position.get() + upward);
    }
    pub fn close(&self) {
        let controls = self.controls();
        self.closing.set(true);
        self.time.set(0.0);
        controls.back.enabled.set(false);
        controls.select_server.enabled.set(false);
        controls.back.base_rich_text_window_base().frozen.set(true);
        controls
            .select_server
            .base_rich_text_window_base()
            .frozen
            .set(true);
        controls.account_id.hide();
        controls.explain.hide();
        InterfaceSound::play(InterfaceSoundId::MotionSwish);
        self.set_tips(false);
    }
    pub fn accept(&self) {
        let controls = self.controls();
        let mut text = String::new();
        controls
            .account_id
            .get_text(&mut text, Self::MAX_ACCOUNT_ID_LENGTH + 1);
        let chars: Vec<u16> = text
            .encode_utf16()
            .map(|character| {
                if (u16::from(b'A')..=u16::from(b'Z')).contains(&character) {
                    character + (u16::from(b'a') - u16::from(b'A'))
                } else if character > 0xFF {
                    u16::from(b'?')
                } else {
                    character
                }
            })
            .collect();
        let mut key = String::from_utf16_lossy(&chars);
        if PlayerAccount::set_text_key(&mut key) {
            self.close();
            self.choice.set(PageChoice::Next);
        } else {
            let this = self.rc();
            Modal::run(async move {
                GeneralDialogs::show_error(Self::IDS_INVALID_ACCOUNT_ID, false).await;
                this.choice.set(PageChoice::None);
            });
        }
    }
    pub fn set_tips(&self, value: bool) {
        let controls = self.controls();
        controls
            .account_id
            .base_rich_text_window_base()
            .has_tip
            .set(value);
        controls
            .select_server
            .base_rich_text_window_base()
            .has_tip
            .set(value);
        controls
            .back
            .base_rich_text_window_base()
            .has_tip
            .set(value);
    }
    pub fn controls(&self) -> Rc<PageAccountSelectControlSet> {
        self.controls
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The page is not set up."))
    }
}

impl LinkTree<dyn Window3D> for PageAccountSelect {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for PageAccountSelect {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.explain_text.delete();
        self.loader.delete();
        crate::interface::ui_page_master_window_delete(self);
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        if !crate::interface::ui_page_master_window_setup(self, parent, None) {
            return false;
        }
        self.next_state.set(IntroState::None);
        *self.controls.borrow_mut() = Some(PageAccountSelectControlSet::new(&self.rc()));
        let controls = self.controls();
        controls
            .account_id
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(Self::IDS_ACCOUNT_ID_TIP);
        controls
            .select_server
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(Self::IDS_NEW_ACCOUNT_TIP);
        controls
            .back
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(ResourceStrings::IDS_BACK_TO_MAIN_MENU_TIP);
        self.add(UserCommand::Cancel);

        self.explain_text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        add_node(
            &self.explain_text,
            StyleNode::new_new_style_id(TextStyle::Text),
        );
        Intro::read_infocard(Self::IDS_ACCOUNT_ID_EXPLANATION, &self.explain_text);

        let account_id = &controls.account_id;
        account_id.set_use_style(true);
        account_id.set_ime(false);
        add_node(
            &account_id.rich_text_edit_window_base().style,
            StyleNode::new_new_style_id(TextStyle::Text),
        );
        add_node(
            &account_id.rich_text_edit_window_base().prefix,
            JustifyNode::new(TextJustify::Center),
        );
        add_node(
            &account_id.rich_text_edit_window_base().prefix,
            TextNode::new_new_text_length(" ", -1),
        );
        account_id.set_max_length(Self::MAX_ACCOUNT_ID_LENGTH);
        account_id.base_rich_text_window_base().outline.set(true);
        account_id.set_outline_color(InterfaceColors::light_blue_alpha());
        account_id.set_vertical_align(RichTextAlignment::Center);
        account_id.add_filter_characters(
            Some(Self::ACCOUNT_KEY_CHARACTERS),
            Self::ACCOUNT_KEY_CHARACTERS.len() as i32 + 1,
        );
        account_id
            .rich_text_edit_window_base()
            .replacement
            .set(u16::from(b'-'));
        account_id
            .rich_text_edit_window_base()
            .case_mode
            .set(EditCase::Upper);
        account_id.rich_text_edit_window_base().whitelist.set(true);

        controls.explain.clear();
        controls
            .explain
            .append_node(&(RdlReferenceNode::new(self.explain_text.clone()) as Rc<dyn RdlNode>));
        controls.explain.set_auto_scroll_bar(true);

        let mut key = String::new();
        if PlayerAccount::generate_text_key(&mut key) {
            let text = key;
            account_id.set_text(&text);
        }
        account_id.focus();

        self.time.set(-1.5);
        self.closing.set(false);
        self.choice.set(PageChoice::None);
        controls.back.base_rich_text_window_base().frozen.set(true);
        controls
            .select_server
            .base_rich_text_window_base()
            .frozen
            .set(true);
        account_id.hide();
        controls.explain.hide();
        self.account_box_position.set(
            controls
                .account_box
                .window3_d_base()
                .transform
                .get()
                .translation,
        );
        true
    }
    fn on_close(&self) {
        self.remove(UserCommand::Cancel);
        crate::interface::ui_page_master_window_on_close(self);
        *self.controls.borrow_mut() = None;
    }
    fn update(&self) {
        if self.time.get() <= 1.0 && !self.closing.get() {
            let mut time = self.time.get();
            Intro::slide_in(&mut time, 1.5);
            self.time.set(time);
            if self.time.get() < 0.0 {
                self.slide();
            } else {
                let controls = self.controls();
                let none = Vector::new(0.0, 0.0, 0.0);
                Intro::set_offset(&(controls.back.clone() as Rc<dyn WindowControl>), none);
                Intro::set_offset(
                    &(controls.select_server.clone() as Rc<dyn WindowControl>),
                    none,
                );
                controls
                    .account_box
                    .move_to(self.account_box_position.get());
                controls.explain.show();
                controls.account_id.show();
                controls.back.base_rich_text_window_base().frozen.set(false);
                controls
                    .select_server
                    .base_rich_text_window_base()
                    .frozen
                    .set(false);
                self.set_tips(true);
                self.time.set(2.0);
            }
            if self.time.get() > -0.8 && self.time.get() < -0.1 {
                InterfaceSound::play(InterfaceSoundId::MotionSwish);
            }
        }
        if self.closing.get() && self.choice.get() != PageChoice::None {
            self.time
                .set(self.time.get() - FrameTiming::get_delta() * 1.5);
            self.slide();
            if self.time.get() <= -0.9 {
                let controls = self.controls();
                controls.back.hide();
                controls.explain.hide();
                controls.select_server.hide();
                controls.account_id.hide();
                controls.account_box.hide();
                if self.choice.get() == PageChoice::Back {
                    self.next_state.set(IntroState::Menu);
                } else if self.choice.get() == PageChoice::Next {
                    self.next_state.set(IntroState::Servers);
                }
                self.closing.set(false);
            }
        }

        self.update_own();
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if command == WindowCommand::TextMessageButtonClicked {
            InterfaceSound::play_or_restart(InterfaceSoundId::SelectItem);
            match AccountPageButton(value) {
                AccountPageButton::SelectServer => {
                    self.accept();
                    return true;
                }
                AccountPageButton::Back => {
                    self.close();
                    self.choice.set(PageChoice::Back);
                    return true;
                }
                _ => {}
            }
            return false;
        }
        match command {
            WindowCommand::EditEntered => {
                self.accept();
                true
            }
            WindowCommand::EditCancelled => {
                self.close();
                self.choice.set(PageChoice::Back);
                true
            }
            _ => false,
        }
    }
}

impl UIPageMasterWindow for PageAccountSelect {
    fn ui_page_master_window_base(&self) -> &UIPageMasterWindowBase {
        &self.base
    }
    fn ui_page_master_window_rc(&self) -> Rc<dyn UIPageMasterWindow> {
        self.rc()
    }
}

impl UIPageIUIPage for PageAccountSelect {
    fn find(&self, name: &str) -> Option<Rc<dyn Window3D>> {
        crate::interface::ui_page_master_window_find(self, name)
    }
}

impl EventIHandler for PageAccountSelect {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event != UserCommand::Cancel {
            return crate::interface::ui_page_master_window_handle(self, event);
        }
        self.close();
        self.choice.set(PageChoice::Back);
        true
    }
}

pub struct PageAccountSelectControlSet {
    pub this: Weak<Self>,
    pub account_id: Rc<UITextEdit>,
    pub select_server: Rc<UITextMessageButton>,
    pub back: Rc<UITextMessageButton>,
    pub explain: Rc<UIRichTextWindow>,
    pub account_box: Rc<dyn Window3D>,
}

impl PageAccountSelectControlSet {
    pub fn new(page: &Rc<PageAccountSelect>) -> Rc<Self> {
        let account_id = page.require_window::<UITextEdit>("AccountID");
        let select_server = page.require_window::<UITextMessageButton>("SelectServer");
        let back = page.require_window::<UITextMessageButton>("Back");
        let explain = page.require_window::<UIRichTextWindow>("Explain");
        let account_box = page.require_window::<dyn Window3D>("AccountBoxShort");
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            account_id,
            select_server,
            back,
            explain,
            account_box,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
