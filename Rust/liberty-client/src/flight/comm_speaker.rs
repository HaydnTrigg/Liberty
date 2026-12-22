use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::PerformanceOptions;
use crate::PerformanceOptionsEnumOptionType;
use crate::common::ArchetypeClientVoiceArchetype;
use crate::common::EngineCamera;
use crate::common::EngineLight;
use crate::common::EngineLightBase;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::ResourceStrings;
use crate::common::Rgb;
use crate::common::TextAlignment;
use crate::common::VoiceProfile;
use crate::common::WString;
use crate::flight::CommHeadCache;
use crate::flight::CommView;
use crate::flight::CommVoice;
use crate::flight::CommVoiceBase;
use crate::flight::Hud;
use crate::flight::ObjectNames;
use crate::flight::RadioMessage;
use crate::flight::comm_voice_delete;
use crate::interface::EngineCharacter;
use crate::interface::InterfaceColors;
use crate::interface::TextControl;
use crate::interface::TextControlBase;
use crate::interface::TextSpec;
use crate::interface::Window3D;
use crate::interface::WindowCast;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::animation::AnimationOptions;
use liberty_game::common::Costume;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::Gender;
use liberty_game::common::ObjectId;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::StringId;
use liberty_game::server::CommResult;
use liberty_graphics::BlendFactor;
use liberty_graphics::CompareFunction;
use liberty_graphics::CullMode;
use liberty_graphics::PipelineTexture;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommSpeaker {
    pub this: Weak<Self>,
    pub base: CommVoiceBase,
    pub view: Rc<CommView>,
    pub head: RefCell<Option<Rc<EngineCharacter>>>,
    pub no_head: Cell<bool>,
    pub head_rotation: Cell<Matrix3>,
    pub male_offset: Cell<Vector>,
    pub female_offset: Cell<Vector>,
    pub message_name_ids: Cell<StringId>,
    pub silence_left: Cell<f32>,
    pub text_window: RefCell<Option<Rc<dyn Window3D>>>,
    pub speaking: Cell<bool>,
    pub sender: Cell<ObjectId>,
    pub receiver: Cell<ObjectId>,
    pub last_line: Cell<u32>,
}

