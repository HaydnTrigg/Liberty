use crate::ClientMain;
use crate::PerformanceOptions;
use crate::PerformanceOptionsEnumOptionType;
use crate::common::ArchetypeClientVoiceArchetype;
use crate::common::EngineLight;
use crate::common::EngineLightBase;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::Letterbox;
use crate::common::LibraryTexture;
use crate::common::LibraryTextureBase;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Rgb;
use crate::common::VoiceProfile;
use crate::flight::CommChannel;
use crate::flight::CommDucking;
use crate::flight::CommHeadCache;
use crate::flight::CommSpeaker;
use crate::flight::CommVoice;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::HudItemState;
use crate::flight::IHudItem;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::RadioInbox;
use crate::flight::RadioMessage;
use crate::flight::StaticBlendMode;
use crate::interface::ButtonControl;
use crate::interface::ButtonControlBase;
use crate::interface::ButtonSpec;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCast;
use crate::interface::WindowManager;
use crate::interface::window3_d_delete;
use crate::screens::NeuroNetNavMap;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::CommConstants;
use liberty_game::common::Costume;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::GameMode;
use liberty_game::common::ObjectId;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::StringId;
use liberty_game::server::CommResult;
use liberty_graphics::BlendFactor;
use liberty_graphics::textures::TextureObject;
use liberty_platform::LightType;
use liberty_platform::Log;
use liberty_platform::interop::Rect;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static HUD_RECEIVER_STATIC_TEXTURE: Rc<dyn LibraryTexture> = HudReceiver::initial_static_texture();
    static HUD_RECEIVER_STATIC_BLEND: Cell<StaticBlendMode> = const { Cell::new(StaticBlendMode::AlphaAdditive) };
    static HUD_RECEIVER_DUCKING: Rc<CommDucking> = HudReceiver::initial_ducking();
    static HUD_RECEIVER_INSTANCE: RefCell<Option<Rc<HudReceiver>>> = RefCell::new(Default::default());
}

pub struct HudReceiver {
    pub this: Weak<Self>,
    pub base: Window3DBase,
    pub player_speaker: Rc<CommSpeaker>,
    pub other_speaker: Rc<CommSpeaker>,
    pub player_channel: Rc<CommChannel>,
    pub other_channel: Rc<CommChannel>,
    pub backdrop: Rc<dyn LibraryTexture>,
    pub head_rotation: Matrix3,
    pub male_offset: Vector,
    pub female_offset: Vector,
    pub head_camera: Rc<dyn GameCamera>,
    pub head_light: RefCell<Option<Rc<dyn EngineLight>>>,
    pub low_end_button: RefCell<Option<Rc<dyn Window3D>>>,
    pub item_state: Rc<HudItemState>,
}

