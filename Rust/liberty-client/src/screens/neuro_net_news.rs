use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::common::ArchetypeClientIniSound;
use crate::common::DisplayManager;
use crate::common::Font;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::FrameTiming;
use crate::common::ModelLoader;
use crate::common::ResourceStrings;
use crate::common::Sound;
use crate::common::SwappedMaterial;
use crate::common::TextAlignment;
use crate::common::utf16_length;
use crate::interface::ButtonControl;
use crate::interface::ButtonIcons;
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
use crate::screens::read_rich_text;
use crate::screens::same_object;
use crate::screens::share_button_sides;
use crate::screens::styled_list;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::IdString;
use liberty_game::common::MarketGoodInfo;
use liberty_game::common::NewsBroadcastProperties;
use liberty_game::common::NewsIcon;
use liberty_game::common::StringId;
use liberty_game::common::TextStyle;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_rendering::materials::MaterialSet;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetNews {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub frame_position: Cell<Vector>,
    pub ticker_text: RefCell<String>,
    pub ticker_character_widths: RefCell<Vec<i32>>,
    pub ticker_shift: Cell<f32>,
    pub ticker_first_character: Cell<i32>,
    pub ticker_shown_text: RefCell<String>,
    pub video_screen_material_library: RefCell<MaterialSet>,
    pub video_logo: RefCell<Option<String>>,
    pub video_material: Rc<SwappedMaterial>,
    pub first_row: Cell<i32>,
    pub shown_story: Cell<i32>,
    pub news: RefCell<Vec<Rc<NewsBroadcastProperties>>>,
    pub news_count: Cell<i32>,
    pub row_headline_positions: RefCell<Vec<Vector>>,
    pub hovered_story: Cell<i32>,
    pub selected_row: Cell<i32>,
    pub vendor_sound: Cell<IdString>,
    pub sound_playing: Cell<bool>,
    pub controls: RefCell<Option<Rc<NeuroNetNewsControlSet>>>,
}

