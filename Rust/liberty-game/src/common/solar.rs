use crate::common::ActivateResult;
use crate::common::AnimationDatabase;
use crate::common::Archetype;
use crate::common::ArchetypeClassType;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeEquippedObject;
use crate::common::ArchetypeRoot;
use crate::common::ArchetypeSolar;
use crate::common::ArchetypeTradeLaneEquip;
use crate::common::BaseId;
use crate::common::CacheString;
use crate::common::ContinualAnimHandle;
use crate::common::Costume;
use crate::common::CostumeDescriptions;
use crate::common::CostumePart;
use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::Equip;
use crate::common::EquippedObject;
use crate::common::EquippedObjectBase;
use crate::common::EquippedObjectCreateParameters;
use crate::common::EquippedObjectCreateParametersBase;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::ICommonObjectLink;
use crate::common::IWatchable;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::IniReaderExtensionsTrait;
use crate::common::JumpOutTimes;
use crate::common::Loadout;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::OrientationMatrices;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::ReputationVibe;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::SimpleObjectCreateParameters;
use crate::common::SimpleObjectCreateParametersBase;
use crate::common::SolarReputations;
use crate::common::SpaceObjectDatabase;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::TradeLaneEquip;
use crate::common::Universe;
use crate::common::UpdateLevel;
use crate::common::VisitState;
use crate::common::WatchableState;
use crate::common::equipment_archetype_as;
use crate::common::notifications::Notification;
use crate::common::notifications::SystemGateNotification;
use crate::server::SessionSettings;
use crate::server::SystemLifetime;
use glam::{Affine3, Mat3, Vec3};
use liberty_engine::scene::BoundingSphere;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_engine::scene::animation::AnimationTime;
use liberty_engine::scene::animation::{AnimationOptions, ScriptStart};
use liberty_files::ini::IniReader;
use liberty_physics::world::IPhysicsObjectUser;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SOLAR_OBJECT_FIELDS: Rc<IniFields<Rc<SolarCreateParameters>>> = Solar::initial_object_fields();
}

pub struct Solar {
    pub this: Weak<Self>,
    pub base: EquippedObjectBase,
    pub nickname: Cell<u32>,
    pub destructible: Cell<bool>,
    pub dynamic: Cell<bool>,
    pub atmosphere_range: Cell<f32>,
    pub jump_system: Cell<SystemId>,
    pub jump_destination_object: Cell<ObjectId>,
    pub activated: Cell<bool>,
    pub gate_animation: RefCell<ContinualAnimHandle>,
    pub current_gate_state: Cell<SolarGateState>,
    pub gate_timer: Cell<f32>,
    pub continual_animations: RefCell<Vec<ContinualAnimHandle>>,
    pub previous_ring: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
    pub tradelane_space_name: Cell<StringId>,
    pub visit_value: Cell<VisitState>,
    pub parent_nickname: Cell<IdString>,
    pub jump_effect: Cell<IdString>,
}