impl HudReceiver {
    fn initial_static_texture() -> Rc<dyn LibraryTexture> {
        LibraryTextureBase::new_rc()
    }
    pub fn static_texture() -> Rc<dyn LibraryTexture> {
        HUD_RECEIVER_STATIC_TEXTURE.with(Clone::clone)
    }
    pub fn static_blend() -> StaticBlendMode {
        HUD_RECEIVER_STATIC_BLEND.with(Cell::get)
    }
    pub fn set_static_blend(value: StaticBlendMode) {
        HUD_RECEIVER_STATIC_BLEND.with(|cell| cell.set(value));
    }
    pub const STATIC_INTENSITY: u8 = 255;
    fn initial_ducking() -> Rc<CommDucking> {
        CommDucking::new()
    }
    pub fn ducking() -> Rc<CommDucking> {
        HUD_RECEIVER_DUCKING.with(Clone::clone)
    }
    pub fn instance() -> Option<Rc<HudReceiver>> {
        Self::with_instance(|cell| cell.borrow().clone())
    }
    pub fn with_instance<R>(f: impl FnOnce(&RefCell<Option<Rc<HudReceiver>>>) -> R) -> R {
        HUD_RECEIVER_INSTANCE.with(f)
    }
    pub fn new(ini: &mut IniReader) -> Rc<Self> {
        let player_speaker = CommSpeaker::new();
        let other_speaker = CommSpeaker::new();
        let backdrop: Rc<dyn LibraryTexture> = LibraryTextureBase::new_rc();
        let head_camera: Rc<dyn GameCamera> = GameCameraBase::new_rc();
        let mut head_rotation = Matrix3::default();
        let mut male_offset = Vector::default();
        let mut female_offset = Vector::default();
        let read_vector =
            |ini: &IniReader| Vector::new(ini.get_float(0), ini.get_float(1), ini.get_float(2));

        head_camera.set_clip(1.4, 50.0);
        while ini.read_value() {
            if player_speaker.view.read(ini) {
                continue;
            }
            if ini.is_value("speaker_offset") {
                Log::warning(&format!(
                    "speaker_offset is obsolete in hud ini file {}, use male_speaker_offset or female_speaker_offset instead",
                    ini.file_name()
                ));
            } else if ini.is_value("male_speaker_offset") {
                male_offset = read_vector(ini);
            } else if ini.is_value("female_speaker_offset") {
                female_offset = read_vector(ini);
            } else if ini.is_value("speaker_rotate") {
                head_rotation = OrientationMatrices::from_euler_angles(read_vector(ini));
            } else if ini.is_value("video_fovx") {
                head_camera.set_fov_x(ini.get_float(0));
            } else if ini.is_value("backdrop") {
                backdrop.load(&ini.value());
            }
        }

        let receiver = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Window3DBase::new(),
            player_channel: CommChannel::new(RadioInbox::player(), player_speaker.clone()),
            other_channel: CommChannel::new(RadioInbox::others(), other_speaker.clone()),
            player_speaker: player_speaker.clone(),
            other_speaker,
            backdrop,
            head_rotation,
            male_offset,
            female_offset,
            head_camera,
            head_light: RefCell::new(None),
            low_end_button: RefCell::new(None),
            item_state: HudItemState::new(),
        });
        receiver.setup_own(None);
        receiver.base.set_name(Some("HUD_Receiver".to_string()));

        let light: Rc<dyn EngineLight> = EngineLightBase::new_rc(LightType::Invalid);
        light.set_type(LightType::Point, false);
        light.set_position(Vector::new(0.23, 0.31, -0.92));
        light.set_color_color(Rgb {
            r: 128,
            g: 128,
            b: 128,
        });
        light.set_falloff(1e9);
        if light.enable() {
            *receiver.head_light.borrow_mut() = Some(light);
        } else {
            light.delete();
        }

        player_speaker.head_rotation.set(head_rotation);
        player_speaker.male_offset.set(male_offset);
        player_speaker.female_offset.set(female_offset);
        player_speaker
            .view
            .window_position
            .set(Vector::new(-1.068, 0.65, -2.392));
        Self::ducking().reset();
        Self::with_instance(|cell| *cell.borrow_mut() = Some(receiver.clone()));

        let button = WindowManager::create_window(
            Some("LowEndCommButton".to_string()),
            Some("ButtonControl".to_string()),
            Some(&receiver.window3_d_rc()),
            None,
        );
        if let Some(button) = button {
            ButtonControlBase::cast_window(&button)
                .expect("Specified cast is not valid.")
                .initialize(
                    ButtonSpec {
                        model: Some("interface\\HUD\\HUD_genericcomm.3db"),
                        toggled_model: None,
                        sound: None,
                        event_name: None,
                        offset: Vector::new(-0.1617, 0.0986, -0.362),
                        hardpoint: None,
                        size: Vector::new(0.0, 0.0, 0.0),
                        no_mesh_render: false,
                        no_color_change: false,
                        tool_tip: StringId::None,
                        toggled_tool_tip: StringId::None,
                    },
                    UserCommand::None,
                );
            *receiver.low_end_button.borrow_mut() = Some(button.clone());
            button.hide();
        }
        receiver
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_speaker(id: ObjectId) -> bool {
        Self::instance().is_some_and(|instance| {
            [&instance.other_speaker, &instance.player_speaker]
                .into_iter()
                .any(|speaker| {
                    speaker
                        .base
                        .sender_object
                        .get()
                        .is_some_and(|object| object.get_id() == id)
                })
        })
    }
    pub fn is_speaker_shown() -> bool {
        Self::instance().is_some_and(|instance| instance.player_speaker.view.shown.get())
            && !Letterbox::is_on()
    }
    pub fn preload_head(costume: &Costume) {
        if Self::instance().is_some()
            && CommHeadCache::instance()
                .get_or_create(costume.clone())
                .is_none()
        {
            Log::warning(&format!(
                "Failed to load costume {}/{}",
                costume.body, costume.head
            ));
        }
    }
    pub fn is_costume_empty(costume: &Costume) -> bool {
        costume.head == 0
            && costume.body == 0
            && costume.left_hand == 0
            && costume.right_hand == 0
            && costume.accessory_count() == 0
    }
    pub fn draw_static(rect: Rect) {
        let static_texture = Self::static_texture();
        if static_texture.texture() == TextureObject::none() {
            static_texture.load("static");
        }
        OpenGl::ortho_screen();
        OpenGl::bind_texture(static_texture.get_pipeline_handle(0));
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::color3ub(
            Self::STATIC_INTENSITY,
            Self::STATIC_INTENSITY,
            Self::STATIC_INTENSITY,
        );
        match Self::static_blend() {
            StaticBlendMode::Alpha => {
                OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha)
            }
            StaticBlendMode::AlphaAdditive => {
                OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::One)
            }
            StaticBlendMode::ColorSquared => {
                OpenGl::blend_function(BlendFactor::SourceColor, BlendFactor::InverseSourceAlpha)
            }
            StaticBlendMode::ColorSquaredAdditive => {
                OpenGl::blend_function(BlendFactor::SourceColor, BlendFactor::One)
            }
            StaticBlendMode::Premultiplied => {
                OpenGl::blend_function(BlendFactor::One, BlendFactor::InverseSourceAlpha)
            }
            StaticBlendMode::HalfAdditive => {
                OpenGl::color3ub(0x80, 0x80, 0x80);
                OpenGl::blend_function(BlendFactor::One, BlendFactor::One);
            }
            StaticBlendMode::Opaque => {
                OpenGl::disable(GlCapability::Blend);
                OpenGl::blend_function(BlendFactor::SourceColor, BlendFactor::InverseSourceColor);
            }
            _ => return,
        }
        let random = GameRandom::next(1 << 12);
        let offset_u = (random & 0xFF) as f32 * (1.0 / 256.0);
        let offset_v = ((random >> 4) & 0xFC) as f32 * (1.0 / 256.0);
        let left = rect.left as f32;
        let top = rect.top as f32;
        let right = rect.right as f32;
        let bottom = rect.bottom as f32;
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::tex_coord2f(offset_u, offset_v);
        OpenGl::vertex3f(left, top, 0.0);
        OpenGl::tex_coord2f(offset_u + 1.0, offset_v);
        OpenGl::vertex3f(right, top, 0.0);
        OpenGl::tex_coord2f(offset_u + 1.0, offset_v + 1.0);
        OpenGl::vertex3f(right, bottom, 0.0);
        OpenGl::tex_coord2f(offset_u, offset_v + 1.0);
        OpenGl::vertex3f(left, bottom, 0.0);
        OpenGl::end();
    }
    pub fn get_priority(&self, message: &Rc<RadioMessage>) -> i32 {
        let mut highest = -100;
        if let Some(profile) = VoiceProfile::find(message.voice.get()) {
            for line_index in 0..message.line_count.get() {
                let line = message.lines.borrow()[line_index as usize];
                if let Some(sound) = profile.find_line(line)
                    && sound.get_priority() > highest
                {
                    highest = sound.get_priority();
                }
            }
        }
        highest
    }
    pub fn complete(&self, message: &Rc<RadioMessage>) {
        if GameMode::is_single_player() {
            let line_count = message.line_count.get();
            let last_line = if line_count > 0 {
                message.lines.borrow()[(line_count - 1) as usize]
            } else {
                message.name.get().0
            };
            ClientMain::server().comm_complete(
                message.sender.get(),
                message.receiver.get(),
                last_line,
                message.result.get(),
            );
        }
    }
    pub fn set_volume(&self, message: &Rc<RadioMessage>) -> bool {
        message.volume.set(0.0);
        if self.item_state.target.get().is_none() || message.sender.get() == ObjectId::none() {
            return true;
        }

        let Some(object) = EquippedObjectBase::cast_game_object(
            ObjectDatabase::find_by_id(message.sender.get(), ObjectKind::Any)
                .and_then(|object| object.common_object())
                .as_ref(),
        ) else {
            return false;
        };
        if message.from_player() {
            return true;
        }

        let distance = (object.get_position() - self.item_state.required_target().get_position())
            .magnitude()
            - object.get_radius();
        if message.to_player() {
            message
                .volume
                .set(if CommConstants::player_far_distance() > distance {
                    0.0
                } else {
                    CommConstants::player_far_distance_attenuation()
                });
            return true;
        }

        let (max_distance, start_attenuation, max_distance_attenuation) =
            if self.get_priority(message) > CommConstants::walla_priority_cutoff() {
                (
                    CommConstants::chatter_max_distance(),
                    CommConstants::chatter_start_attenuation(),
                    CommConstants::chatter_max_distance_attenuation(),
                )
            } else {
                (
                    CommConstants::walla_max_distance(),
                    CommConstants::walla_start_attenuation(),
                    CommConstants::walla_max_distance_attenuation(),
                )
            };
        if distance <= 0.0 {
            message.volume.set(start_attenuation);
        } else if distance > max_distance {
            return false;
        } else {
            message.volume.set(
                (max_distance_attenuation - start_attenuation) * (distance / max_distance)
                    + start_attenuation,
            );
        }
        true
    }
    pub fn play(&self, channel: &Rc<CommChannel>, message: &Rc<RadioMessage>) {
        let Some(profile) = VoiceProfile::find(message.voice.get()) else {
            Log::warning(&format!(
                "invalid VOICE id ({}) attempted to speak",
                message.voice.get()
            ));
            return;
        };

        if !self.set_volume(message) {
            message.result.set(CommResult::CutOff);
            self.complete(message);
            return;
        }

        channel.priority.set(self.get_priority(message));
        channel.playing.set(true);
        let to_player = message.to_player();
        let from_player = message.from_player();
        if !to_player && !from_player {
            channel.speaker.play_voice(message, true);
            return;
        }

        let letterbox = Letterbox::is_on();
        let costume = message.costume.borrow().clone();
        if to_player && !from_player && !Self::is_costume_empty(&costume) && !letterbox {
            let speaker = &channel.speaker;
            InterfaceSound::play_or_restart(InterfaceSoundId::CommWindow);
            let from = EquippedObjectBase::cast_game_object(
                ObjectDatabase::find_by_id(message.sender.get(), ObjectKind::Any)
                    .and_then(|object| object.common_object())
                    .as_ref(),
            );
            speaker.show_face(
                from.as_ref(),
                &costume,
                message.name.get(),
                &profile,
                Some(&self.window3_d_rc()),
            );
            speaker.speak(message, false, true, false);
        } else {
            channel.speaker.play_voice(message, !letterbox);
        }
    }
    pub fn update_channel(&self, channel: &Rc<CommChannel>, delta: f32) {
        let done = channel.speaker.update_message(delta);
        if done {
            channel.priority.set(0);
            channel.playing.set(false);
        }

        let message = RadioMessage::new();
        if !channel.inbox.peek(&message) {
            return;
        }

        let priority = self.get_priority(&message);
        let mut dropped = false;
        if priority < 0 && channel.playing.get() && priority < channel.priority.get() {
            let next = RadioMessage::new();
            channel.inbox.pop(&next);
            dropped = true;
            next.result.set(CommResult::CutOff);
            self.complete(&next);
        }
        if channel.playing.get() && channel.priority.get() < 0 && priority > channel.priority.get()
        {
            channel.speaker.cut_off();
        }
        if dropped {
            return;
        }

        if done {
            channel.inbox.pop(&message);
            self.play(channel, &message);
        } else if priority <= CommConstants::conflict_priority_cutoff() {
            let next = RadioMessage::new();
            channel.inbox.pop(&next);
            next.result.set(CommResult::CutOff);
            self.complete(&next);
        }
    }
}