impl NeuroNetNews {
    pub const ROW_COUNT: i32 = 5;
    pub const IDS_TITLE: StringId = StringId(1195);
    pub const IDS_CLOSE_TIP: StringId = StringId(1066);
    pub const IDS_HEADLINE_TIP: StringId = StringId(1067);
    pub const TICKER_FONT: &str = "NewsTicker";
    pub const TICKER_PIXELS_PER_SECOND: f32 = 50.0;
    pub const TICKER_SCREEN_WIDTH_SHARE: f32 = 0.73125;
    pub const TICKER_MIN_LENGTH: i32 = 128;
    pub const TICKER_MAX_SHOWN_CHARACTERS: i32 = 256;
    pub const NEWS_ICONS: [&str; 7] = [
        "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
        "Interface\\NeuroNet\\NewsVendor\\NEWS_missioncriticalnews.3db",
        "Interface\\NeuroNet\\NewsVendor\\NEWS_worldnews.3db",
        "Interface\\NeuroNet\\NewsVendor\\NEWS_missionlead.3db",
        "Interface\\NeuroNet\\NewsVendor\\NEWS_system.3db",
        "Interface\\NeuroNet\\NewsVendor\\NEWS_faction.3db",
        "Interface\\NeuroNet\\NewsVendor\\NEWS_universe.3db",
    ];
    pub const NEWS_ICON_TIPS: [StringId; 7] = [
        StringId(0x4AE),
        StringId(0x4AF),
        StringId(0x4B0),
        StringId(0x4B1),
        StringId(0x67C),
        StringId(0x67D),
        StringId(0x67E),
    ];
    pub const NEWS_ICON_COUNT: u32 = 7;
    pub const TICKER_TEXT_LIMIT: i32 = 1024;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            frame_position: Cell::new(Vector::default()),
            ticker_text: RefCell::new(String::new()),
            ticker_character_widths: RefCell::new(Vec::new()),
            ticker_shift: Cell::new(0.0),
            ticker_first_character: Cell::new(0),
            ticker_shown_text: RefCell::new(String::new()),
            video_screen_material_library: RefCell::new(MaterialSet::none()),
            video_logo: RefCell::new(None),
            video_material: SwappedMaterial::new(),
            first_row: Cell::new(0),
            shown_story: Cell::new(0),
            news: RefCell::new(Vec::new()),
            news_count: Cell::new(0),
            row_headline_positions: RefCell::new(vec![Vector::default(); Self::ROW_COUNT as usize]),
            hovered_story: Cell::new(-1),
            selected_row: Cell::new(0),
            vendor_sound: Cell::new(IdString::new()),
            sound_playing: Cell::new(false),
            controls: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn release_video(&self) {
        self.video_material.release();
        *self.video_logo.borrow_mut() = None;
        self.video_material.reset();
    }
    fn stop_sound(&self) {
        if self.sound_playing.get() {
            Sound::stop_all_sound(ArchetypeClientIniSound::find(self.vendor_sound.get()).as_ref());
        }
    }
    fn close(&self) {
        NavBar::resume_pending_entry(false);
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    fn get_icon(item: &Rc<NewsBroadcastProperties>) -> (String, StringId) {
        let icon = item.icon.get().0;
        if (icon as u32) < Self::NEWS_ICON_COUNT {
            return (
                Self::NEWS_ICONS[icon as usize].to_string(),
                Self::NEWS_ICON_TIPS[icon as usize],
            );
        }
        (Self::NEWS_ICONS[0].to_string(), Self::IDS_HEADLINE_TIP)
    }
    fn controls(&self) -> Rc<NeuroNetNewsControlSet> {
        self.controls
            .borrow()
            .clone()
            .expect("The news window has no controls.")
    }
    fn set_controls(&self, value: Rc<NeuroNetNewsControlSet>) {
        *self.controls.borrow_mut() = Some(value);
    }
    fn build_list(&self) {
        let controller = LocationController::instance();
        let base_news = controller.get_news(controller.current_base.get());
        let count = base_news.count();
        let news: Vec<Rc<NewsBroadcastProperties>> =
            (0..count).map(|_| NewsBroadcastProperties::new()).collect();
        let old_news = self.news.replace(news.clone());
        for old in old_news.iter().rev() {
            old.delete();
        }
        self.news_count.set(count);

        let records = base_news.records.borrow().clone();
        let mut used = vec![false; count as usize];
        let mut taken_count = 0;
        let wanted: [fn(&NewsBroadcastProperties) -> bool; 4] = [
            |item| item.autoselect.get(),
            |item| item.icon.get() == NewsIcon::Critical,
            |item| item.breaking.get(),
            |_| true,
        ];
        for is_wanted in wanted {
            for news_index in 0..count as usize {
                let item = &records[news_index];
                if !used[news_index] && is_wanted(item) {
                    news[taken_count].copy_from(item);
                    taken_count += 1;
                    used[news_index] = true;
                }
            }
        }

        self.first_row.set(0);
        self.shown_story
            .set(if self.news_count.get() > 0 { 0 } else { -1 });
        self.controls()
            .scroll
            .set_scroll_range(0, self.news_count.get() - 1);
    }
    fn refresh_rows(&self) {
        let controls = self.controls();
        let news = self.news.borrow().clone();
        let mut text = String::new();
        let mut row = 0usize;

        for news_index in self.first_row.get()..self.news_count.get() {
            let item = &news[news_index as usize];
            controls.row_icons[row].window3_d_base().active.set(true);
            controls.row_icon_frames[row]
                .window3_d_base()
                .active
                .set(true);
            controls.row_boxes[row].window3_d_base().active.set(true);
            controls.row_headlines[row]
                .window3_d_base()
                .active
                .set(true);
            controls.row_icons[row].show();
            controls.row_icon_frames[row].show();
            controls.row_boxes[row].show();
            controls.row_headlines[row].show();

            let (model, tip) = Self::get_icon(item);
            controls.row_icons[row].set_model(model, None);
            controls.row_icon_frames[row].set_tool_tip(tip);

            item.headline.format(&mut text, 1024);
            controls.row_headlines[row].replace_text(Some(&text));
            let mut headline_position = self.row_headline_positions.borrow()[row];
            if (controls.row_headlines[row].block().get_line_count() as u32) < 2 {
                headline_position.y -= 0.016;
            }
            controls.row_headlines[row].set_model_offset(headline_position);

            let shown = news_index == self.shown_story.get();
            controls.row_icon_frames[row].set_selected(shown);
            controls.row_boxes[row].set_selected(shown);

            row += 1;
            if row >= Self::ROW_COUNT as usize {
                return;
            }
        }

        for row in row..Self::ROW_COUNT as usize {
            controls.row_icons[row].window3_d_base().active.set(false);
            controls.row_icon_frames[row]
                .window3_d_base()
                .active
                .set(false);
            controls.row_boxes[row].window3_d_base().active.set(false);
            controls.row_headlines[row]
                .window3_d_base()
                .active
                .set(false);
            controls.row_icons[row].hide();
            controls.row_icon_frames[row].hide();
            controls.row_boxes[row].hide();
            controls.row_headlines[row].hide();
            controls.row_icons[row].set_model(Self::NEWS_ICONS[0].to_string(), None);
            controls.row_boxes[row].replace_text_ids(StringId::None);
            controls.row_headlines[row].replace_text_ids(StringId::None);
        }
    }
    fn show_story(&self) {
        if self.shown_story.get() == -1 {
            return;
        }

        let controls = self.controls();
        let item = self.news.borrow()[self.shown_story.get() as usize].clone();
        let mut text = String::new();
        item.headline.format(&mut text, 4096);
        controls.story_headline.replace_text(Some(&text));
        item.text.format(&mut text, 4096);

        let list = styled_list(TextStyle::Text);
        read_rich_text(&list, &text);
        controls.story_text.set_scroll(0, 0);
        controls.story_text.clear();
        controls.story_text.append(&list);

        self.show_video();

        let (model, tip) = Self::get_icon(&item);
        controls.story_icon.set_model(model, None);
        controls.story_icon.set_tool_tip(tip);
        list.delete();
    }
    fn select_story(&self) {
        self.refresh_rows();
        self.show_story();
        if self.shown_story.get() == -1 {
            return;
        }
        let item = self.news.borrow()[self.shown_story.get() as usize].clone();
        KnowledgeMap::learn_text(&item.headline);
        KnowledgeMap::learn_text(&item.text);
    }
    fn show_video(&self) {
        let logo = self.news.borrow()[self.shown_story.get() as usize].get_logo_texture();
        if self.video_logo.borrow().is_some() && *self.video_logo.borrow() == logo {
            return;
        }

        self.release_video();
        *self.video_logo.borrow_mut() = logo.clone();
        if !self
            .video_material
            .set_material_str("MV_vidmaterial".to_string())
        {
            Log::error("Cannot find material MV_vidmaterial in News Vendor");
        }
        self.video_material.swap(
            logo.as_deref(),
            Some("Interface\\NeuroNet\\NewsVendor\\NewsVendor.txm"),
        );
    }
    fn build_ticker(&self) {
        let mut text = String::new();
        let mut name = String::new();

        let controller = LocationController::instance();
        let market = controller.require_market(controller.current_base.get());
        let mut goods = Vec::new();
        market.find_goods(&mut goods, GoodType::Commodity);

        let append_if_room = |text: &mut String, pieces: &[&str]| {
            let length: u32 = pieces.iter().map(|piece| utf16_length(piece)).sum();
            if utf16_length(text) + length < Self::TICKER_TEXT_LIMIT as u32 {
                for piece in pieces {
                    text.push_str(piece);
                }
            }
        };

        let news = self.news.borrow().clone();
        loop {
            for item in &news {
                if item.breaking.get() {
                    item.headline.format(&mut name, 256);
                    append_if_room(&mut text, &[&name, " --- "]);
                }
            }

            for good in &goods {
                if !MarketGoodInfo::is_sold_by_base(&good.entry) {
                    continue;
                }
                let id = good.entry.good_id.get();
                let price = FloatConversion::double_to_int((market.get_price(id) as f64).floor());
                let good_info = GoodList::require(id);
                if price <= 0 || good_info.ids_name.get() == StringId::None {
                    continue;
                }
                name = ResourceStrings::load(good_info.ids_name.get(), 256);
                if name.is_empty() {
                    let nickname = IdString {
                        id: good_info.good_id.get().value,
                    };
                    Log::warning(&format!(
                        "Failed to find string resource {} for good {}",
                        good_info.ids_name.get().0,
                        nickname.get_string()
                    ));
                }
                name.make_ascii_uppercase();
                append_if_room(&mut text, &[&name, " ", &price.to_string(), " --- "]);
            }

            if text.is_empty() || utf16_length(&text) >= Self::TICKER_MIN_LENGTH as u32 {
                break;
            }
        }

        let mut widths = vec![0; utf16_length(&text) as usize];
        Font::require_font(Self::TICKER_FONT).get_widths(&text, -1, &mut widths);
        *self.ticker_text.borrow_mut() = text;
        *self.ticker_character_widths.borrow_mut() = widths;
        self.draw_ticker(0, 0.0);
    }
    fn draw_ticker(&self, start: i32, shift: f32) {
        let ticker_text: Vec<u16> = self.ticker_text.borrow().encode_utf16().collect();
        let length = ticker_text.len() as i32;
        if length == 0 {
            return;
        }

        let mut shown_width = -shift;
        let width_limit = DisplayManager::layout_width() as f32 * Self::TICKER_SCREEN_WIDTH_SHARE;
        let mut shown_chars = Vec::new();
        {
            let widths = self.ticker_character_widths.borrow();
            for shown_count in 0..length {
                let text_index = ((shown_count + start) % length) as usize;
                if shown_count >= Self::TICKER_MAX_SHOWN_CHARACTERS || shown_width >= width_limit {
                    break;
                }
                shown_chars.push(ticker_text[text_index]);
                shown_width += widths[text_index] as f32;
            }
        }
        let shown_text = String::from_utf16_lossy(&shown_chars);
        *self.ticker_shown_text.borrow_mut() = shown_text.clone();
        let right_cut = shown_width - width_limit;
        let controls = self.controls();
        controls.ticker.replace_text(Some(&shown_text));
        controls.ticker.set_cut(shift, right_cut);
    }
}

impl LinkTree<dyn Window3D> for NeuroNetNews {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetNews {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.stop_sound();
        self.release_video();
        self.video_screen_material_library
            .replace(MaterialSet::none())
            .dispose();
        let news = self.news.borrow().clone();
        for item in news.iter().rev() {
            item.delete();
        }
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
        self.frame_position.set(Vector::new(0.0, -0.1, -1.498));
        let zero = Vector::new(0.0, 0.0, 0.0);
        self.set_controls(NeuroNetNewsControlSet::new(&self.rc()));
        self.base.base.z_order.set(NeuroNet::ORDER_CONTROLS);
        self.set_offset(zero);
        self.move_to(self.base.base.transform.get().translation);