impl CommSpeaker {
    pub const BACKDROP_U: f32 = 1.0;
    pub const BACKDROP_V: f32 = 1.0;
    pub const BACKDROP_DEPTH: f32 = -30.0;
    pub const FRAME_SIZE: f32 = 0.207;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: CommVoiceBase::new(),
            view: CommView::new(),
            head: RefCell::new(None),
            no_head: Cell::new(false),
            head_rotation: Cell::new(Default::default()),
            male_offset: Cell::new(Default::default()),
            female_offset: Cell::new(Default::default()),
            message_name_ids: Cell::new(Default::default()),
            silence_left: Cell::new(0.0),
            text_window: RefCell::new(None),
            speaking: Cell::new(false),
            sender: Cell::new(ObjectId::none()),
            receiver: Cell::new(ObjectId::none()),
            last_line: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn play_voice(&self, message: &Rc<RadioMessage>, pan: bool) {
        self.release();
        self.speak(message, false, false, pan);
    }
    pub fn close_view(&self) {
        if self.view.close() {
            *self.head.borrow_mut() = None;
            let text_window = self.text_window.borrow().clone();
            if let Some(text_window) = text_window {
                text_window.hide();
            }
        }
    }
    pub fn speak(&self, message: &Rc<RadioMessage>, play_static: bool, duck: bool, pan: bool) {
        let playback = self.play(message, play_static, duck, pan);
        self.sender.set(playback.sender);
        self.receiver.set(playback.receiver);
        self.last_line.set(playback.last_line);
        self.silence_left.set(message.radio_silence.get());
    }
    pub fn load_text(ids: StringId, text: &mut String) {
        *text = ResourceStrings::load(ids, 256);
    }
    pub fn release(&self) {
        let text_window = self.text_window.borrow().clone();
        if text_window.is_some() {
            WindowManager::destroy(text_window.as_ref());
            *self.text_window.borrow_mut() = None;
        }
        self.stop();
        *self.head.borrow_mut() = None;
        self.no_head.set(false);
        self.speaking.set(false);
        self.sender.set(ObjectId::none());
        self.receiver.set(ObjectId::none());
        self.last_line.set(0);
    }
    pub fn show_face(
        &self,
        from: Option<&Rc<dyn EquippedObject>>,
        costume: &Costume,
        name: StringId,
        profile: &Rc<VoiceProfile>,
        parent: Option<&Rc<dyn Window3D>>,
    ) {
        self.release();
        let from = from.map(|from| from.clone() as Rc<dyn SimpleObject>);
        self.base.sender_object.copy_from(from.as_ref());
        self.message_name_ids.set(name);
        self.view.open();
        if PerformanceOptions::get_enum_option(PerformanceOptionsEnumOptionType::UseDynamicCommHead)
            > 0.0
        {
            let head = CommHeadCache::instance().get_or_create(costume.clone());
            *self.head.borrow_mut() = head.clone();
            self.no_head.set(false);
            if let Some(head) = head {
                let mut transform = Transform::identity();
                transform.orientation = self.head_rotation.get();
                let gender = CostumeDescriptions::required().get_costume_gender(costume);
                if gender == Gender::Male {
                    transform.translation = self.male_offset.get();
                } else if gender == Gender::Female {
                    transform.translation = self.female_offset.get();
                } else {
                    Log::warning("Invalid gender for comm appearance");
                    transform.translation = self.male_offset.get();
                }
                head.set_floor_height(transform.translation.y);
                head.set_position(transform.translation);
                head.set_orientation(transform.orientation);

                let scripts = profile.get_scripts();
                for script in &scripts {
                    head.play(Some(script), 0.0, 0.0, 1.0, AnimationOptions::default());
                }
                head.advance(0.1);
                head.stop();
                for script in &scripts {
                    head.play(
                        Some(script),
                        0.0,
                        0.3,
                        1.0,
                        AnimationOptions {
                            r#loop: true,
                            ..Default::default()
                        },
                    );
                }
            }
        } else {
            *self.head.borrow_mut() = None;
            self.no_head.set(true);
        }

        if self.text_window.borrow().is_none() {
            let created = WindowManager::create_window(
                Some("CommText".to_string()),
                Some("TextControl".to_string()),
                parent,
                None,
            );
            *self.text_window.borrow_mut() = created;
        }
        let Some(text_window) = self.text_window.borrow().clone() else {
            return;
        };

        text_window.show();
        let control =
            TextControlBase::cast_window(&text_window).expect("Specified cast is not valid.");
        control.initialize(
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(-0.51, 0.229, -1.0),
                hardpoint: None,
                width: 0.129,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        control.block().set_wrap(true);
        control.set_custom_color(InterfaceColors::light_blue_alpha(), true);

        let mut text = String::new();
        let mut line_count = 0;
        if let Some(simple) = self.base.sender_object.get() {
            let pilot = WString::new();
            if ObjectNames::get_pilot_name(Some(&simple), &pilot) != 0 {
                text += &pilot.required_text();
                line_count += 1;
            }
            let common: Rc<dyn GameObject> = simple.clone();
            if let Some(ship) = common.downcast::<Ship>() {
                let group = ship.get_group_name();
                if group != StringId::None {
                    let mut buffer = String::new();
                    Self::load_text(group, &mut buffer);
                    if line_count > 0 {
                        text += "\n";
                    }
                    text += &buffer;
                    line_count += 1;
                }
            }
            if line_count == 0 {
                let ids = ObjectNames::get_name_resource_id(Some(&simple));
                if ids != StringId::None {
                    let mut buffer = String::new();
                    Self::load_text(ids, &mut buffer);
                    text += &buffer;
                    line_count += 1;
                }
            }
        }
        if self.message_name_ids.get() != StringId::None && line_count < 2 {
            if line_count > 0 {
                text += "\n";
            }
            let mut buffer = String::new();
            Self::load_text(self.message_name_ids.get(), &mut buffer);
            text += &buffer;
            line_count += 1;
        }
        if line_count > 0 {
            control.set_text(Some(&text));
        }
    }
    pub fn update_message(&self, delta: f32) -> bool {
        self.update_voice(delta);

        let mut active = self.view.is_open();
        if !self.sender_lost() {
            active = true;
        } else if !active {
            if self.silence_left.get() > 0.0 {
                self.silence_left.set(self.silence_left.get() - delta);
            }
            active = self.silence_left.get() > 0.0;
        }

        if self.speaking.get() {
            if !active {
                self.speaking.set(false);
                if GameMode::is_single_player() {
                    ClientMain::server().comm_complete(
                        self.sender.get(),
                        self.receiver.get(),
                        self.last_line.get(),
                        CommResult::Said,
                    );
                }
            }
        } else if active {
            self.speaking.set(true);
        }
        !active
    }
    pub fn update(&self, delta: f32, camera: &Rc<dyn EngineCamera>) {
        if !self.view.shown.get() {
            return;
        }
        self.view.finish();
        self.view.layout(&WindowManager::camera());
        let (top_left, bottom_right) = {
            let corners = self.view.corners.borrow();
            (corners[0].translation, corners[3].translation)
        };
        camera.set_pane(Hud::get_screen_rect(top_left, bottom_right));
        if !self.view.shown.get() {
            return;
        }

        let head = self.head.borrow().clone();
        if let Some(head) = head {
            head.advance(delta);
        }
        if self.sender_lost() {
            self.close_view();
        }
    }
    pub fn cut_off(&self) {
        self.close_view();
        if GameMode::is_single_player() {
            ClientMain::server().comm_complete(
                self.sender.get(),
                self.receiver.get(),
                self.last_line.get(),
                CommResult::CutOff,
            );
        }
        self.stop();
    }
    pub fn draw_frame(&self) {
        OpenGl::disable(GlCapability::Texture2D);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::disable(GlCapability::Fog);
        let window_camera: Rc<dyn IRenderCamera> = WindowManager::camera();
        OpenGl::set_viewport_to_camera(Some(&window_camera));
        OpenGl::set_camera(Some(&window_camera));
        EngineLightBase::disable_all();
        RenderHost::pipeline().borrow_mut().states().ambient = 0xFFFFFFFF;
        RenderHost::pipeline().borrow_mut().states().cull_mode = CullMode::None;
        let world = Transform::from_translation(Vector::new(0.0, 0.0, 0.0));
        OpenGl::world_transform(None, world);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::Texture2D);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::One, BlendFactor::Zero);
        OpenGl::begin(PrimitiveMode::Lines);
        let color = InterfaceColors::light_blue_alpha();
        OpenGl::color4ubv(&[color.r, color.g, color.b, color.a]);
        let top_left = self.view.window_position.get() + Vector::new(-0.105, 0.105, 0.0);
        let mut top_right = top_left;
        top_right.x += Self::FRAME_SIZE;
        let mut bottom_left = top_left;
        bottom_left.y -= Self::FRAME_SIZE;
        let mut bottom_right = top_left;
        bottom_right.x += Self::FRAME_SIZE;
        bottom_right.y -= Self::FRAME_SIZE;
        OpenGl::vertex3fv(top_left);
        OpenGl::vertex3fv(top_right);
        OpenGl::vertex3fv(top_right);
        OpenGl::vertex3fv(bottom_right);
        OpenGl::vertex3fv(bottom_right);
        OpenGl::vertex3fv(bottom_left);
        OpenGl::vertex3fv(bottom_left);
        OpenGl::vertex3fv(top_left);
        OpenGl::end();
    }
    pub fn draw_head(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        light: Option<&Rc<dyn EngineLight>>,
        texture: &PipelineTexture,
    ) {
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::disable(GlCapability::Blend);
        OpenGl::set_camera(Some(camera));
        OpenGl::set_viewport_to_camera(Some(camera));
        OpenGl::disable(GlCapability::Blend);
        OpenGl::bind_texture(texture.clone());
        OpenGl::color3ub(0x80, 0x80, 0xC8);
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::tex_coord2f(0.0, 0.0);
        OpenGl::vertex3f(-3.0, 3.0, Self::BACKDROP_DEPTH);
        OpenGl::tex_coord2f(Self::BACKDROP_U, 0.0);
        OpenGl::vertex3f(3.0, 3.0, Self::BACKDROP_DEPTH);
        OpenGl::tex_coord2f(Self::BACKDROP_U, Self::BACKDROP_V);
        OpenGl::vertex3f(3.0, -3.0, Self::BACKDROP_DEPTH);
        OpenGl::tex_coord2f(0.0, Self::BACKDROP_V);
        OpenGl::vertex3f(-3.0, -3.0, Self::BACKDROP_DEPTH);
        OpenGl::end();

        EngineLightBase::set_ambient(Rgb {
            r: 20,
            g: 20,
            b: 20,
        });
        EngineLightBase::update_all(&mut [light.cloned()], 1, Some(camera), None);
        if !ClientConfig::is_option_on(ConfigOption::Lighting) {
            EngineLightBase::set_ambient(Rgb {
                r: 255,
                g: 255,
                b: 255,
            });
        }
        OpenGl::enable(GlCapability::CullFace);
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::depth_function(CompareFunction::LessEqual);
        OpenGl::depth_mask(true);
        let head = self.head.borrow().clone();
        let deformable = head.and_then(|head| head.deformable.borrow().clone());
        if let Some(deformable) = deformable {
            deformable.deform(&[0; 5], 0.0);
            deformable.render(&**camera, None);
            RenderHost::batcher().flush(true);
        }
        EngineLightBase::disable_all();
    }
}

impl CommVoice for CommSpeaker {
    fn comm_voice_base(&self) -> &CommVoiceBase {
        &self.base
    }
    fn comm_voice_rc(&self) -> Rc<dyn CommVoice> {
        self.rc()
    }
    fn delete(&self) {
        self.release();
        self.view.delete();
        comm_voice_delete(self);
    }
}