impl LinkTree<dyn Window3D> for HudReceiver {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudReceiver {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        let low_end_button = self.low_end_button.borrow().clone();
        WindowManager::destroy(low_end_button.as_ref());
        self.backdrop.release();
        let head_light = self.head_light.take();
        if let Some(head_light) = head_light {
            head_light.delete();
        }
        CommHeadCache::instance().clear();
        Self::with_instance(|cell| cell.take());
        self.head_camera.delete();
        self.backdrop.delete();
        self.other_speaker.delete();
        self.player_speaker.delete();
        self.item_state.delete();
        window3_d_delete(self);
    }
    fn update(&self) {
        let low_end_button = self.low_end_button.borrow().clone();
        if let Some(low_end_button) = low_end_button {
            if self.player_speaker.view.shown.get()
                && (PerformanceOptions::get_enum_option(
                    PerformanceOptionsEnumOptionType::UseDynamicCommHead,
                )
                .partial_cmp(&0.0)
                .is_none_or(Ordering::is_le)
                    || self.player_speaker.no_head.get())
            {
                low_end_button.show();
            } else {
                low_end_button.hide();
            }
        }

        if FrameTiming::is_game_suspended() {
            return;
        }
        self.update_own();
        let delta = FrameTiming::get_delta() as f32;
        self.update_channel(&self.player_channel, delta);
        self.update_channel(&self.other_channel, delta);
        let level = Self::ducking().fade(delta);
        self.other_channel.speaker.base.ducking_level.set(level);
        self.player_speaker
            .update(delta, &self.head_camera.engine_camera_rc());
    }
    fn update_disabled(&self) {
        self.update();
    }
    fn draw(&self) {
        if Letterbox::is_on()
            || NeuroNetNavMap::is_open()
            || WindowManager::find(Some("NN_Trade")).is_some()
        {
            return;
        }

        let texture = self.backdrop.get_pipeline_handle(0);
        let speaker = &self.player_speaker;
        let view = &speaker.view;
        let window_camera = WindowManager::get_camera();
        if view.shown.get() {
            speaker.draw_frame();
            if PerformanceOptions::get_enum_option(
                PerformanceOptionsEnumOptionType::UseDynamicCommHead,
            ) > 0.0
            {
                let has_model = speaker
                    .head
                    .borrow()
                    .as_ref()
                    .is_some_and(|head| head.deformable.borrow().is_some());
                if has_model {
                    let head_light = self.head_light.borrow().clone();
                    speaker.draw_head(
                        &(self.head_camera.clone() as Rc<dyn IRenderCamera>),
                        head_light.as_ref(),
                        &texture,
                    );
                    OpenGl::set_viewport_to_camera(Some(&window_camera));
                }
                OpenGl::set_viewport_to_camera(Some(&window_camera));
                view.draw();
                OpenGl::ortho_screen();
                OpenGl::disable(GlCapability::CullFace);
                if view.show_static.get() {
                    Self::draw_static(view.static_rect.get());
                }
            }
            OpenGl::set_viewport_to_camera(Some(&window_camera));
            OpenGl::set_camera(Some(&window_camera));
        }
        self.draw_own();
    }
}

impl IHudItem for HudReceiver {
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn item_state(&self) -> Rc<HudItemState> {
        self.item_state.clone()
    }
    fn delete(&self) {
        Window3D::delete(self);
    }
    fn keep(&self) -> bool {
        RadioInbox::player().count.set(0);
        RadioInbox::others().count.set(0);
        true
    }
}