impl Solar {
    fn initial_object_fields() -> Rc<IniFields<Rc<SolarCreateParameters>>> {
        let fields: Rc<IniFields<Rc<SolarCreateParameters>>> = IniFields::new();
        {
            let mut map = fields.base.borrow_mut();
            map.insert(
                "nickname".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters
                            .nickname
                            .set(IdString::from(ini.value().as_str()));
                        parameters
                            .base
                            .base
                            .id
                            .set(ObjectId::new(parameters.nickname.get().id));
                    },
                ),
            );
            map.insert(
                "pos".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters.base.base.position.set(ini.get_vector())
                    },
                ),
            );
            map.insert(
                "rotate".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters
                            .base
                            .base
                            .orientation
                            .set(OrientationMatrices::from_euler_angles(ini.get_vector()))
                    },
                ),
            );
            map.insert(
                "spin".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters.base.base.angular_velocity.set(ini.get_vector())
                    },
                ),
            );
            map.insert(
                "visit".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters.visit.set(VisitState(ini.get_int(0) as u8))
                    },
                ),
            );
            map.insert(
                "jump_effect".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters
                            .jump_effect
                            .set(IdString::new_name(Some(&ini.value())))
                    },
                ),
            );
            map.insert(
                "parent".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters.parent.set(IdString::from(ini.value().as_str()))
                    },
                ),
            );
            map.insert(
                "goto".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters
                            .destination_system
                            .set(Universe::get_system_id(Some(&ini.get_string(0))));
                        if !parameters.destination_system.get().is_valid() {
                            Log::error(&format!(
                                "Jumpgate has invalid destination: {}",
                                ini.get_string(0)
                            ));
                        }
                        parameters
                            .destination_gate
                            .set(IdString::from(ini.get_string(1).as_str()));
                    },
                ),
            );
            map.insert(
                "base".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        let name = ini.value();
                        parameters
                            .base
                            .base_2
                            .set(Universe::get_base_id(Some(&name)));
                        if parameters.base.base_2.get() == BaseId::none() {
                            Log::error(&format!("Could not find base {} for solar object.", name));
                        }
                    },
                ),
            );
            map.insert(
                "dock_with".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        let name = ini.value();
                        parameters.dock_base.set(Universe::get_base_id(Some(&name)));
                        if parameters.dock_base.get() == BaseId::none() {
                            Log::error(&format!(
                                "Could not find docking target {} for solar object.",
                                name
                            ));
                        }
                    },
                ),
            );
            map.insert(
                "anim".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters
                            .continual_animations
                            .borrow_mut()
                            .push(CacheString::new_text(Some(&ini.value())))
                    },
                ),
            );
            map.insert(
                "prev_ring".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters
                            .previous_ring
                            .set(ObjectId::from_nickname(Some(&ini.value())))
                    },
                ),
            );
            map.insert(
                "next_ring".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters
                            .next_ring
                            .set(ObjectId::from_nickname(Some(&ini.value())))
                    },
                ),
            );
            map.insert(
                "tradelane_space_name".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters
                            .tradelane_space_name
                            .set(StringId(ini.get_int(0) as u32))
                    },
                ),
            );
            map.insert(
                "space_costume".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        let costumes = CostumeDescriptions::required();
                        if !ini.is_empty(0) && !ini.get_string(0).is_empty() {
                            let head = costumes
                                .find_bodypart_name(CostumePart::Head, Some(&ini.get_string(0)));
                            if let Some(head) = head {
                                parameters.base.costume.borrow_mut().head = head.get_name_crc();
                            } else {
                                Log::error(&format!(
                                    "space costume head {} does not exist",
                                    ini.get_string(0)
                                ));
                            }
                        }
                        if !ini.is_empty(1) && !ini.get_string(1).is_empty() {
                            let body = costumes
                                .find_bodypart_name(CostumePart::Body, Some(&ini.get_string(1)));
                            if let Some(body) = body {
                                parameters.base.costume.borrow_mut().body = body.get_name_crc();
                            } else {
                                Log::error(&format!(
                                    "space costume body {} does not exist",
                                    ini.get_string(1)
                                ));
                            }
                        }
                        let mut value_index = 2u32;
                        while !ini.is_empty(value_index)
                            && parameters.base.costume.borrow().accessory_count()
                                < Costume::MAX_ACCESSORIES
                        {
                            let found =
                                costumes.find_accessory_name(Some(&ini.get_string(value_index)));
                            if let Some(found) = found {
                                parameters
                                    .base
                                    .costume
                                    .borrow_mut()
                                    .add_accessory(found.get_name_crc());
                            } else {
                                Log::error(&format!(
                                    "space costume accessory {} does not exist",
                                    ini.get_string(value_index)
                                ));
                            }
                            value_index += 1;
                        }
                        if parameters.base.costume.borrow().body == 0 {
                            Log::error(&format!("space costume malformed {}", ini.value()));
                        }
                    },
                ),
            );
            map.insert(
                "voice".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        parameters
                            .base
                            .voice_id
                            .set(NicknameId::create(Some(&ini.value())))
                    },
                ),
            );
            map.insert(
                "comm_appr".into(),
                Rc::new(
                    |parameters: &Rc<SolarCreateParameters>, ini: &mut IniReader| {
                        let costumes = CostumeDescriptions::required();
                        let mut costume = parameters.base.costume.borrow().clone();
                        costumes.get_costume(Some(&ini.value()), &mut costume);
                        *parameters.base.costume.borrow_mut() = costume;
                    },
                ),
            );
        }
        fields
    }
    fn object_fields() -> Rc<IniFields<Rc<SolarCreateParameters>>> {
        SOLAR_OBJECT_FIELDS.with(Clone::clone)
    }
    pub const GATE_OPEN_TIME: f32 = 10.0;
    pub const GATE_CLOSE_DELAY: f32 = 5.0;
    pub fn new(object_class: GameObjectClass) -> Rc<Self> {
        Rc::new_cyclic(|this: &Weak<Solar>| {
            let owner: Weak<dyn EquippedObject> = this.clone();
            Self {
                this: this.clone(),
                base: EquippedObjectBase::new(object_class, owner),
                nickname: Cell::new(0),
                destructible: Cell::new(false),
                dynamic: Cell::new(false),
                atmosphere_range: Cell::new(0.0),
                jump_system: Cell::new(SystemId::default()),
                jump_destination_object: Cell::new(ObjectId::default()),
                activated: Cell::new(false),
                gate_animation: RefCell::new(ContinualAnimHandle::default()),
                current_gate_state: Cell::new(SolarGateState::Closed),
                gate_timer: Cell::new(0.0),
                continual_animations: RefCell::new(Vec::new()),
                previous_ring: Cell::new(ObjectId::default()),
                next_ring: Cell::new(ObjectId::default()),
                tradelane_space_name: Cell::new(StringId::default()),
                visit_value: Cell::new(VisitState::default()),
                parent_nickname: Cell::new(IdString::default()),
                jump_effect: Cell::new(IdString::default()),
            }
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_planetary(&self) -> bool {
        self.simple_object_base().r#type.get().is_planetary()
    }
    pub fn is_system_gate(&self) -> bool {
        let r#type = self.simple_object_base().r#type.get();
        r#type == ObjectType::None || r#type.is_gate()
    }
    pub fn is_waypoint(&self) -> bool {
        self.simple_object_base().r#type.get() == ObjectType::Waypoint
    }
    pub fn is_lane_ring(&self) -> bool {
        self.simple_object_base().r#type.get() == ObjectType::TradelaneRing
    }
    pub fn solar_archetype(&self) -> Rc<ArchetypeSolar> {
        let any: Rc<dyn Any> = self.get_archetype();
        any.downcast::<ArchetypeSolar>()
            .unwrap_or_else(|_| panic!("Unable to cast the archetype to Archetype.Solar."))
    }
    pub fn get_jump_effect(&self) -> IdString {
        if self.jump_effect.get().is_empty() {
            IdString::new_name(Some(JumpOutTimes::DEFAULT_EFFECT))
        } else {
            self.jump_effect.get()
        }
    }
    pub fn get_jump_out_time(&self) -> f32 {
        if self.get_object_type() == ObjectType::JumpHole {
            0.0
        } else {
            JumpOutTimes::get(self.get_jump_effect())
        }
    }
    pub fn get_destination_system(&self) -> SystemId {
        self.jump_system.get()
    }
    pub fn get_atmosphere_range(&self) -> f32 {
        self.atmosphere_range.get()
    }
    pub fn get_previous_trade_ring(&self) -> ObjectId {
        self.previous_ring.get()
    }
    pub fn get_next_trade_ring(&self) -> ObjectId {
        self.next_ring.get()
    }
    pub fn cast_game_object_2(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<Solar>> {
        object.and_then(|object| object.downcast::<Solar>())
    }
    pub fn cast_i_common_object_link_2(
        base: Option<&Rc<dyn ICommonObjectLink>>,
    ) -> Option<Rc<Solar>> {
        match base {
            Some(base) => Solar::cast_game_object_2(base.common_object().as_ref()),
            None => None,
        }
    }
    pub fn initialize_create_parameters_2(&self, parameters: &Rc<SolarCreateParameters>) {
        let equipped: Rc<dyn EquippedObjectCreateParameters> = parameters.clone();
        self.initialize_create_parameters(&equipped);
        self.nickname.set(parameters.nickname.get().id);
        self.destructible.set(parameters.destructible.get());
        self.dynamic.set(parameters.dynamic.get());
        if SessionSettings::current().system_lifetime == SystemLifetime::Persistent
            && !self.dynamic.get()
        {
            self.base.recovers.set(true);
        }
        self.jump_system.set(parameters.destination_system.get());
        self.jump_destination_object
            .set(ObjectId::new(parameters.destination_gate.get().id));
        self.previous_ring.set(parameters.previous_ring.get());
        self.next_ring.set(parameters.next_ring.get());
        self.tradelane_space_name
            .set(parameters.tradelane_space_name.get());
        self.atmosphere_range.set(parameters.atmosphere_range.get());
        self.visit_value.set(parameters.visit.get());
        self.parent_nickname.set(parameters.parent.get());
        self.jump_effect.set(parameters.jump_effect.get());
        if self.jump_system.get() != SystemId::none() {
            let animation = self.solar_archetype().open_animation.borrow().get_string();
            self.configure_system_gate(&animation);
        }
        self.base.base_2.set(parameters.base.base_2.get());
        self.base.dock_target.set(parameters.dock_base.get());
        let r#type = self.get_object_type();
        if r#type.is_dockable()
            && r#type != ObjectType::TradelaneRing
            && !parameters.dock_base.get().is_valid()
            && !self.get_destination_system().is_valid()
        {
            Log::error(&format!(
                "{} is dockable, but doesn't have a valid base or system to go to ",
                parameters.nickname.get().get_string()
            ));
        }
        if r#type == ObjectType::Sun || r#type == ObjectType::TradelaneRing {
            self.set_visit_value(VisitState::Seen);
        }
        self.initialize_docking_points(parameters.dock_base.get());
        let animations = parameters.continual_animations.borrow().clone();
        for animation in &animations {
            self.initialize_continual_animation(Some(&animation.get_string()));
        }
        self.update_zones();
    }
    pub fn get_atmosphere_immersion(&self, position: Vec3) -> f32 {
        let range = self.atmosphere_range.get();
        if range > 0.0 && (position - self.get_position()).length_squared() < range * range {
            return 1.0;
        }
        0.0
    }
    pub fn configure_system_gate(&self, animation: &str) {
        if animation.is_empty() {
            return;
        }
        let instance = self.engine_object_base().instance.borrow().clone();
        let script_set = self.get_archetype().get_script_set();
        let handle = script_set.and_then(|set| {
            set.borrow()
                .create_instance(instance.as_ref(), Some(animation), None)
        });
        let missing = handle.is_none();
        self.gate_animation.borrow_mut().handle = handle;
        if missing {
            Log::error(&format!(
                "failed to find animation ({}) in object ({})",
                animation,
                self.get_archetype()
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string()
            ));
        }
    }
    pub fn update_system_gate(&self, delta: f32) {
        match self.current_gate_state.get() {
            SolarGateState::Opening => self.gate_timer.set(self.gate_timer.get() + delta),
            SolarGateState::AboutToClose => self.gate_timer.set(self.gate_timer.get() - delta),
            _ => self.gate_timer.set(0.0),
        }
        let handle = self.gate_animation.borrow().handle.clone();
        if self.activated.get() {
            match self.current_gate_state.get() {
                SolarGateState::Closing | SolarGateState::Closed => {
                    self.notify_gate(SolarGateNotice::Opening);
                    self.current_gate_state.set(SolarGateState::Opening);
                    self.gate_timer.set(0.0);
                }
                SolarGateState::Opening => {
                    if self.gate_timer.get() > Solar::GATE_OPEN_TIME {
                        self.current_gate_state.set(SolarGateState::Open);
                        self.notify_gate(SolarGateNotice::Open);
                    } else if let Some(handle) = handle {
                        handle.start(ScriptStart::new(
                            AnimationOptions::default(),
                            AnimationTime::CURRENT,
                        ));
                        AnimationDatabase::add_script(Some(&handle));
                    }
                }
                SolarGateState::AboutToClose => {
                    self.current_gate_state.set(SolarGateState::Open);
                    self.notify_gate(SolarGateNotice::Open);
                }
                _ => {}
            }
        } else {
            match self.current_gate_state.get() {
                SolarGateState::Opening | SolarGateState::Open => {
                    self.current_gate_state.set(SolarGateState::AboutToClose);
                    self.gate_timer.set(Solar::GATE_CLOSE_DELAY);
                }
                SolarGateState::AboutToClose => {
                    if self.gate_timer.get() <= 0.0 {
                        if let Some(handle) = handle {
                            handle.start(ScriptStart::new(
                                AnimationOptions {
                                    backwards: true,
                                    ..Default::default()
                                },
                                AnimationTime::CURRENT,
                            ));
                            AnimationDatabase::add_script(Some(&handle));
                        }
                        self.notify_gate(SolarGateNotice::Closing);
                        self.current_gate_state.set(SolarGateState::Closing);
                    }
                }
                SolarGateState::Closing if handle.is_some_and(|handle| handle.is_done()) => {
                    self.current_gate_state.set(SolarGateState::Closed);
                    self.notify_gate(SolarGateNotice::Closed);
                }
                _ => {}
            }
        }
    }
    pub fn initialize_continual_animation(&self, name: Option<&str>) {
        let mut animation = ContinualAnimHandle::default();
        let instance = self.engine_object_base().instance.borrow().clone();
        let script_set = self.solar_archetype().get_script_set();
        animation.handle =
            script_set.and_then(|set| set.borrow().create_instance(instance.as_ref(), name, None));
        match animation.handle.clone() {
            None => Log::error(&format!(
                "failed to find animation ({}) in object ({})",
                name.unwrap_or(""),
                self.get_archetype()
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string()
            )),
            Some(handle) => {
                self.continual_animations.borrow_mut().insert(0, animation);
                handle.start(ScriptStart::new(
                    AnimationOptions {
                        r#loop: true,
                        ..Default::default()
                    },
                    AnimationTime::CURRENT,
                ));
                AnimationDatabase::add_script(Some(&handle));
            }
        }
    }
    pub fn read_object(
        ini: &mut IniReader,
        solar_archetype: &mut Option<Rc<ArchetypeSolar>>,
        parameters: &Rc<SolarCreateParameters>,
    ) {
        *solar_archetype = None;
        let mut loadout = IdString::default();
        let mut destructible_read = false;
        let mut atmosphere_read = false;
        while ini.read_value() {
            if ini.is_value("archetype") {
                let archetype_name = IdString::from(ini.value().as_str());
                *solar_archetype = Archetype::get_solar(Archetype::get_solar_id(archetype_name));
                let Some(archetype) = solar_archetype.clone() else {
                    Log::warning(&format!(
                        "Archetype \"{}\" not found while reading Solar object \"{}\"",
                        archetype_name.get_string(),
                        parameters.nickname.get().get_string()
                    ));
                    return;
                };
                let mut groups = parameters.base.collision_groups.borrow().clone();
                archetype.get_undamaged_collision_group_list(&mut groups);
                *parameters.base.collision_groups.borrow_mut() = groups;
            } else if ini.is_value("loadout") {
                loadout = IdString::from(ini.value().as_str());
            } else if ini.is_value("atmosphere_range") {
                parameters.atmosphere_range.set(ini.get_float(0));
                atmosphere_read = true;
            } else if ini.is_value("destructible") {
                destructible_read = true;
                parameters.destructible.set(ini.get_bool(0));
            } else {
                Solar::object_fields().read(ini, parameters);
            }
        }
        if atmosphere_read
            && let Some(archetype) = solar_archetype.as_ref()
            && archetype.solar_radius.get() > parameters.atmosphere_range.get()
        {
            Log::error(&format!(
                "Solar with Archetype({}) is larger than atmosphere {}f in INI File({})!",
                archetype.archetype_root_base().nickname.get().get_string(),
                FloatConversion::float_to_int(parameters.atmosphere_range.get()),
                ini.file_name()
            ));
        }
        let Some(archetype) = solar_archetype.clone() else {
            Log::error(&format!(
                "Solar with Nickname({}) missing archetype in INI File({})!",
                parameters.nickname.get().get_string(),
                ini.file_name()
            ));
            return;
        };
        if parameters.nickname.get().is_empty() {
            Log::error(&format!(
                "Solar with Archetype({}) missing nickname in INI File({})!",
                archetype.archetype_root_base().nickname.get().get_string(),
                ini.file_name()
            ));
            return;
        }
        parameters
            .base
            .vibe
            .set(SolarReputations::find(parameters.nickname.get()));
        if parameters.base.vibe.get() == -1 {
            Log::error(&format!(
                "Failed to read reputation information for solar({})!",
                parameters.nickname.get().get_string()
            ));
            return;
        }
        if loadout.is_empty() {
            loadout = archetype.loadout_id.get();
        }
        if !loadout.is_empty() && loadout.get_id() != 0 {
            let map = Loadout::get(loadout.get_id());
            if let Some(map) = map {
                parameters.base.equipment.copy_from(&map.equipment);
            } else {
                Log::error(&format!(
                    "{}: Unable to find [Loadout] {}.",
                    parameters.nickname.get().get_string(),
                    loadout.get_string()
                ));
            }
        }
        if !destructible_read {
            parameters.destructible.set(archetype.destructible.get());
        }
    }
    fn notify_gate(&self, notice: SolarGateNotice) {
        let notification: Rc<dyn Notification> = SystemGateNotification::new(notice);
        self.notify(&notification);
    }
    pub fn set_visit_value(&self, visit: VisitState) {
        self.visit_value.set(visit);
    }
    pub fn get_parent_nickname(&self) -> IdString {
        self.parent_nickname.get()
    }
}

impl EngineObject for Solar {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base.base.base.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        self.flush_animations();
        if self.is_waypoint() {
            ReputationVibe::free(self.get_vibe());
        }
        let mut animations = self.continual_animations.borrow().clone();
        for animation in animations.iter_mut() {
            animation.destruct();
        }
        *self.continual_animations.borrow_mut() = animations;
        let mut gate_animation = self.gate_animation.borrow().clone();
        gate_animation.destruct();
        *self.gate_animation.borrow_mut() = gate_animation;
        crate::common::equipped_object_destruct(self);
    }
}

impl GameObject for Solar {
    fn game_object_base(&self) -> &GameObjectBase {
        &self.base.base.base
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
    fn get_velocity(&self) -> Vec3 {
        Vec3::new(0.0, 0.0, 0.0)
    }
    fn get_angular_velocity(&self) -> Vec3 {
        if self.is_planetary() && self.game_object_base().physical.borrow().is_some() {
            let this: Rc<dyn GameObject> = self.rc();
            return self.get_orientation() * PhysicsSystem::get_local_angular_velocity(&this);
        }
        Vec3::new(0.0, 0.0, 0.0)
    }
    fn open(&self, root: Rc<dyn ArchetypeRoot>) {
        crate::common::simple_object_open(self, root)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> i32 {
        crate::common::equipped_object_update(self, delta, level);
        if self.is_system_gate() {
            self.update_system_gate(delta);
        }
        0
    }
    fn disable_controllers(&self) {
        crate::common::equipped_object_disable_controllers(self)
    }
    fn enable_controllers(&self) {
        crate::common::equipped_object_enable_controllers(self)
    }
    fn unmake_physical(&self) {
        crate::common::simple_object_unmake_physical(self)
    }
    fn get_physical_radius(&self, center: &mut Vec3) -> f32 {
        crate::common::simple_object_get_physical_radius(self, center)
    }
    fn get_mass(&self) -> f32 {
        self.get_archetype().archetype_root_base().mass.get()
    }
    fn beam_object(&self, position: Vec3, orientation: Mat3, wake: bool) {
        crate::common::simple_object_beam_object(self, position, orientation, wake)
    }
}

impl SimpleObject for Solar {
    fn simple_object_base(&self) -> &SimpleObjectBase {
        &self.base.base
    }
    fn simple_object_rc(&self) -> Rc<dyn SimpleObject> {
        self.rc()
    }
    fn is_targetable(&self) -> bool {
        crate::common::equipped_object_is_targetable(self)
    }
    fn initialize_physics(&self, _velocity: Vec3, angular_velocity: Vec3) {
        let parameters = PhysicsSystemCreateParameters::new();
        parameters
            .collision_group
            .set(PhysicsSystem::collision_group_of(
                self.simple_object_base().id.get(),
            ));
        if angular_velocity.length_squared() > 0.0 {
            parameters.unmovable.set(false);
            parameters.linear_damping.set(1.0e12);
            parameters.angular_damping.set(Vec3::default());
        } else {
            parameters.unmovable.set(true);
            parameters.linear_damping.set(1000000.0);
            parameters
                .angular_damping
                .set(Vec3::new(1000000.0, 1000000.0, 1000000.0));
        }
        parameters
            .mass
            .set(self.solar_archetype().archetype_root_base().mass.get());
        parameters.anim_technique.set(GameObjectBase::ANIM_GOLEM);
        parameters
            .system
            .set(self.required_object_database().required_system().get_id());
        let this: Rc<dyn GameObject> = self.rc();
        let file = self
            .solar_archetype()
            .archetype_root_base()
            .archetype_file
            .borrow()
            .value
            .clone();
        if eq_ignore_case(&path_extension(&file), ".sph") {
            let radius = self.solar_archetype().solar_radius.get();
            if radius > 0.0 {
                PhysicsSystem::make_physical_ball(this.clone(), radius, &parameters);
            }
        } else {
            PhysicsSystem::make_physical(this.clone(), &parameters);
        }
        if !parameters.unmovable.get() {
            PhysicsSystem::add_to_local_angular_velocity(&this, angular_velocity);
        }
    }
    fn cache_physical_properties(&self) {
        if self.game_object_base().physical.borrow().is_some() {
            let base = self.simple_object_base();
            let mut center = base.physical_center.get();
            let this: Rc<dyn GameObject> = self.rc();
            let radius = PhysicsSystem::get_bounding_radius(&this, true, &mut center);
            base.physical_center.set(center);
            base.physical_radius.set(radius);
        } else {
            Log::error("Missing physics object in Solar.CachePhysicalProperties");
            crate::common::simple_object_cache_physical_properties(self);
        }
    }
    fn get_name(&self) -> StringId {
        crate::common::equipped_object_get_name(self)
    }
    fn connect(&self, database: Option<Rc<dyn SpaceObjectDatabase>>) {
        crate::common::equipped_object_connect(self, database)
    }
    fn disconnect(&self, database: Option<&Rc<dyn SpaceObjectDatabase>>) {
        crate::common::equipped_object_disconnect(self, database)
    }
}

impl EquippedObject for Solar {
    fn equipped_object_base(&self) -> &EquippedObjectBase {
        &self.base
    }
    fn equipped_object_rc(&self) -> Rc<dyn EquippedObject> {
        self.rc()
    }
    fn alloc_equip(
        &self,
        id: u16,
        equipment_archetype: &Rc<dyn ArchetypeEquipment>,
        temporary: bool,
    ) -> Option<Rc<dyn Equip>> {
        if equipment_archetype.get_class_type() == ArchetypeClassType::TradeLaneEquip {
            let owner: Rc<dyn EquippedObject> = self.rc();
            return Some(TradeLaneEquip::new(
                &owner,
                id,
                &equipment_archetype_as::<ArchetypeTradeLaneEquip>(equipment_archetype),
                temporary,
            ));
        }
        crate::common::equipped_object_alloc_equip(self, id, equipment_archetype, temporary)
    }
    fn flush_animations(&self) {
        let animations = self.continual_animations.borrow().clone();
        for animation in &animations {
            if let Some(handle) = animation.handle.as_ref() {
                AnimationDatabase::remove_script(Some(handle));
            }
        }
        let gate_handle = self.gate_animation.borrow().handle.clone();
        AnimationDatabase::remove_script(gate_handle.as_ref());
        crate::common::equipped_object_flush_animations(self);
    }
    fn activate(&self, activate: bool, index: u32) -> ActivateResult {
        if self.is_system_gate() {
            if index != 0 {
                Log::error("Solar.Activate: system gate index not 0");
            }
            let changed = activate != self.activated.get();
            self.activated.set(activate);
            return if changed {
                ActivateResult::Changed
            } else {
                ActivateResult::Unchanged
            };
        }
        if self.is_lane_ring() {
            return ActivateResult::Changed;
        }
        crate::common::equipped_object_activate(self, activate, index)
    }
    fn get_activate_state(&self, states: &mut Vec<bool>) -> bool {
        if self.is_system_gate() {
            states.push(self.activated.get());
            return self.activated.get();
        }
        if self.is_lane_ring() {
            return false;
        }
        crate::common::equipped_object_get_activate_state(self, states)
    }
}

impl IInstanceHandler for Solar {
    fn bounds(&self) -> BoundingSphere {
        crate::common::engine_object_bounds(self)
    }
    fn set_bounds(&self, bounds: BoundingSphere) {
        crate::common::engine_object_set_bounds(self, bounds)
    }
    fn initialize_instance(&self, instance: &Rc<EngineInstance>) {
        crate::common::engine_object_initialize_instance(self, instance)
    }
    fn create_instance(&self) {
        crate::common::engine_object_create_instance(self)
    }
    fn destroy_instance(&self) {
        crate::common::game_object_destroy_instance(self)
    }
    fn set_position(&self, position: Vec3) {
        crate::common::engine_object_set_position(self, position)
    }
    fn get_position(&self) -> Vec3 {
        crate::common::engine_object_get_position(self)
    }
    fn set_orientation(&self, orientation: Mat3) {
        crate::common::engine_object_set_orientation(self, orientation)
    }
    fn get_orientation(&self) -> Mat3 {
        crate::common::engine_object_get_orientation(self)
    }
    fn set_transform(&self, transform: Affine3) {
        crate::common::engine_object_set_transform(self, transform)
    }
    fn get_transform(&self) -> Affine3 {
        crate::common::engine_object_get_transform(self)
    }
    fn joint_changed(&self) -> bool {
        crate::common::engine_object_joint_changed(self)
    }
}

impl IPhysicsObjectUser for Solar {
    fn has_part(&self, part: u32) -> bool {
        crate::common::game_object_has_part(self, part)
    }
}

impl IWatchable for Solar {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::simple_object_watchable_state(self)
    }
}

pub struct SolarCreateParameters {
    pub this: Weak<Self>,
    pub base: EquippedObjectCreateParametersBase,
    pub nickname: Cell<IdString>,
    pub visit: Cell<VisitState>,
    pub parent: Cell<IdString>,
    pub jump_effect: Cell<IdString>,
    pub destructible: Cell<bool>,
    pub dynamic: Cell<bool>,
    pub destination_system: Cell<SystemId>,
    pub destination_gate: Cell<IdString>,
    pub previous_ring: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
    pub tradelane_space_name: Cell<StringId>,
    pub atmosphere_range: Cell<f32>,
    pub dock_base: Cell<BaseId>,
    pub continual_animations: RefCell<Vec<CacheString>>,
}

impl SolarCreateParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EquippedObjectCreateParametersBase::new(),
            nickname: Cell::new(IdString::default()),
            visit: Cell::new(VisitState::default()),
            parent: Cell::new(IdString::default()),
            jump_effect: Cell::new(IdString::default()),
            destructible: Cell::new(false),
            dynamic: Cell::new(false),
            destination_system: Cell::new(SystemId::default()),
            destination_gate: Cell::new(IdString::default()),
            previous_ring: Cell::new(ObjectId::default()),
            next_ring: Cell::new(ObjectId::default()),
            tradelane_space_name: Cell::new(StringId::default()),
            atmosphere_range: Cell::new(0.0),
            dock_base: Cell::new(BaseId::default()),
            continual_animations: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl SimpleObjectCreateParameters for SolarCreateParameters {
    fn simple_object_create_parameters_base(&self) -> &SimpleObjectCreateParametersBase {
        &self.base.base
    }
    fn simple_object_create_parameters_rc(&self) -> Rc<dyn SimpleObjectCreateParameters> {
        self.rc()
    }
}

impl EquippedObjectCreateParameters for SolarCreateParameters {
    fn equipped_object_create_parameters_base(&self) -> &EquippedObjectCreateParametersBase {
        &self.base
    }
    fn equipped_object_create_parameters_rc(&self) -> Rc<dyn EquippedObjectCreateParameters> {
        self.rc()
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SolarGateState {
    #[default]
    Opening = 0,
    Open = 1,
    AboutToClose = 2,
    Closing = 3,
    Closed = 4,
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SolarGateNotice {
    #[default]
    Opening = 0,
    Open = 1,
    Closing = 2,
    Closed = 3,
}

fn path_extension(path: &str) -> String {
    let name = path.rsplit(['/', '\\']).next().unwrap_or(path);
    match name.rfind('.') {
        Some(dot) if dot + 1 < name.len() => name[dot..].to_string(),
        _ => String::new(),
    }
}
