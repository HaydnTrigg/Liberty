use crate::ClientMain;
use crate::bases::BaseCameraImpl;
use crate::bases::BaseSupport;
use crate::bases::CharacterBindings;
use crate::bases::CharacterScripts;
use crate::bases::HotspotMouse;
use crate::bases::LocationController;
use crate::bases::PropObject;
use crate::bases::RoomCamera;
use crate::bases::RoomObject;
use crate::bases::ScriptBinding;
use crate::bases::ScriptSequenceController;
use crate::bases::SequenceObject;
use crate::bases::SequenceScript;
use crate::bases::SupportObject;
use crate::bases::ThornScript;
use crate::bases::ThornScriptStart;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ScreenFade;
use crate::common::Sound;
use crate::interface::Window3D;
use crate::interface::WindowManager;
use crate::screens::KnowledgeMap;
use crate::screens::NeuroNetNavMap;
use crate::screens::NeuroNetOfferDialog;
use crate::screens::OfferAnswer;
use crate::screens::OfferDialogMode;
use crate::screens::Player;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::BehaviorOfferKind;
use liberty_game::common::Csys;
use liberty_game::common::FormattedText;
use liberty_game::common::GameConstants;
use liberty_game::common::LoadingProgress;
use liberty_game::common::OfferResponseType;
use liberty_game::common::RoomId;
use liberty_game::common::SequenceScriptType;
use liberty_game::common::ThornScripts;
use liberty_game::common::VisitState;
use liberty_game::server::SessionSettings;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_rendering::characters::DeformableObject;
use liberty_thorn::ThornPlayer;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub type SequenceDoneCallback = Rc<dyn Fn(bool)>;

thread_local! {
    static SCRIPT_SEQUENCE_SKIP_TRANSITION_SCRIPTS: Cell<bool> = Cell::new(Default::default());
}

pub struct ScriptSequence {
    pub this: Weak<Self>,
    pub binding_method: Cell<ScriptBinding>,
    pub looping: Cell<bool>,
    pub keep_script: Cell<bool>,
    pub uses_letterbox: Cell<bool>,
    pub fade_out: Cell<bool>,
    pub place_entities: Cell<bool>,
    pub restore_camera: Cell<bool>,
    pub fade_ambience: Cell<bool>,
    pub fade_music: Cell<bool>,
    pub fixed_fade: bool,
    pub sequence_volume: Cell<bool>,
    pub restore_player: Cell<bool>,
    pub freeze_time: Cell<bool>,
    pub camera_priority: Cell<i32>,
    pub room_props: Cell<bool>,
    pub skippable: Cell<bool>,
    pub transition: Cell<bool>,
    pub callback: RefCell<Option<SequenceDoneCallback>>,
    pub rtc: Cell<u32>,
    pub location: Cell<RoomId>,
    pub ended: Cell<bool>,
    pub started: Cell<bool>,
    pub skipping: Cell<bool>,
    pub referable: bool,
    pub player_bound: Cell<bool>,
    pub player_csys: Rc<Csys>,
    pub player_floor_height: Cell<f32>,
    pub deformable: RefCell<Option<Rc<DeformableObject>>>,
    pub player_character: RefCell<Option<Rc<dyn SupportObject>>>,
    pub camera_csys: Rc<Csys>,
    pub camera_fov: Cell<f32>,
    pub camera_near_plane: Cell<f32>,
    pub camera_far_plane: Cell<f32>,
    pub plays_ambient: Cell<bool>,
    pub plays_music: Cell<bool>,
    pub room: Rc<RoomObject>,
    pub scripts: RefCell<Vec<Rc<SequenceScript>>>,
    pub capacity: i32,
    pub count: Cell<i32>,
    pub current: Cell<i32>,
    pub running: Cell<bool>,
    pub offer_kind: Cell<BehaviorOfferKind>,
    pub mission: Cell<u32>,
    pub response_type: Cell<OfferResponseType>,
    pub offer_text: Rc<FormattedText>,
    pub offer_information: Rc<FormattedText>,
    pub offer_open: Cell<bool>,
    pub offer_dialog_answered: Cell<bool>,
    pub offer_accepted: Cell<bool>,
    pub offer_dialog: RefCell<Option<Rc<NeuroNetOfferDialog>>>,
    pub information_open: Cell<bool>,
    pub information_dialog_closed: Cell<bool>,
    pub information_dialog: RefCell<Option<Rc<NeuroNetOfferDialog>>>,
    pub bindings: Rc<CharacterBindings>,
    pub name: RefCell<Option<String>>,
    pub characters: RefCell<Vec<Rc<SequenceObject>>>,
    pub objects: RefCell<Vec<Rc<SequenceObject>>>,
}