        self.build_list();
        self.build_ticker();
        self.select_story();
        self.add_cancel();

        self.stop_sound();
        self.vendor_sound
            .set(IdString::new_name(Some("news_vendor_open")));
        Sound::play(
            ArchetypeClientIniSound::find(self.vendor_sound.get()).as_ref(),
            None,
            false,
        );
        self.sound_playing.set(true);
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        let delta_time = FrameTiming::get_delta() as f32;
        let length = self.ticker_character_widths.borrow().len() as i32;
        if length != 0 {
            self.ticker_shift
                .set(self.ticker_shift.get() + delta_time * Self::TICKER_PIXELS_PER_SECOND);
            loop {
                let width = self.ticker_character_widths.borrow()
                    [self.ticker_first_character.get() as usize] as f32;
                if self.ticker_shift.get() < width {
                    break;
                }
                self.ticker_shift.set(self.ticker_shift.get() - width);
                self.ticker_first_character
                    .set(self.ticker_first_character.get() + 1);
                if self.ticker_first_character.get() >= length {
                    self.ticker_first_character.set(0);
                }
            }
            self.draw_ticker(
                self.ticker_first_character.get(),
                FloatConversion::double_to_int((self.ticker_shift.get() as f64 + 0.5).floor())
                    as f32,
            );
        }
        window3_d_update(self);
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
        let controls = self.controls();
        let shown_row = self.shown_story.get() - self.first_row.get();
        let hovered_row = self.hovered_story.get() - self.first_row.get();
        let is_row = |window: &Rc<dyn Window3D>, row: i32| {
            let control = window.as_control();
            same_object(
                control.as_ref(),
                Some(&controls.row_icon_frames[row as usize]),
            ) || same_object(control.as_ref(), Some(&controls.row_boxes[row as usize]))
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
        share_button_sides(&controls.row_boxes);
        controls
            .background
            .window3_d_base()
            .z_order
            .set(NeuroNet::ORDER_BACKGROUND);
        controls
            .story_text
            .window3_d_base()
            .z_order
            .set(NeuroNet::ORDER_TEXT);
        window_control_draw(self);
        ButtonIcons::flush();
        ButtonIcons::load();
    }
}

impl WindowControl for NeuroNetNews {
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
        let controls = self.controls();
        match message {
            ControlNotification::ScrollChanged => {
                if same_object(sender, Some(&controls.scroll)) && value != self.first_row.get() {
                    self.first_row.set(value);
                    self.refresh_rows();
                }
                false
            }
            ControlNotification::MouseEnter | ControlNotification::MouseLeave => {
                for row_index in 0..Self::ROW_COUNT {
                    if message == ControlNotification::MouseEnter {
                        self.hovered_story.set(self.first_row.get() + row_index);
                    } else if self.hovered_story.get() == self.first_row.get() + row_index {
                        self.hovered_story.set(-1);
                    }
                    let frame = &controls.row_icon_frames[row_index as usize];
                    let row_box = &controls.row_boxes[row_index as usize];
                    if same_object(sender, Some(frame)) || same_object(sender, Some(row_box)) {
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
                if same_object(sender, Some(&controls.close_button)) {
                    self.close();
                    return false;
                }

                self.selected_row.set(-1);
                for row_index in 0..Self::ROW_COUNT {
                    if same_object(sender, Some(&controls.row_icon_frames[row_index as usize]))
                        || same_object(sender, Some(&controls.row_boxes[row_index as usize]))
                    {
                        self.selected_row.set(row_index);
                        break;
                    }
                }
                self.shown_story
                    .set(self.first_row.get() + self.selected_row.get());
                self.select_story();
                false
            }
            _ => false,
        }
    }
}

impl IDataViewOwner for NeuroNetNews {}

impl EventIHandler for NeuroNetNews {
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

pub struct NeuroNetNewsControlSet {
    pub this: Weak<Self>,
    pub background: Rc<StaticControl>,
    pub close_button: Rc<dyn ButtonControl>,
    pub row_icons: Vec<Rc<StaticControl>>,
    pub row_icon_frames: Vec<Rc<dyn WireButtonControl>>,
    pub row_boxes: Vec<Rc<dyn WireButtonControl>>,
    pub row_headlines: Vec<Rc<dyn TextControl>>,
    pub scroll: Rc<dyn UIScroll>,
    pub ticker: Rc<dyn TextControl>,
    pub story_icon: Rc<StaticControl>,
    pub story_headline: Rc<dyn TextControl>,
    pub story_text: Rc<dyn RichTextWindow>,
}

impl NeuroNetNewsControlSet {
    pub fn new(window: &Rc<NeuroNetNews>) -> Rc<Self> {
        let zero = Vector::new(0.0, 0.0, 0.0);
        let mut row_icons = Vec::new();
        let mut row_icon_frames = Vec::new();
        let mut row_boxes = Vec::new();
        let mut row_headlines: Vec<Rc<dyn TextControl>> = Vec::new();

        let background = window.create_static(
            Some("NewsBackground"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp"),
                position: window.frame_position.get(),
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
            Some("NewsHeadlinesFrame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db"),
                position: window.frame_position.get() + Vector::new(-0.215, 0.217, 0.0),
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
            Some("NewsStoryFrame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db"),
                position: window.frame_position.get() + Vector::new(-0.006, -0.149, 0.0),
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
            Some("NewsVideoFrame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db"),
                position: window.frame_position.get() + Vector::new(0.364, 0.24, 0.0),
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
            Some("NewsTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: window.frame_position.get() + Vector::new(-0.003, 0.471, 0.0),
                hardpoint: None,
                width: 1.22,
                height: 0.03,
                ids: NeuroNetNews::IDS_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        *window.video_screen_material_library.borrow_mut() = ModelLoader::load_material_library(
            Some("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db"),
        );
        window.create_static(
            Some("NewsVideoScreen"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db"),
                position: window.frame_position.get() + Vector::new(0.364, 0.24, 0.0),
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
        let close_button = window.create_button_control(
            Some("NewsCloseButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: window.frame_position.get() + Vector::new(0.591, 0.461, 0.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNews::IDS_CLOSE_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let top_row_position = window.frame_position.get() + Vector::new(-0.39, 0.36, 0.0);
        for row_index in 0..NeuroNetNews::ROW_COUNT {
            let row_position = top_row_position - Vector::new(0.0, row_index as f32 * 0.0615, 0.0);
            let name = format!("NewsHeadlineIcon{row_index}");
            row_icons.push(window.create_static(
                Some(&name),
                StaticSpec {
                    model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db"),
                    position: row_position + Vector::new(-0.125, 0.0, 0.0),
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
            let name = format!("NewsHeadlineIconFrame{row_index}");
            row_icon_frames.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: row_position + Vector::new(-0.125, 0.0, 0.0),
                    size: Vector::new(0.03, 0.03, 0.0),
                    white: false,
                    tool_tip: NeuroNetNews::IDS_HEADLINE_TIP,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("NewsHeadlineBox{row_index}");
            row_boxes.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: None,
                    position: row_position + Vector::new(0.19, 0.0, 0.0),
                    size: Vector::new(0.245, 0.031, 0.0),
                    white: false,
                    tool_tip: NeuroNetNews::IDS_HEADLINE_TIP,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("NewsHeadlineHeadline{row_index}");
            let headline_position = row_position + Vector::new(-0.045, 0.036, 0.0);
            window.row_headline_positions.borrow_mut()[row_index as usize] = headline_position;
            row_headlines.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("NewsMission"),
                    position: headline_position,
                    hardpoint: None,
                    width: 0.475,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ));
            row_headlines[row_index as usize].block().set_wrap(true);
        }
        let scroll = window.create_scroll(
            Some("NewsHeadlineScroll"),
            window.frame_position.get() + Vector::new(0.09, 0.39699998, 0.0),
            0.019,
            0.317,
            ScrollRange {
                first: 0,
                last: 5,
                page: 5,
            },
            false,
        );
        let ticker = window.create_text(
            Some("NewsTicker"),
            TextSpec {
                font: Some(NeuroNetNews::TICKER_FONT),
                position: window.frame_position.get() + Vector::new(0.10500002, -0.342, 0.0),
                hardpoint: None,
                width: 1.35,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let story_icon = window.create_static(
            Some("NewsStoryIcon"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db"),
                position: Vector::new(-0.535, -0.111, window.frame_position.get().z),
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
        let story_headline = window.create_text(
            Some("NewsStoryHeadline"),
            TextSpec {
                font: Some("Normal"),
                position: window.frame_position.get() + Vector::new(0.02, -0.006, 0.0),
                hardpoint: None,
                width: 1.18,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let story_text = window.create_rich_text(
            Some("NewsStoryText"),
            1.08,
            0.27,
            window.frame_position.get() + Vector::new(-0.556, -0.051, 0.0),
            true,
        );

        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            background,
            close_button,
            row_icons,
            row_icon_frames,
            row_boxes,
            row_headlines,
            scroll,
            ticker,
            story_icon,
            story_headline,
            story_text,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