impl ScriptSequence {
    const NEXT_INDEX_ACCEPTED: [SequenceScriptType; 3] = [
        SequenceScriptType::Next,
        SequenceScriptType::Accepted,
        SequenceScriptType::Information,
    ];
    const NEXT_INDEX_DECLINED: [SequenceScriptType; 2] =
        [SequenceScriptType::Next, SequenceScriptType::Declined];
    const NEXT_INDEX_GROUP: [SequenceScriptType; 2] =
        [SequenceScriptType::Next, SequenceScriptType::Group];
    pub const FIXED_FADE_LEVEL: f32 = -20.0;
    pub const FIXED_FADE_TIME: f32 = 2.5;
    pub const VIEW_DUCKING: f32 = 1.0e10;
    pub fn skip_transition_scripts() -> bool {
        SCRIPT_SEQUENCE_SKIP_TRANSITION_SCRIPTS.with(Cell::get)
    }
    pub fn set_skip_transition_scripts(value: bool) {
        SCRIPT_SEQUENCE_SKIP_TRANSITION_SCRIPTS.with(|cell| cell.set(value));
    }
    pub fn new(room: Rc<RoomObject>, referable: bool) -> Rc<Self> {
        let player_csys = Csys::new();
        player_csys.set_identity();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            binding_method: Cell::new(ScriptBinding::None),
            looping: Cell::new(false),
            keep_script: Cell::new(false),
            uses_letterbox: Cell::new(true),
            fade_out: Cell::new(false),
            place_entities: Cell::new(true),
            restore_camera: Cell::new(true),
            fade_ambience: Cell::new(false),
            fade_music: Cell::new(false),
            fixed_fade: false,
            sequence_volume: Cell::new(false),
            restore_player: Cell::new(true),
            freeze_time: Cell::new(true),
            camera_priority: Cell::new(0),
            room_props: Cell::new(false),
            skippable: Cell::new(true),
            transition: Cell::new(false),
            callback: RefCell::new(None),
            rtc: Cell::new(0),
            location: Cell::new(RoomId::none()),
            ended: Cell::new(true),
            started: Cell::new(false),
            skipping: Cell::new(false),
            referable,
            player_bound: Cell::new(false),
            player_csys,
            player_floor_height: Cell::new(0.0),
            deformable: RefCell::new(None),
            player_character: RefCell::new(None),
            camera_csys: Csys::new(),
            camera_fov: Cell::new(0.0),
            camera_near_plane: Cell::new(0.0),
            camera_far_plane: Cell::new(0.0),
            plays_ambient: Cell::new(false),
            plays_music: Cell::new(false),
            room,
            scripts: RefCell::new(
                (0..ScriptSequenceController::MAX_SEQUENCE_SCRIPTS)
                    .map(|_| SequenceScript::new())
                    .collect(),
            ),
            capacity: ScriptSequenceController::MAX_SEQUENCE_SCRIPTS,
            count: Cell::new(0),
            current: Cell::new(-1),
            running: Cell::new(false),
            offer_kind: Cell::new(BehaviorOfferKind::Blowoff),
            mission: Cell::new(0),
            response_type: Cell::new(OfferResponseType::None),
            offer_text: FormattedText::new(),
            offer_information: FormattedText::new(),
            offer_open: Cell::new(false),
            offer_dialog_answered: Cell::new(false),
            offer_accepted: Cell::new(false),
            offer_dialog: RefCell::new(None),
            information_open: Cell::new(false),
            information_dialog_closed: Cell::new(false),
            information_dialog: RefCell::new(None),
            bindings: CharacterBindings::new(),
            name: RefCell::new(None),
            characters: RefCell::new(Vec::new()),
            objects: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add_script(&self, name: Option<&str>, r#type: SequenceScriptType) {
        let csys = Csys::new();
        csys.set_identity();
        self.add_script_csys_engine(name.map(str::to_string), r#type, &csys, None);
    }
    pub fn player_character(&self) -> Rc<dyn SupportObject> {
        self.player_character
            .borrow()
            .clone()
            .expect("No script has bound the player.")
    }
    pub fn set_player_character(&self, value: Option<Rc<dyn SupportObject>>) {
        *self.player_character.borrow_mut() = value;
    }
    pub fn script_at(&self, index: i32) -> Rc<SequenceScript> {
        self.scripts.borrow()[index as usize].clone()
    }
    pub fn current_script(&self) -> Option<Rc<ThornScript>> {
        self.script_at(self.current.get()).script.borrow().clone()
    }
    fn create_offer_dialog(name: &str) -> Rc<NeuroNetOfferDialog> {
        let window: Rc<dyn Any> = WindowManager::create_window(
            Some(name.to_string()),
            Some("NN_OfferDialog".to_string()),
            None,
            None,
        )
        .expect("The offer dialog cannot be created.");
        window
            .downcast::<NeuroNetOfferDialog>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."))
    }
    pub fn set_transition_scripts(value: f32) {
        Self::set_skip_transition_scripts(value.partial_cmp(&0.5).is_none_or(Ordering::is_lt));
    }
    pub fn transition_scripts_skipped() -> bool {
        Self::skip_transition_scripts()
    }
    pub fn show_letterbox(shown: bool) {
        Letterbox::set(if shown { 1.0 } else { 0.0 }, 3.0);
        Mouse::set_is_enabled(!shown);
    }
    fn on_offer_answered(&self, result: OfferAnswer) {
        let group_mission = SessionSettings::current().max_players > 1
            && self.offer_kind.get() == BehaviorOfferKind::Mission;

        if result == OfferAnswer::Accepted {
            if !self.offer_dialog_answered.get() {
                self.offer_dialog_answered.set(true);
                self.offer_accepted.set(true);
                if !group_mission || Player::group_mission_offer() == 0 {
                    if group_mission {
                        Player::with_group_mission_sequence(|sequence| {
                            *sequence.borrow_mut() = Some(self.rc())
                        });
                    }
                    ClientMain::server().mission_response(
                        self.mission.get(),
                        self.response_type.get(),
                        self.offer_accepted.get(),
                        Player::client_id(),
                    );
                }
            }
            if !group_mission || Player::group_mission_offer() != 0 {
                self.close_offer_dialog();
            }
        } else if result == OfferAnswer::Declined {
            if !self.offer_dialog_answered.get() {
                self.offer_dialog_answered.set(true);
                self.offer_accepted.set(false);
                ClientMain::server().mission_response(
                    self.mission.get(),
                    self.response_type.get(),
                    false,
                    Player::client_id(),
                );
            }
            self.close_offer_dialog();
        }
    }
    fn on_information_closed(&self, _result: OfferAnswer) {
        self.information_dialog_closed.set(true);
        if self.information_open.get() {
            let dialog = self.information_dialog.borrow().clone();
            if let Some(dialog) = dialog {
                dialog.delete();
            }
            *self.information_dialog.borrow_mut() = None;
            if self.uses_letterbox.get() {
                Self::show_letterbox(true);
            }
            self.script_at(self.current.get())
                .required_script()
                .finish();
            self.information_open.set(false);
        }
    }
    pub fn next_script(sequence: &Rc<ScriptSequence>) -> bool {
        sequence.script_at(sequence.current.get()).stop();
        sequence.current.set(sequence.next_index());
        if sequence.current.get() >= sequence.count.get() {
            sequence.current.set(-1);
            return true;
        }
        false
    }
    pub fn delete(&self) {
        if !self.ended.get() {
            self.end(true);
        }

        let scripts = self.scripts.borrow().clone();
        for script in scripts.iter().rev() {
            script.delete();
        }
        self.scripts.borrow_mut().clear();

        let dialog = self.offer_dialog.borrow().clone();
        if let Some(dialog) = dialog {
            dialog.delete();
        }
        *self.offer_dialog.borrow_mut() = None;
        *self.name.borrow_mut() = None;

        self.release_objects();
        let characters = self.characters.borrow().clone();
        for character in characters {
            character.object.delete();
        }
        self.characters.borrow_mut().clear();
    }
    pub fn set_name(&self, name: Option<String>) {
        *self.name.borrow_mut() = name;
    }
    pub fn add_script_csys_engine(
        &self,
        name: Option<String>,
        r#type: SequenceScriptType,
        csys: &Rc<Csys>,
        engine: Option<&Rc<ThornPlayer>>,
    ) {
        if self.count.get() == self.capacity {
            Log::error(&format!(
                "Too many scripts in a sequence, {} skipped",
                name.unwrap_or_default()
            ));
            return;
        }
        let script = self.script_at(self.count.get());
        *script.name.borrow_mut() = name.clone();
        script.r#type.set(r#type);
        script.scene_frame.copy_from(csys);
        let engine = engine
            .cloned()
            .or_else(|| ThornScripts::load(name.as_deref()));
        *script.engine.borrow_mut() = engine;
        BaseSupport::set_script_duration(script.required_engine().duration());
        self.count.set(self.count.get() + 1);
    }
    pub fn set_offer(
        &self,
        kind: BehaviorOfferKind,
        mission: u32,
        response: OfferResponseType,
        text: &Rc<FormattedText>,
        information_text: &Rc<FormattedText>,
    ) {
        self.offer_kind.set(kind);
        self.mission.set(mission);
        self.response_type.set(response);
        self.offer_text.copy_from(text);
        self.offer_information.copy_from(information_text);
    }
    pub fn start(&self) {
        LoadingProgress::refresh();
        self.started.set(true);
        self.begin();
        self.start_script(0);
        self.running.set(true);
    }
    pub fn start_script(&self, index: i32) {
        LoadingProgress::refresh();
        self.current.set(index);
        let entry = self.script_at(index);
        entry.load(&self.room, &self.rc());
        let script = entry.required_script();
        script.set_bindings(Some(self.bindings.clone()));

        let mut last = self.fade_out.get();
        if self.location.get() != RoomId::none() && self.next_index() >= self.count.get() {
            last = true;
        }

        let engine = entry.engine.borrow().clone();
        let entry_name = entry.name.borrow().clone();
        let name = self.name.borrow().clone();
        script.start(
            engine,
            entry_name,
            ThornScriptStart {
                binding_method: self.binding_method.get(),
                looping: self.looping.get(),
                keep_script: self.keep_script.get(),
                place_entities: self.place_entities.get(),
                camera_priority: self.camera_priority.get(),
                fade_out: last,
                trigger: name,
                room_props: self.room_props.get(),
                sequence_volume: self.sequence_volume.get(),
            },
        );

        if self.transition.get()
            && Self::skip_transition_scripts()
            && self.started.get()
            && self.skippable.get()
        {
            self.skipping.set(true);
        }

        if self.freeze_time.get() {
            BaseSupport::freeze_time();
        }

        if !self.player_bound.get() && script.player_bound.get() {
            self.player_bound.set(true);
            self.player_csys.copy_from(&script.player_csys);
            self.player_floor_height
                .set(script.player_floor_height.get());
            *self.deformable.borrow_mut() = script.deformable.borrow().clone();
            self.set_player_character(script.player.borrow().clone());
        }

        if entry.r#type.get() == SequenceScriptType::Offer {
            let mut accept = false;
            let mut decline = false;
            for script_index in self.current.get() + 1..self.count.get() {
                match self.script_at(script_index).r#type.get() {
                    SequenceScriptType::Accepted | SequenceScriptType::Information => accept = true,
                    SequenceScriptType::Declined => decline = true,
                    SequenceScriptType::Group => {}
                    _ => break,
                }
            }
            if !accept && !decline {
                decline = true;
            }

            if !self.offer_open.get() {
                self.open_offer(decline);
                if self.uses_letterbox.get() {
                    Self::show_letterbox(false);
                }
                self.offer_open.set(true);
                self.offer_dialog_answered.set(false);
                self.offer_accepted.set(false);
            }
        }

        if entry.r#type.get() == SequenceScriptType::Information && !self.information_open.get() {
            let mut visit_state = VisitState::default();
            let mut id = 0;
            if KnowledgeMap::find_object(&self.offer_information, &mut id, &mut visit_state) {
                NeuroNetNavMap::set_pending_system_nickname_id_is_zone(
                    id,
                    visit_state.contains(VisitState::Zone),
                );
            }
            let dialog = Self::create_offer_dialog("ScriptSequence_InfoDialog");
            *self.information_dialog.borrow_mut() = Some(dialog.clone());
            let this = self.this.clone();
            dialog.open(
                OfferDialogMode::Information,
                &self.offer_information,
                true,
                Some(Rc::new(move |result| {
                    if let Some(this) = this.upgrade() {
                        this.on_information_closed(result);
                    }
                })),
            );
            if self.uses_letterbox.get() {
                Self::show_letterbox(false);
            }
            self.information_open.set(true);
            self.information_dialog_closed.set(false);
        }
    }
    pub fn begin(&self) {
        LoadingProgress::refresh();

        let camera = self.room.required_camera();
        self.camera_csys.set_transform(camera.get_transform());
        self.camera_fov.set(camera.get_fovx());
        self.camera_near_plane.set(camera.get_znear());
        self.camera_far_plane.set(camera.get_zfar());

        self.plays_ambient.set(false);
        self.plays_music.set(false);
        for script_index in 0..self.count.get() {
            let engine = self.script_at(script_index).engine.borrow().clone();
            ThornScript::request_motion_scripts(engine.as_ref(), true);
            let (ambient, music) = ThornScript::find_background_sounds(engine.as_ref());
            if ambient {
                self.plays_ambient.set(true);
            }
            if music {
                self.plays_music.set(true);
            }
        }

        LoadingProgress::refresh();
        CharacterScripts::get().load_requested_scripts();

        if self.fade_ambience.get() && !self.plays_ambient.get() {
            if self.fixed_fade {
                Sound::fade_ambience(Self::FIXED_FADE_LEVEL, Self::FIXED_FADE_TIME);
                ScriptSequenceController::instance()
                    .set_fade(Self::FIXED_FADE_LEVEL, Self::FIXED_FADE_TIME);
            } else {
                Sound::fade_ambience(Self::VIEW_DUCKING, Self::VIEW_DUCKING);
                let (level, _, _) = Sound::get_ducking_defaults();
                ScriptSequenceController::instance().fade_volume(level, -1.0);
            }
        }

        if self.fade_music.get() && !self.plays_music.get() {
            if self.fixed_fade {
                Sound::fade_music(Self::FIXED_FADE_LEVEL, Self::FIXED_FADE_TIME);
            } else {
                Sound::fade_music(Self::VIEW_DUCKING, Self::VIEW_DUCKING);
            }
        }

        if self.uses_letterbox.get() {
            Letterbox::set(1.0, 3.0);
            HotspotMouse::suspend();
            Mouse::set_is_enabled(false);
        }
        self.ended.set(false);
    }
    pub fn end(&self, aborted: bool) {
        if self.ended.get() {
            return;
        }

        LoadingProgress::refresh();

        let mut leaving = false;
        let location = self.location.get();
        if location != RoomId::none() {
            if location != GameConstants::spaceflight_location_id() {
                let controller = LocationController::instance();
                if controller.is_room_loaded(location) {
                    controller.play_room_sounds(location);
                    controller.go_to_location_later(location, 0.0, false);
                } else {
                    controller.go_to_location_later(location, 0.0, true);
                }
            } else {
                BaseSupport::end_in_spaceflight();
            }
            ScreenFade::set_alpha_f32(1.0);
            BaseSupport::freeze_time();
            leaving = true;
        }

        if self.restore_player.get() && !leaving && self.player_bound.get() {
            let deformable = self.deformable.borrow().clone();
            if let Some(deformable) = deformable {
                deformable.set_position(self.player_csys.position.get());
                deformable.set_orientation(self.player_csys.orientation.get());
            }
            self.player_character()
                .set_floor_height(self.player_floor_height.get());
        }

        if self.uses_letterbox.get() && !leaving {
            Letterbox::set(0.0, 3.0);
            HotspotMouse::resume();
            Mouse::set_is_enabled(true);
            self.room.on_sequence_ended();
        }

        if self.fade_ambience.get() && !leaving {
            if self.fixed_fade {
                Sound::fade_ambience(0.0, Self::FIXED_FADE_TIME);
                ScriptSequenceController::instance().set_fade(0.0, Self::FIXED_FADE_TIME);
            } else {
                Sound::fade_ambience(0.0, Self::VIEW_DUCKING);
                ScriptSequenceController::instance().fade_volume(0.0, -1.0);
            }
        }
        if self.fade_music.get() && !leaving {
            Sound::fade_music(
                0.0,
                if self.fixed_fade {
                    Self::FIXED_FADE_TIME
                } else {
                    Self::VIEW_DUCKING
                },
            );
        }

        if self.restore_camera.get() && !leaving {
            RoomCamera::set_transform(
                &self.room.required_camera(),
                self.camera_csys.get_transform(),
            );
            RoomCamera::set_fov(&self.room.required_camera(), self.camera_fov.get());
            RoomCamera::set_z_near(&self.room.required_camera(), self.camera_near_plane.get());
            RoomCamera::set_z_far(&self.room.required_camera(), self.camera_far_plane.get());
        }

        for script_index in 0..self.count.get() {
            let engine = self.script_at(script_index).engine.borrow().clone();
            ThornScript::request_motion_scripts(engine.as_ref(), false);
        }

        self.ended.set(true);
        if self.rtc.get() != 0 {
            ClientMain::server().rtc_done(self.rtc.get());
        }
        let callback = self.callback.borrow().clone();
        if let Some(callback) = callback {
            callback(aborted);
        }
    }
    pub fn close_offer_dialog(&self) {
        if !self.offer_open.get() {
            return;
        }

        let dialog = self.offer_dialog.borrow().clone();
        if let Some(dialog) = dialog {
            dialog.delete();
        }
        *self.offer_dialog.borrow_mut() = None;
        if self.uses_letterbox.get() {
            Self::show_letterbox(true);
        }
        self.script_at(self.current.get())
            .required_script()
            .finish();
        self.offer_open.set(false);
    }
    pub fn close_offer(&self) {
        Player::with_group_mission_sequence(|sequence| sequence.replace(None));
        self.close_offer_dialog();
    }
    pub fn open_offer(&self, decline: bool) {
        let dialog = Self::create_offer_dialog("ScriptSequence_OfferDialog");
        *self.offer_dialog.borrow_mut() = Some(dialog.clone());

        let text = FormattedText::new();
        let mut mode = OfferDialogMode::Mission;
        match self.offer_kind.get() {
            BehaviorOfferKind::Bribe => {
                mode = OfferDialogMode::Bribe;
                text.copy_from(&self.offer_text);
            }
            BehaviorOfferKind::Rumor => {
                mode = OfferDialogMode::Rumor;
                text.copy_from(&self.offer_information);
            }
            BehaviorOfferKind::Mission => text.copy_from(&self.offer_text),
            BehaviorOfferKind::Information => {
                mode = OfferDialogMode::InformationOffer;
                text.copy_from(&self.offer_text);
            }
            _ => {
                text.copy_from(&self.offer_text);
                Log::warning(&format!(
                    "Invalid offer type {}",
                    self.offer_kind.get() as i32
                ));
            }
        }

        let this = self.this.clone();
        dialog.open(
            mode,
            &text,
            !decline,
            Some(Rc::new(move |result| {
                if let Some(this) = this.upgrade() {
                    this.on_offer_answered(result);
                }
            })),
        );
    }
    pub fn add_object(&self, prop: Rc<dyn SupportObject>, name: Option<&str>) {
        self.objects
            .borrow_mut()
            .push(SequenceObject::new(prop, name.unwrap_or("").to_string()));
    }
    pub fn release_objects(&self) {
        let objects = self.objects.borrow().clone();
        for entry in objects {
            entry.object.delete();
        }
        self.objects.borrow_mut().clear();
    }
    pub fn set_object_connected(&self, instance: Option<&Rc<EngineInstance>>, connected: bool) {
        let objects = self.objects.borrow().clone();
        for entry in objects {
            let same = match (entry.object.get_instance(), instance) {
                (Some(own), Some(instance)) => Rc::ptr_eq(&own, instance),
                (None, None) => true,
                _ => false,
            };
            if same {
                let prop: Rc<dyn Any> = entry.object.clone();
                prop.downcast::<PropObject>()
                    .unwrap_or_else(|_| panic!("Specified cast is not valid."))
                    .connected
                    .set(connected);
                return;
            }
        }
    }
    pub fn add_character(&self, character: Rc<dyn SupportObject>, name: Option<&str>) {
        self.characters.borrow_mut().push(SequenceObject::new(
            character,
            name.unwrap_or("").to_string(),
        ));
    }
    pub fn find_character(&self, name: Option<&str>) -> Option<Rc<dyn SupportObject>> {
        let name = name?;
        self.characters
            .borrow()
            .iter()
            .find(|entry| eq_ignore_case(&entry.name, name))
            .map(|entry| entry.object.clone())
    }
    pub fn find_next(&self, types: &[SequenceScriptType], count: i32) -> i32 {
        let remaining = self.count.get() - self.current.get() - 1;
        for offset in 1..=remaining {
            if types[..count as usize]
                .contains(&self.script_at(self.current.get() + offset).r#type.get())
            {
                return offset;
            }
        }
        remaining + 1
    }
    pub fn next_index(&self) -> i32 {
        let step = match self.script_at(self.current.get()).r#type.get() {
            SequenceScriptType::Next => 1,
            SequenceScriptType::Offer if self.offer_dialog_answered.get() => {
                if !self.offer_accepted.get() {
                    self.find_next(&Self::NEXT_INDEX_DECLINED, 2)
                } else if SessionSettings::current().max_players == 1
                    || self.offer_kind.get() != BehaviorOfferKind::Mission
                {
                    self.find_next(&Self::NEXT_INDEX_ACCEPTED, 3)
                } else if Player::group_mission_offer() != 0 {
                    if Player::group_mission_leader() != Player::client_id() {
                        self.find_next(&Self::NEXT_INDEX_GROUP, 2)
                    } else {
                        self.find_next(&Self::NEXT_INDEX_ACCEPTED, 3)
                    }
                } else {
                    0
                }
            }
            SequenceScriptType::Accepted => self.find_next(&Self::NEXT_INDEX_ACCEPTED, 3),
            SequenceScriptType::Declined => self.find_next(&Self::NEXT_INDEX_DECLINED, 2),
            SequenceScriptType::Information if self.information_dialog_closed.get() => {
                self.find_next(&Self::NEXT_INDEX_ACCEPTED, 3)
            }
            SequenceScriptType::Group => self.find_next(&Self::NEXT_INDEX_GROUP, 2),
            _ => 0,
        };
        self.current.get() + step
    }
    pub fn update(&self, milliseconds: i32) -> bool {
        if !self.started.get() {
            return false;
        }
        if !self.running.get() {
            return true;
        }

        let mut done = false;
        while self.skipping.get() && !done {
            let script = self.script_at(self.current.get()).required_script();
            script.finish();
            script.update(0);
            done = Self::next_script(&self.rc());
            if !done {
                let r#type = self.script_at(self.current.get()).r#type.get();
                if r#type == SequenceScriptType::Offer || r#type == SequenceScriptType::Information
                {
                    self.skipping.set(false);
                }
                self.start_script(self.current.get());
            }
        }

        if !done
            && self
                .script_at(self.current.get())
                .required_script()
                .update(milliseconds)
        {
            done = Self::next_script(&self.rc());
            if !done {
                self.start_script(self.current.get());
            }
        }

        if done {
            self.end(false);
            self.current.set(-1);
            self.running.set(false);
        }
        !self.running.get()
    }
    pub fn restart(&self) {
        self.script_at(self.current.get())
            .required_script()
            .restart();
        self.started.set(true);
    }
    pub fn advance(&self, fraction: f32) {
        if self.started.get() {
            self.script_at(self.current.get())
                .required_script()
                .advance(fraction);
        }
    }
}
