use crate::common::ArchetypeId;
use crate::common::ClientId;
use crate::common::Costume;
use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::Gender;
use crate::common::GoodId;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::IniReaderExtensionsTrait;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::VisitState;
use crate::common::ai::NpcCreationType;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::ControlledObject;
use crate::content::CountedReference;
use crate::content::Dialog;
use crate::content::DirectiveList;
use crate::content::Formation;
use crate::content::GoodCount;
use crate::content::GuideBehavior;
use crate::content::GuideWaypoint;
use crate::content::GuideWaypointKind;
use crate::content::LabelObjects;
use crate::content::MissionFormation;
use crate::content::MissionInvulnerable;
use crate::content::MissionKind;
use crate::content::MissionLoot;
use crate::content::MissionLootBase;
use crate::content::MissionOwnedObject;
use crate::content::MissionRandomEncounter;
use crate::content::MissionShip;
use crate::content::MissionShipBase;
use crate::content::MissionSolar;
use crate::content::MissionSolarBase;
use crate::content::MissionSolarState;
use crate::content::MissionStoredEncounter;
use crate::content::MissionVibe;
use crate::content::MissionWingGroup;
use crate::content::NameLimits;
use crate::content::NpcDespawnTime;
use crate::content::NpcDirectives;
use crate::content::NpcNameInfo;
use crate::content::NpcNames;
use crate::content::NpcObjectInfo;
use crate::content::NpcReputation;
use crate::content::NpcReputationInfo;
use crate::content::NpcShip;
use crate::content::NpcShipArchetype;
use crate::content::NpcShipInfo;
use crate::content::ObjectObjective6;
use crate::content::RandomEncounterParameterizer;
use crate::content::RandomEncounterParameters;
use crate::content::ReputationInstanceObjective;
use crate::content::ShipOrders;
use crate::content::SpaceAttackParameterizer;
use crate::content::SpaceAttackParameters;
use crate::content::SpaceGeometry;
use crate::content::SpaceNpc;
use crate::content::TradeLaneAttackParameterizer;
use crate::content::TradeLaneAttackParameters;
use crate::content::VectorSet;
use crate::content::VisitedMissionState;
use crate::content::VoiceFlags;
use crate::content::VoiceProperties;
use crate::content::content_object_destruct;
use crate::content::directives::NpcDirectiveBase;
use crate::content::messages::EncounterLaunchedMessage;
use crate::content::messages::NewLeaderMessage;
use crate::content::messages::NpcCreatedMessage;
use crate::content::messages::ShipSystemEnterMessage;
use crate::content::messages::ShipTargetMessage;
use crate::content::meta_behaviors::DockGuideBehavior;
use crate::content::meta_behaviors::GotoGuideBehaviorBase;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorDefinition;
use crate::content::mission_scripts::message_as;
use crate::content::missions::FormationPositionLess;
use crate::content::missions::MissionFollowStage;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use crate::content::missions::MissionPlayer;
use crate::content::missions::ObjectObjective;
use crate::content::missions::ObjectObjectiveBase;
use crate::content::missions::ObjectiveList;
use crate::content::personalities::Pilots;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::content::random_missions::FactionProperties;
use crate::content::space::NpcGroups;
use crate::content::space::ShipAttitudes;
use crate::content::systems::SystemInfo;
use crate::content::systems::SystemPaths;
use crate::server::ConnectionType;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::Controllers;
use crate::server::GameApi;
use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use crate::server::Reputations;
use crate::server::ShipAi;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiOperation;
use crate::server::ShipAiSetPersonalityParameters;
use crate::server::StateGraphs;
use crate::server::StateGraphsGraphType;
use crate::server::messages::AbortMissionMessage;
use crate::server::messages::BaseExitMessage;
use crate::server::messages::CharacterLoadedMessage;
use crate::server::messages::DockedMessage;
use crate::server::messages::GroupMemberAddedMessage;
use crate::server::messages::GroupMemberRemovedMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::JumpInCompleteMessage;
use crate::server::messages::LogoutMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::PlayerLaunchMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::ShipDestroyedMessage;
use crate::server::messages::ShipJumpedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::messages::WriteSaveMessage;
use crate::server::players::Player;
use crate::server::space::EquipmentRequest;
use crate::server::space::ServerSpace;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsEquipmentInfo;
use crate::server::space::SpaceObjectsEquipmentInfoBase;
use crate::server::space::SpaceObjectsPositionSelectionType;
use crate::server::space::SpaceObjectsSolarInfo;
use indexmap::IndexMap;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::ListSort;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;

pub fn write_line(file: &mut String, text: &str) {
    file.push_str(text);
    file.push_str("\r\n");
}

pub fn format_f6(value: f32) -> String {
    if value.is_nan() {
        return "NaN".to_string();
    }
    if value.is_infinite() {
        return if value < 0.0 {
            "-Infinity".to_string()
        } else {
            "Infinity".to_string()
        };
    }
    let exact = format!("{:.160}", value);
    let negative = exact.starts_with('-');
    let digits = if negative { &exact[1..] } else { &exact[..] };
    let point = digits.find('.').expect("decimal point");
    let mut kept: Vec<u8> = digits[..point + 7]
        .bytes()
        .filter(|byte| *byte != b'.')
        .collect();
    if digits.as_bytes()[point + 7] >= b'5' {
        let mut index = kept.len();
        loop {
            if index == 0 {
                kept.insert(0, b'1');
                break;
            }
            index -= 1;
            if kept[index] == b'9' {
                kept[index] = b'0';
            } else {
                kept[index] += 1;
                break;
            }
        }
    }
    let integer_length = kept.len() - 6;
    let text = format!(
        "{}.{}",
        std::str::from_utf8(&kept[..integer_length]).expect("digits"),
        std::str::from_utf8(&kept[integer_length..]).expect("digits")
    );
    if negative { format!("-{}", text) } else { text }
}

thread_local! {
    static MISSION_LOCAL_OBJECTIVE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("LOCAL_OBJECTIVE")));
    static MISSION_RANDOM_ENCOUNTER_ID: Cell<u32> = Cell::new(NicknameId::create(Some("Mission_Random_Encounter")));
    static MISSION_SOLAR_FIELDS: Rc<IniFields<Rc<dyn MissionSolar>>> = MissionBase::initial_solar_fields();
    static MISSION_ENCOUNTER_FIELDS: Rc<IniFields<Rc<MissionStoredEncounter>>> = MissionBase::initial_encounter_fields();
}

pub struct MissionBase {
    pub base: ContentObjectBase,
    pub id: u32,
    pub owner_player: RefCell<Option<Rc<ContentPlayer>>>,
    pub owner_client: Cell<ClientId>,
    pub reward: Cell<i32>,
    pub heartbeat_seconds: Cell<f32>,
    pub at_save_point: Cell<bool>,
    pub ended: Cell<bool>,
    pub jumpers: RefCell<Vec<Rc<MissionOwnedObject>>>,
    pub jump_system: Cell<SystemId>,
    pub jump_gate: Cell<ObjectId>,
    pub jumpers_waiting: Cell<bool>,
    pub jump_in_timer: Cell<f32>,
    pub players: RefCell<BTreeMap<ClientId, Rc<MissionPlayer>>>,
    pub mission_title: Rc<FormattedText>,
    pub mission_offer: Rc<FormattedText>,
    pub mission_type: Cell<MissionKind>,
    pub destroyed: Cell<bool>,
    pub resend_timer: Cell<f32>,
    pub stored_encounters: RefCell<Vec<Rc<MissionStoredEncounter>>>,
    pub random_encounters: RefCell<Vec<Rc<MissionRandomEncounter>>>,
    pub npc_ships: RefCell<BTreeMap<ObjectId, Rc<NpcShip>>>,
    pub formations: RefCell<Vec<Rc<MissionFormation>>>,
    pub solars: RefCell<Vec<Rc<dyn MissionSolar>>>,
    pub loots: RefCell<Vec<Rc<dyn MissionLoot>>>,
    pub docked_clients: RefCell<Vec<ClientId>>,
    pub label_objects: Rc<LabelObjects>,
    pub object_lists: RefCell<BTreeMap<u32, Rc<DirectiveList>>>,
    pub meta_behaviors: RefCell<BTreeMap<u32, Vec<Rc<dyn MetaBehaviorDefinition>>>>,
    pub stored_formations: RefCell<Vec<Rc<MissionFormation>>>,
    pub stored_solars: RefCell<Vec<String>>,
    pub marked_objects: RefCell<Vec<String>>,
    pub invulnerables: RefCell<Vec<Rc<MissionInvulnerable>>>,
    pub decloaked_objects: RefCell<Vec<String>>,
    pub vibes: RefCell<Vec<Rc<MissionVibe>>>,
    pub vibe_groups: Rc<VectorSet<i32>>,
    pub npcs: RefCell<BTreeMap<u32, Rc<SpaceNpc>>>,
    pub npc_ship_archetypes: RefCell<BTreeMap<u32, Rc<NpcShipArchetype>>>,
}

impl MissionBase {
    pub const JUMP_IN_DELAY: i32 = 3;
    pub const HEARTBEAT_INTERVAL: f32 = 0.033333335;
    pub const OBJECTIVE_RESEND_TIME: f32 = 180.0;
    pub fn local_objective_id() -> u32 {
        MISSION_LOCAL_OBJECTIVE_ID.with(Cell::get)
    }
    pub fn set_local_objective_id(value: u32) {
        MISSION_LOCAL_OBJECTIVE_ID.with(|cell| cell.set(value));
    }
    pub fn random_encounter_id() -> u32 {
        MISSION_RANDOM_ENCOUNTER_ID.with(Cell::get)
    }
    pub fn set_random_encounter_id(value: u32) {
        MISSION_RANDOM_ENCOUNTER_ID.with(|cell| cell.set(value));
    }
    fn initial_solar_fields() -> Rc<IniFields<Rc<dyn MissionSolar>>> {
        let fields: Rc<IniFields<Rc<dyn MissionSolar>>> = IniFields::new();
        fields.insert(
            "nickname",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                solar.set_name(ini.value());
                let name = solar.name();
                solar
                    .mission_solar_base()
                    .labels
                    .borrow_mut()
                    .push(NicknameId::create(Some(&name)));
            },
        );
        fields.insert(
            "orientation",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                let mut transform = solar.mission_solar_base().transform.get();
                transform.orientation = Matrix3::from_quaternion(MissionBase::read_quaternion(ini));
                solar.mission_solar_base().transform.set(transform);
            },
        );
        fields.insert(
            "faction",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                let mut faction = solar.mission_solar_base().faction.get();
                Reputations::get_reputation_group(&mut faction, Some(&ini.value()));
                solar.mission_solar_base().faction.set(faction);
            },
        );
        fields.insert(
            "string_id",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                solar
                    .mission_solar_base()
                    .text
                    .begin_mad_lib(StringId(ini.get_int(0) as u32));
            },
        );
        fields.insert(
            "pilot",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                if Pilots::load_personality(
                    NicknameId::create(Some(&ini.get_string(0))),
                    &solar.mission_solar_base().personality,
                ) {
                    solar.mission_solar_base().has_pilot.set(true);
                }
            },
        );
        fields.insert(
            "archetype",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                solar
                    .mission_solar_base()
                    .archetype
                    .set(ArchetypeId::from_nickname(Some(&ini.value())));
            },
        );
        fields.insert(
            "loadout",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                let mut loadout = solar.mission_solar_base().loadout.get();
                GameApi::get_loadout_id(&mut loadout, Some(&ini.value()));
                solar.mission_solar_base().loadout.set(loadout);
            },
        );
        fields.insert(
            "system",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                let mut system = solar.mission_solar_base().system.get();
                GameApi::get_system_id(&mut system, Some(&ini.get_string(0)));
                solar.mission_solar_base().system.set(system);
            },
        );
        fields.insert(
            "base",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                let mut base = solar.mission_solar_base().base_2.get();
                GameApi::get_base_id(&mut base, Some(&ini.value()));
                solar.mission_solar_base().base_2.set(base);
            },
        );
        fields.insert(
            "voice",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                let mut voice = solar.mission_solar_base().voice.get();
                GameApi::get_voice_id(&mut voice, Some(&ini.get_string(0)));
                solar.mission_solar_base().voice.set(voice);
            },
        );
        fields.insert(
            "radius",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                solar
                    .mission_solar_base()
                    .radius
                    .set(ini.get_number(0) as f32);
            },
        );
        fields.insert(
            "label",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                solar
                    .mission_solar_base()
                    .labels
                    .borrow_mut()
                    .push(NicknameId::create(Some(&ini.value())));
            },
        );
        fields.insert(
            "costume",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                let mut costume = solar.mission_solar_base().costume.borrow().clone();
                SpaceNpc::read_costume(&mut costume, ini);
                *solar.mission_solar_base().costume.borrow_mut() = costume;
            },
        );
        fields.insert(
            "visit",
            |solar: &Rc<dyn MissionSolar>, ini: &mut IniReader| {
                if eq_ignore_case(&ini.get_string(0), "unknowable") {
                    solar.mission_solar_base().visit.set(VisitState::Never);
                }
            },
        );
        fields
    }
    fn solar_fields() -> Rc<IniFields<Rc<dyn MissionSolar>>> {
        MISSION_SOLAR_FIELDS.with(Clone::clone)
    }
    fn initial_encounter_fields() -> Rc<IniFields<Rc<MissionStoredEncounter>>> {
        IniFields::<Rc<MissionStoredEncounter>>::new()
            .with("rand_enc_owner", |encounter, ini| {
                let mut owner = encounter.owner.get();
                owner.id = ini.get_int(0) as u32;
                encounter.owner.set(owner);
            })
            .with("position", |encounter, ini| {
                let z = ini.get_number(2) as f32;
                let y = ini.get_number(1) as f32;
                let x = ini.get_number(0) as f32;
                let mut transform = encounter.transform.get();
                transform.translation = Vector::new(x, y, z);
                encounter.transform.set(transform);
            })
            .with("ol_priority", |encounter, ini| {
                encounter
                    .object_list_priority
                    .set(ShipAiDirectivePriority(ini.get_int(0)))
            })
            .with("orientation", |encounter, ini| {
                let mut transform = encounter.transform.get();
                transform.orientation = MissionBase::read_orientation(ini);
                encounter.transform.set(transform);
            })
            .with("num_ships", |encounter, ini| {
                encounter.ship_count.set(ini.get_int(0))
            })
            .with("ship_type", |encounter, ini| {
                let classes = VectorSet::<u32>::new();
                let mut value_index: u32 = 0;
                while value_index < 32 && ini.get_string(value_index) != "END" {
                    classes.add_unique(&(ini.get_int(value_index) as u32));
                    value_index += 1;
                }
                encounter.ship_types.borrow_mut().push((classes, 1.0));
            })
            .with("names", |encounter, ini| {
                let mut value_index: u32 = 0;
                while value_index < 32 && ini.get_string(value_index) != "END" {
                    encounter.names.borrow_mut().push(
                        NameLimits::cut(Some(&ini.get_string(value_index)), NameLimits::NICKNAME)
                            .unwrap_or_default(),
                    );
                    value_index += 1;
                }
            })
    }
    fn encounter_fields() -> Rc<IniFields<Rc<MissionStoredEncounter>>> {
        MISSION_ENCOUNTER_FIELDS.with(Clone::clone)
    }
    pub const NEAR_JUMP_POSITION: SpaceObjectsPositionSelectionType =
        SpaceObjectsPositionSelectionType::CircleXY;
    pub const NEAR_PLACE_POSITION: SpaceObjectsPositionSelectionType =
        SpaceObjectsPositionSelectionType::Box;
    pub const JUMP_GATE_EXIT_HEIGHT: f32 = 700.0;
    const JUMP_IN_NOT_COUNTING: f32 = -1.0;
    pub fn new(id: u32) -> Self {
        let value = Self {
            base: ContentObjectBase::new(),
            id,
            owner_player: RefCell::new(None),
            owner_client: Cell::new(ClientId::default()),
            reward: Cell::new(0),
            heartbeat_seconds: Cell::new(Self::HEARTBEAT_INTERVAL),
            at_save_point: Cell::new(false),
            ended: Cell::new(false),
            jumpers: RefCell::new(Vec::new()),
            jump_system: Cell::new(SystemId::default()),
            jump_gate: Cell::new(ObjectId::default()),
            jumpers_waiting: Cell::new(false),
            jump_in_timer: Cell::new(Self::JUMP_IN_NOT_COUNTING),
            players: RefCell::new(BTreeMap::new()),
            mission_title: FormattedText::new(),
            mission_offer: FormattedText::new(),
            mission_type: Cell::new(MissionKind::Story),
            destroyed: Cell::new(false),
            resend_timer: Cell::new(0.0),
            stored_encounters: RefCell::new(Vec::new()),
            random_encounters: RefCell::new(Vec::new()),
            npc_ships: RefCell::new(BTreeMap::new()),
            formations: RefCell::new(Vec::new()),
            solars: RefCell::new(Vec::new()),
            loots: RefCell::new(Vec::new()),
            docked_clients: RefCell::new(Vec::new()),
            label_objects: LabelObjects::new(),
            object_lists: RefCell::new(BTreeMap::new()),
            meta_behaviors: RefCell::new(BTreeMap::new()),
            stored_formations: RefCell::new(Vec::new()),
            stored_solars: RefCell::new(Vec::new()),
            marked_objects: RefCell::new(Vec::new()),
            invulnerables: RefCell::new(Vec::new()),
            decloaked_objects: RefCell::new(Vec::new()),
            vibes: RefCell::new(Vec::new()),
            vibe_groups: VectorSet::new(),
            npcs: RefCell::new(BTreeMap::new()),
            npc_ship_archetypes: RefCell::new(BTreeMap::new()),
        };
        Controllers::set_heartbeat_interval(id, Self::HEARTBEAT_INTERVAL);
        value
    }
    pub fn erase_client(clients: &mut Vec<ClientId>, client: ClientId) {
        if let Some(index) = clients.iter().position(|entry| *entry == client) {
            clients.remove(index);
        }
    }
    pub fn read_quaternion(ini: &mut IniReader) -> Quaternion {
        let z = ini.get_number(3) as f32;
        let y = ini.get_number(2) as f32;
        let x = ini.get_number(1) as f32;
        let w = ini.get_number(0) as f32;
        let mut orientation = Quaternion::new(w, x, y, z);
        orientation.normalize();
        orientation
    }
    pub fn read_vector(ini: &mut IniReader) -> Vector {
        let z = ini.get_float(2);
        let y = ini.get_float(1);
        let x = ini.get_float(0);
        Vector::new(x, y, z)
    }
    pub fn create_random_encounter(
        encounter: &Rc<MissionRandomEncounter>,
        r#type: &str,
        ini: &mut IniReader,
    ) {
        if eq_ignore_case(r#type, "TL_Attack") {
            let parameters: Rc<dyn RandomEncounterParameters> = TradeLaneAttackParameters::new();
            *encounter.parameters.borrow_mut() = Some(parameters.clone());
            let parameterizer: Rc<dyn RandomEncounterParameterizer> =
                TradeLaneAttackParameterizer::new();
            *encounter.parameterizer.borrow_mut() = Some(parameterizer.clone());
            parameterizer.read(&parameters, ini);
        } else if eq_ignore_case(r#type, "SP_Attack") {
            let parameters: Rc<dyn RandomEncounterParameters> = SpaceAttackParameters::new();
            *encounter.parameters.borrow_mut() = Some(parameters.clone());
            let parameterizer: Rc<dyn RandomEncounterParameterizer> =
                SpaceAttackParameterizer::new();
            *encounter.parameterizer.borrow_mut() = Some(parameterizer.clone());
            parameterizer.read(&parameters, ini);
        }
    }
    pub fn write_orientation(file: &mut String, transform: Transform) {
        let orientation = transform.orientation;
        write_line(
            file,
            &format!(
                "orientation = {},{},{}, {},{},{}, {},{},{}",
                format_f6(orientation.m00),
                format_f6(orientation.m01),
                format_f6(orientation.m02),
                format_f6(orientation.m10),
                format_f6(orientation.m11),
                format_f6(orientation.m12),
                format_f6(orientation.m20),
                format_f6(orientation.m21),
                format_f6(orientation.m22)
            ),
        );
    }
    pub fn read_orientation(ini: &mut IniReader) -> Matrix3 {
        let mut orientation = Matrix3::default();
        for row in 0..3 {
            for column in 0..3 {
                orientation.set(
                    row,
                    column,
                    ini.get_number((row * 3 + column) as u32) as f32,
                );
            }
        }
        orientation
    }
    pub fn write_directives(
        file: &mut String,
        behavior: Option<&Rc<dyn MetaBehavior>>,
        objectives: &Rc<DirectiveList>,
    ) {
        if let Some(behavior) = behavior {
            write_line(file, "");
            write_line(file, "[MetaBehavior]");
            file.push_str(&mission_guide_behavior_of(behavior).line());
        } else if !objectives.base.borrow().is_empty() {
            write_line(file, "");
            write_line(file, "[MObjective]");
            let directives = objectives.base.borrow().clone();
            for directive in directives {
                directive.dump(file);
            }
        }
    }
    pub fn store_ship(record: &Rc<dyn MissionShip>, npc: &Rc<NpcShip>) {
        let behavior = npc.behavior.object.borrow().clone();
        if let Some(behavior) = behavior {
            record
                .mission_ship_base()
                .behavior
                .copy_from_other(Some(behavior.clone()));
            behavior.set_owner(None);
        } else {
            let mut initial_objectives = record.mission_ship_base().initial_objectives.get();
            initial_objectives.id = MissionBase::local_objective_id();
            record
                .mission_ship_base()
                .initial_objectives
                .set(initial_objectives);
            record
                .mission_ship_base()
                .objectives
                .copy_from(&npc.get_directives());
        }
    }
    pub fn get_hit_points(npc: &Rc<NpcShip>) -> i32 {
        let mut health = 0.0;
        let mut max_health = 0.0;
        SpaceObjects::get_health(npc.get_id(), &mut health, &mut max_health);
        FloatConversion::float_to_int(health)
    }
    pub fn has_vibes(npc: &Rc<NpcShip>) -> bool {
        npc.despawn_time.get() == NpcDespawnTime::NEVER
            || npc.has_label(MissionBase::random_encounter_id())
    }
    pub fn get_player_attitude(object_id: ObjectId, client: ClientId) -> f32 {
        let mut attitude = 0.0;
        let mut reputation = 0;
        let mut player_reputation = 0;
        SpaceObjects::get_reputation(object_id, &mut reputation);
        Player::get_reputation(client, &mut player_reputation);
        Reputations::get_attitude(reputation, player_reputation, &mut attitude);
        attitude
    }
    pub fn add_group_vibes(
        vibes: &mut Vec<Rc<MissionVibe>>,
        groups: &Rc<VectorSet<i32>>,
        object_id: ObjectId,
        name: String,
    ) {
        let mut reputation = -1;
        SpaceObjects::get_reputation(object_id, &mut reputation);
        let groups = groups.base.borrow().clone();
        for group in groups {
            let from_group = MissionVibe::new();
            from_group.from_reputation.set(group);
            from_group.set_to_nickname(name.clone());
            let mut attitude = from_group.attitude.get();
            Reputations::get_attitude(group, reputation, &mut attitude);
            from_group.attitude.set(attitude);
            vibes.push(from_group);
            let towards_group = MissionVibe::new();
            towards_group.set_from_nickname(name.clone());
            towards_group.to_reputation.set(group);
            let mut attitude = towards_group.attitude.get();
            Reputations::get_attitude(reputation, group, &mut attitude);
            towards_group.attitude.set(attitude);
            vibes.push(towards_group);
        }
    }
    pub fn is_leader(npc: &Rc<NpcShip>) -> bool {
        npc.npc_directives_base().formation_position.get() == 0
            || npc.npc_directives_base().leader.get() == -1
    }
    pub fn apply_invulnerable(
        invulnerables: &[Rc<MissionInvulnerable>],
        name: &str,
        object_id: ObjectId,
    ) {
        for invulnerable in invulnerables {
            if name == *invulnerable.name.borrow() {
                SpaceObjects::set_invincible(
                    object_id,
                    true,
                    invulnerable.allow_player_damage,
                    invulnerable.max_hit_point_loss,
                );
            }
        }
    }
    pub fn apply_decloaked(decloaked: &[String], name: &str, object_id: ObjectId) {
        for entry in decloaked {
            if name == entry {
                let info = SpaceObjectsEquipmentInfoBase::new_rc();
                info.r#type.set(EquipmentRequest::EquipmentCloak);
                info.activate.set(false);
                let info: Rc<dyn SpaceObjectsEquipmentInfo> = info;
                SpaceObjects::activate_equipment(object_id, &info);
            }
        }
    }
}

#[derive(Clone, Copy)]
pub struct RouteObjectiveSettings {
    pub first_ids: StringId,
    pub lane_ids: StringId,
    pub point_ids: StringId,
    pub first_state: ObjectiveState,
    pub lane_state: ObjectiveState,
    pub point_state: ObjectiveState,
}

pub trait Mission: ContentObject {
    fn mission_base(&self) -> &MissionBase;
    fn mission_rc(&self) -> Rc<dyn Mission>;
    fn get_mission_system(&self) -> SystemId {
        mission_get_mission_system(self)
    }
    fn get_jump_pref(&self) -> ConnectionType {
        mission_get_jump_pref(self)
    }
    fn fail_on_ship_lost(&self) -> bool {
        mission_fail_on_ship_lost(self)
    }
    fn on_ship_system_enter(&self, message: &Rc<ShipSystemEnterMessage>) {
        mission_on_ship_system_enter(self, message)
    }
    fn required_owner_player(&self) -> Rc<ContentPlayer> {
        self.mission_base()
            .owner_player
            .borrow()
            .clone()
            .expect("The mission has no owner player.")
    }
    fn owner_ship(&self) -> Rc<PlayerShip> {
        self.required_owner_player().required_ship()
    }
    fn owner_system(&self) -> Rc<SystemInfo> {
        self.required_owner_player().required_system()
    }
    fn on_message(&self, message: &Rc<dyn ControllerMessage>) {
        mission_on_message(self, message)
    }
    fn on_player_left(&self, client: ClientId) {
        let mission = self.mission_base();
        if mission.owner_client.get() == client {
            let player = self.first_player();
            self.set_client(player.map_or(ClientId::default(), |player| player.id));
        }
        if mission.owner_player.borrow().is_none() {
            mission.ended.set(true);
        }
    }
    fn on_launch(&self, message: &Rc<PlayerLaunchedMessage>) {
        if message.client.get() != self.mission_base().owner_client.get()
            || !GameApi::single_player()
        {
            return;
        }
        let mut keep_hit_points = true;
        if message.dock_object.get().is_valid() {
            let mut r#type = ObjectType::None;
            SpaceObjects::get_type(message.dock_object.get(), &mut r#type);
            if r#type == ObjectType::DockingRing || r#type == ObjectType::Station {
                keep_hit_points = false;
            }
        }
        self.restore_objects(keep_hit_points);
        self.apply_vibes();
    }
    fn on_object_destroyed(&self, message: &Rc<ObjectDestroyedMessage>) {
        let mission = self.mission_base();
        let object = message.object.get();
        if let Some(npc) = self.find_ship(object)
            && let Some(record) = self.find_mission_ship(&npc.controlled_object_base().nickname)
        {
            record
                .mission_ship_base()
                .jumper
                .set(record.mission_ship_base().original_jump_flag.get());
        }
        self.remove_owned_ship(object);
        self.remove_from_groups(object);
        if GameApi::single_player()
            && ContentPlayer::find(mission.owner_client.get()).is_some()
            && let Some(system) = self.required_owner_player().get_system()
        {
            system.remove_solar(object);
        }
        let ship_value = mission.npc_ships.borrow().get(&object).cloned();
        if let Some(ship_value) = ship_value {
            if !message.system.get().is_valid() {
                ship_value.delete();
            }
            mission.npc_ships.borrow_mut().remove(&object);
        } else if let Some(solar) = self.find_solar_solar(object) {
            solar
                .mission_solar_base()
                .state
                .set(MissionSolarState::Destroyed);
            solar.mission_solar_base().id.set(ObjectId::none());
        } else if let Some(loot) = self.find_loot(object) {
            loot.mission_loot_base().id.set(ObjectId::none());
        }
        mission.label_objects.remove(object);
        if self.is_docked_client(message.owner_player.get())
            || ContentPlayer::find(mission.owner_client.get()).is_none()
        {
            return;
        }
        let own_ship = self
            .required_owner_player()
            .ship
            .borrow()
            .as_ref()
            .map_or(ObjectId::none(), |ship| {
                ship.controlled_object_base().id.get()
            });
        let own_ship_lost =
            mission.owner_client.get() == message.owner_player.get() && own_ship == object;
        if own_ship_lost
            && (self.fail_on_ship_lost() || self.required_owner_player().get_group_size() == 1)
        {
            self.fail();
        }
    }
    fn on_npc_created(&self, npc: &Rc<NpcShip>) {
        let mission = self.mission_base();
        if npc.npc_directives_base().controller != mission.id
            || ContentPlayer::find(mission.owner_client.get()).is_none()
        {
            return;
        }
        let nickname = npc.controlled_object_base().nickname.clone();
        if mission.marked_objects.borrow().contains(&nickname) {
            Player::mark_object(mission.owner_client.get(), npc.get_id(), true);
        }
        if let Some(record) = self.find_mission_ship(&nickname)
            && record.mission_ship_base().jumper.get()
        {
            mission
                .jumpers
                .borrow_mut()
                .push(MissionOwnedObject::new_object(npc.clone()));
        }
        self.add_to_wing(npc);
        let labels = npc.labels.borrow().clone();
        for label in labels {
            mission.label_objects.add(label, npc.get_id());
        }
    }
    fn on_new_leader(&self, leaders: &[Rc<NpcShip>]) {
        let mission = self.mission_base();
        if leaders[1].npc_directives_base().controller != mission.id {
            return;
        }
        let players: Vec<Rc<MissionPlayer>> = mission.players.borrow().values().cloned().collect();
        for player in players {
            let objectives = player.objectives.base.base.borrow().clone();
            for objective in objectives {
                if !objective.mission_objective_base().hidden.get()
                    && objective.get_objective_type() == MissionObjectiveType::ReputationInstance
                {
                    let name = (objective.clone() as Rc<dyn Any>)
                        .downcast::<ReputationInstanceObjective>()
                        .expect("Specified cast is not valid.")
                        .object
                        .borrow()
                        .clone();
                    let target = self.find_object_id(&name);
                    if target.is_valid() && target == leaders[0].controlled_object_base().id.get() {
                        self.update_objectives();
                        break;
                    }
                }
            }
        }
    }
    fn update_objective_resend(&self, message: &Rc<dyn ControllerMessage>) {
        mission_update_objective_resend(self, message)
    }
    fn set_client(&self, client: ClientId) {
        mission_set_client(self, client)
    }
    fn end_mission(&self) {
        mission_end_mission(self)
    }
    fn succeed(&self) {
        mission_succeed(self)
    }
    fn fail(&self) {
        mission_fail(self)
    }
    fn get_player(&self, id: ClientId) -> Option<Rc<MissionPlayer>> {
        mission_get_player(self, id)
    }
    fn find_player(&self, id: ClientId) -> Option<Rc<MissionPlayer>> {
        mission_find_player(self, id)
    }
    fn first_player(&self) -> Option<Rc<MissionPlayer>> {
        mission_first_player(self)
    }
    fn required_first_player(&self) -> Rc<MissionPlayer> {
        self.first_player().expect("The mission has no player.")
    }
    fn remove_player_id(&self, id: ClientId) {
        mission_emove_player_id(self, id)
    }
    fn remove_player(&self, player: Option<&Rc<MissionPlayer>>) {
        mission_emove_player(self, player)
    }
    fn show_objective(&self, objective: IdString, show: bool) {
        let players: Vec<Rc<MissionPlayer>> = self
            .mission_base()
            .players
            .borrow()
            .values()
            .cloned()
            .collect();
        for player in players {
            let objectives = player.objectives.base.base.borrow().clone();
            for shown in objectives {
                if objective.id == shown.mission_objective_base().id.get().id {
                    shown.mission_objective_base().hidden.set(!show);
                    break;
                }
            }
        }
    }
    fn set_objective_state(&self, objective: IdString, state: ObjectiveState) {
        let players: Vec<Rc<MissionPlayer>> = self
            .mission_base()
            .players
            .borrow()
            .values()
            .cloned()
            .collect();
        for player in players {
            let objectives = player.objectives.base.base.borrow().clone();
            for shown in objectives {
                if objective.id == shown.mission_objective_base().id.get().id {
                    shown.mission_objective_base().objective.state.set(state);
                    if shown.mission_objective_base().index.get() > -1 {
                        Player::set_mission_objective_state(
                            player.id,
                            self.mission_base().id,
                            shown.mission_objective_base().index.get(),
                            state,
                        );
                    }
                }
            }
        }
    }
    fn clear_objectives(&self) {
        let players: Vec<Rc<MissionPlayer>> = self
            .mission_base()
            .players
            .borrow()
            .values()
            .cloned()
            .collect();
        for player in players {
            player.objectives.delete_all();
            player.send_objectives();
        }
    }
    fn hide_objectives(&self) {
        let players: Vec<Rc<MissionPlayer>> = self
            .mission_base()
            .players
            .borrow()
            .values()
            .cloned()
            .collect();
        for player in players {
            let objectives = player.objectives.base.base.borrow().clone();
            for objective in objectives {
                objective.mission_objective_base().hidden.set(true);
            }
        }
    }
    fn update_objectives(&self) {
        let players: Vec<ClientId> = self
            .mission_base()
            .players
            .borrow()
            .keys()
            .copied()
            .collect();
        for player in players {
            self.update_player_objectives(player);
        }
    }
    fn update_player_objectives(&self, id: ClientId) {
        let player = self
            .find_player(id)
            .expect("The player is not in the mission.");
        let mut index = 0;
        let objectives = player.objectives.base.base.borrow().clone();
        for objective in objectives {
            let base = objective.mission_objective_base();
            if base.hidden.get() {
                base.index.set(-1);
                continue;
            }
            if index != 0 {
                base.objective.state.set(ObjectiveState {
                    kind: ObjectiveKind::Step,
                    ..ObjectiveState::default()
                });
            }
            base.index.set(index);
            index += 1;
        }
        player.send_objectives();
    }
    fn mark_object(&self, object_id: ObjectId, marked: bool, name: &str) {
        let name = NameLimits::cut(Some(name), NameLimits::NICKNAME).unwrap_or_default();
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none() {
            return;
        }
        Player::mark_object(self.required_owner_player().client, object_id, marked);
        if !marked {
            let mut marked_objects = mission.marked_objects.borrow_mut();
            if let Some(index) = marked_objects.iter().position(|entry| *entry == name) {
                marked_objects.remove(index);
            }
        } else if !mission.marked_objects.borrow().contains(&name) {
            mission.marked_objects.borrow_mut().push(name);
        }
    }
    fn has_label(&self, object_id: ObjectId, label: u32) -> bool {
        let ship = self.find_ship(object_id);
        let solar = self.find_solar_solar(object_id);
        let loot = self.find_loot(object_id);
        if ship.is_some_and(|ship| ship.has_label(label)) {
            return true;
        }
        if solar.is_some_and(|solar| solar.has_label(label)) {
            return true;
        }
        loot.is_some_and(|loot| loot.has_label(label))
    }
    fn read_ini(&self, ini: &mut IniReader) {
        mission_ead_ini(self, ini)
    }
    fn read_ship(
        &self,
        ini: &mut IniReader,
        ship: &Rc<MissionFormation>,
        ships: &mut Vec<Rc<MissionFormation>>,
    ) {
        let first: Rc<dyn MissionShip> = MissionShipBase::new_rc();
        ship.ships.borrow_mut().push(first.clone());
        let mut member = first;
        let dropped: Rc<dyn MissionShip> = MissionShipBase::new_rc();
        while ini.read_value() {
            if ini.is_value("nickname") {
                ship.set_nickname(ini.value());
                member.set_nickname(ship.nickname());
                member
                    .mission_ship_base()
                    .labels
                    .borrow_mut()
                    .push(NicknameId::create(Some(&ini.value())));
            } else if ini.is_value("npc") {
                member
                    .mission_ship_base()
                    .npc_nickname
                    .set(IdString::new_name(Some(&ini.value())));
            } else if ini.is_value("random_name") {
                member.mission_ship_base().random_name.set(ini.get_bool(0));
            } else if ini.is_value("label") {
                member
                    .mission_ship_base()
                    .labels
                    .borrow_mut()
                    .push(NicknameId::create(Some(&ini.value())));
            } else if ini.is_value("init_objectives") {
                if member
                    .mission_ship_base()
                    .initial_meta_behavior
                    .get()
                    .is_empty()
                {
                    member
                        .mission_ship_base()
                        .initial_objectives
                        .set(IdString::new_name(Some(&ini.get_string(0))));
                }
            } else if ini.is_value("init_metabehavior") {
                if member
                    .mission_ship_base()
                    .initial_objectives
                    .get()
                    .is_empty()
                {
                    member
                        .mission_ship_base()
                        .initial_meta_behavior
                        .set(IdString::new_name(Some(&ini.get_string(0))));
                }
            } else if ini.is_value("jumper") {
                let jumper = ini.get_bool(0);
                member.mission_ship_base().jumper.set(jumper);
                member.mission_ship_base().original_jump_flag.set(jumper);
            } else if ini.is_value("cargo") {
                let mut good = GoodId::none();
                if GameApi::get_good_id(&mut good, Some(&ini.get_string(0))) {
                    member
                        .mission_ship_base()
                        .cargo
                        .borrow_mut()
                        .push(GoodCount::new(
                            good,
                            FloatConversion::double_to_int(ini.get_number(1)) as u32,
                        ));
                }
            } else if ini.is_value("hit_points") {
                let hit_points = ini.get_int(0);
                member.mission_ship_base().hit_points.set(hit_points);
                member
                    .mission_ship_base()
                    .initial_hit_points
                    .set(hit_points);
            } else if ini.is_value("radius") {
                member
                    .mission_ship_base()
                    .radius
                    .set(ini.get_number(0) as f32);
            } else if ini.is_value("system") {
                let mut system = SystemId::none();
                if GameApi::get_system_id(&mut system, Some(&ini.get_string(0)))
                    && let Some(info) = SystemInfo::get(system)
                {
                    *ship.system.borrow_mut() = Some(info);
                }
            } else if ini.is_value("position") {
                let z = ini.get_number(2) as f32;
                let y = ini.get_number(1) as f32;
                let x = ini.get_number(0) as f32;
                let mut transform = ship.transform.get();
                transform.translation = Vector::new(x, y, z);
                ship.transform.set(transform);
            } else if ini.is_value("rel_pos") {
                ship.relative_position.set(true);
                ship.relative_angle
                    .set(ini.get_number(0) as f32 * MathConstants::DEGREES_TO_RADIANS);
                ship.set_relative_object(ini.get_string(1));
                if !ini.is_empty(2) {
                    ship.relative_distance.set(ini.get_number(2) as f32);
                }
            } else if ini.is_value("orientation") {
                ship.has_orientation.set(true);
                let mut transform = ship.transform.get();
                transform.orientation = Matrix3::from_quaternion(MissionBase::read_quaternion(ini));
                ship.transform.set(transform);
            } else if ini.is_value("arrival_obj") {
                let arriving_ships = ship.ships.borrow().clone();
                for arriving in arriving_ships {
                    arriving.mission_ship_base().radius.set(0.0);
                }
                ship.set_arrival_object(ini.get_string(0));
                if !ini.is_empty(1) {
                    ship.arrival_index.set(ini.get_int(1));
                }
            } else if ini.is_value("formation") {
                if !Rc::ptr_eq(&member, &dropped) {
                    let last = ship
                        .ships
                        .borrow()
                        .last()
                        .cloned()
                        .expect("Index was out of range.");
                    last.delete();
                    ship.ships.borrow_mut().pop();
                    member = dropped.clone();
                }
                ship.formation
                    .set(IdString::new_name(Some(&ini.get_string(0))));
            } else if ini.is_value("ship") {
                if !Rc::ptr_eq(&member, &dropped) {
                    let last = ship
                        .ships
                        .borrow()
                        .last()
                        .cloned()
                        .expect("Index was out of range.");
                    last.delete();
                    ship.ships.borrow_mut().pop();
                    member = dropped.clone();
                }
                let name = NameLimits::cut(Some(&ini.get_string(0)), NameLimits::NICKNAME)
                    .unwrap_or_default();
                for index in 0..ships.len() {
                    let first_ship = ships[index].ships.borrow().first().cloned();
                    if let Some(first_ship) = first_ship
                        && name == ships[index].nickname()
                    {
                        ship.ships
                            .borrow_mut()
                            .push(MissionShip::clone(&*first_ship));
                        ships[index].delete();
                        ships.remove(index);
                        break;
                    }
                }
            }
        }
        dropped.delete();
    }
    fn save(&self, file: &mut String) {
        let mission = self.mission_base();
        let stored_formations = mission.stored_formations.borrow().clone();
        for wing in &stored_formations {
            let ships = wing.ships.borrow().clone();
            for ship in &ships {
                let base = ship.mission_ship_base();
                let behavior = base.behavior.object.borrow().clone();
                MissionBase::write_directives(file, behavior.as_ref(), &base.objectives);
                write_line(file, "");
                write_line(file, "[MsnShipSave]");
                write_line(file, &format!("nickname = {}", ship.nickname()));
                write_line(file, &format!("npc = {}", base.npc_nickname.get().id));
                write_line(
                    file,
                    &format!(
                        "random_name = {}",
                        if base.random_name.get() { 1 } else { 0 }
                    ),
                );
                write_line(
                    file,
                    &format!("ol_priority = {}", base.object_list_priority.get().0),
                );
                write_line(
                    file,
                    &format!("jumper = {}", if base.jumper.get() { 1 } else { 0 }),
                );
                write_line(
                    file,
                    &format!(
                        "original_jump_flag = {}",
                        if base.original_jump_flag.get() { 1 } else { 0 }
                    ),
                );
                write_line(file, &format!("hit_pts = {}", base.hit_points.get()));
                write_line(file, &format!("radius = {}", format_f6(base.radius.get())));
                let labels = base.labels.borrow().clone();
                for label in labels {
                    write_line(file, &format!("label = {}", label));
                }
            }
            write_line(file, "");
            write_line(file, "[MsnWingSave]");
            write_line(file, &format!("nickname = {}", wing.nickname()));
            if !wing.arrival_object_id.get().is_valid() {
                let transform = wing.transform.get();
                write_line(
                    file,
                    &format!(
                        "position = {}, {}, {}",
                        format_f6(transform.translation.x),
                        format_f6(transform.translation.y),
                        format_f6(transform.translation.z)
                    ),
                );
                MissionBase::write_orientation(file, transform);
            } else {
                write_line(
                    file,
                    &format!("arrival_obj = {}", wing.arrival_object_id.get()),
                );
            }
            write_line(file, &format!("formation = {}", wing.formation.get().id));
            for ship in &ships {
                write_line(file, &format!("ship = {}", ship.nickname()));
            }
        }
        let stored_encounters = mission.stored_encounters.borrow().clone();
        for encounter in &stored_encounters {
            let behavior = encounter.behavior.borrow().clone();
            MissionBase::write_directives(file, behavior.as_ref(), &encounter.objectives);
            write_line(file, "");
            write_line(file, "[MsnRandEncSave]");
            write_line(
                file,
                &format!("rand_enc_owner = {}", encounter.owner.get().id),
            );
            let transform = encounter.transform.get();
            write_line(
                file,
                &format!(
                    "position = {}, {}, {}",
                    format_f6(transform.translation.x),
                    format_f6(transform.translation.y),
                    format_f6(transform.translation.z)
                ),
            );
            MissionBase::write_orientation(file, transform);
            write_line(file, &format!("num_ships = {}", encounter.ship_count.get()));
            write_line(
                file,
                &format!("ol_priority = {}", encounter.object_list_priority.get().0),
            );
            let ship_types = encounter.ship_types.borrow().clone();
            for (classes, _) in &ship_types {
                file.push_str("ship_type = ");
                let classes = classes.base.borrow().clone();
                for ship_class in classes {
                    file.push_str(&format!("{}, ", ship_class));
                }
                write_line(file, "END");
            }
            file.push_str("names = ");
            let names = encounter.names.borrow().clone();
            for name in &names {
                file.push_str(&format!("{}, ", name));
            }
            write_line(file, "END");
        }
        let stored_solars = mission.stored_solars.borrow().clone();
        if !stored_solars.is_empty() {
            write_line(file, "");
            write_line(file, "[MsnSolarSave]");
        }
        for solar in &stored_solars {
            write_line(file, &format!("solar_name = {}", solar));
        }
        let marked_objects = mission.marked_objects.borrow().clone();
        if !marked_objects.is_empty() {
            write_line(file, "");
            write_line(file, "[MarkObj]");
        }
        for mark in &marked_objects {
            write_line(file, &format!("name = {}", mark));
        }
        let invulnerables = mission.invulnerables.borrow().clone();
        if !invulnerables.is_empty() {
            write_line(file, "");
            write_line(file, "[Invulnerables]");
        }
        for invulnerable in &invulnerables {
            write_line(
                file,
                &format!(
                    "invulnerable = {}, {}, {}",
                    invulnerable.name(),
                    format_f6(invulnerable.max_hit_point_loss),
                    if invulnerable.allow_player_damage {
                        1
                    } else {
                        0
                    }
                ),
            );
        }
        let decloaked_objects = mission.decloaked_objects.borrow().clone();
        if !decloaked_objects.is_empty() {
            write_line(file, "");
            write_line(file, "[Decloaked]");
        }
        for decloaked in &decloaked_objects {
            write_line(file, &format!("decloaked= {}", decloaked));
        }
        let vibes = mission.vibes.borrow().clone();
        if !vibes.is_empty() {
            write_line(file, "");
            write_line(file, "[MsnVibeInfo]");
            for vibe in &vibes {
                let to_nickname = vibe.to_nickname();
                let from_nickname = vibe.from_nickname();
                let target = if !to_nickname.is_empty() {
                    to_nickname
                } else {
                    "empty".to_string()
                };
                let from = if !from_nickname.is_empty() {
                    from_nickname
                } else {
                    "empty".to_string()
                };
                write_line(
                    file,
                    &format!(
                        "vibe = {}, {}, {}, {}, {}",
                        from,
                        target,
                        vibe.from_reputation.get() as u32,
                        vibe.to_reputation.get() as u32,
                        format_f6(vibe.attitude.get())
                    ),
                );
            }
        }
        let objectives: Rc<dyn ObjectiveList> = self.required_first_player().objectives.clone();
        MissionObjectiveBase::write_all(file, &objectives);
    }
    fn load(&self, ini: &mut IniReader) {
        ini.reset();
        let mission = self.mission_base();
        let mut ships: Vec<Rc<dyn MissionShip>> = Vec::new();
        let objectives = DirectiveList::new();
        let mut behaviors: Vec<Rc<dyn MetaBehaviorDefinition>> = Vec::new();
        while ini.read_header() {
            if ini.is_header("RandomEncounter") {
                self.read_random_encounter(ini);
            } else if ini.is_header("MObjective") {
                let mut nickname = IdString::new();
                NpcDirectiveBase::read_objective_list(ini, &objectives, &mut nickname);
            } else if ini.is_header("MetaBehavior") {
                let mut nickname = IdString::new();
                MetaBehaviorBase::read_definitions(ini, &mut behaviors, &mut nickname);
            } else if ini.is_header("MsnShipSave") {
                let ship: Rc<dyn MissionShip> = MissionShipBase::new_rc();
                let base = ship.mission_ship_base();
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        ship.set_nickname(ini.get_string(0));
                    } else if ini.is_value("npc") {
                        let mut npc_nickname = base.npc_nickname.get();
                        npc_nickname.id = ini.get_int(0) as u32;
                        base.npc_nickname.set(npc_nickname);
                    } else if ini.is_value("random_name") {
                        base.random_name.set(ini.get_bool(0));
                    } else if ini.is_value("jumper") {
                        base.jumper.set(ini.get_bool(0));
                    } else if ini.is_value("original_jump_flag") {
                        base.original_jump_flag.set(ini.get_bool(0));
                    } else if ini.is_value("label") {
                        base.labels.borrow_mut().push(ini.get_int(0) as u32);
                    } else if ini.is_value("ol_priority") {
                        base.object_list_priority
                            .set(ShipAiDirectivePriority(ini.get_int(0)));
                    } else if ini.is_value("hit_pts") {
                        base.hit_points.set(ini.get_int(0));
                    } else if ini.is_value("radius") {
                        base.radius.set(ini.get_number(0) as f32);
                    }
                }
                let mut initial_objectives = base.initial_objectives.get();
                initial_objectives.id = MissionBase::local_objective_id();
                base.initial_objectives.set(initial_objectives);
                base.objectives.copy_from(&objectives);
                if !behaviors.is_empty() {
                    base.objectives.base.borrow_mut().clear();
                    let mut initial_meta_behavior = base.initial_meta_behavior.get();
                    initial_meta_behavior.id = MissionBase::local_objective_id();
                    base.initial_meta_behavior.set(initial_meta_behavior);
                    let behavior = CountedReference::<dyn MetaBehavior>::new();
                    MetaBehaviorBase::create(&behaviors[0].meta_behavior_info_rc(), &behavior);
                    let created = behavior.object.borrow().clone();
                    base.behavior.copy_from_other(created);
                    behavior.dispose();
                }
                ships.push(ship.clone());
                objectives.base.borrow_mut().clear();
            } else if ini.is_header("MsnRandEncSave") {
                let encounter = MissionStoredEncounter::new();
                while ini.read_value() {
                    MissionBase::encounter_fields().read(ini, &encounter);
                }
                encounter.objectives.copy_from(&objectives);
                mission.stored_encounters.borrow_mut().push(encounter);
                objectives.base.borrow_mut().clear();
            } else if ini.is_header("MsnWingSave") {
                let wing = MissionFormation::new();
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        wing.set_nickname(ini.get_string(0));
                    } else if ini.is_value("position") {
                        let z = ini.get_number(2) as f32;
                        let y = ini.get_number(1) as f32;
                        let x = ini.get_number(0) as f32;
                        let mut transform = wing.transform.get();
                        transform.translation = Vector::new(x, y, z);
                        wing.transform.set(transform);
                    } else if ini.is_value("orientation") {
                        let mut transform = wing.transform.get();
                        transform.orientation = MissionBase::read_orientation(ini);
                        wing.transform.set(transform);
                    } else if ini.is_value("arrival_obj") {
                        wing.arrival_object_id
                            .set(ObjectId::new(ini.get_int(0) as u32));
                    } else if ini.is_value("formation") {
                        let mut formation = wing.formation.get();
                        formation.id = ini.get_int(0) as u32;
                        wing.formation.set(formation);
                    }
                }
                wing.ships.borrow_mut().clear();
                for ship in &ships {
                    let copy = MissionShip::clone(&**ship);
                    wing.ships.borrow_mut().push(copy);
                }
                for ship in &ships {
                    ship.delete();
                }
                ships.clear();
                mission.stored_formations.borrow_mut().push(wing);
            } else if ini.is_header("MsnSolarSave") {
                while ini.read_value() {
                    if ini.is_value("solar_name") {
                        mission.stored_solars.borrow_mut().push(
                            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::NICKNAME)
                                .unwrap_or_default(),
                        );
                    }
                }
            } else if ini.is_header("MarkObj") {
                while ini.read_value() {
                    if ini.is_value("name") {
                        mission.marked_objects.borrow_mut().push(
                            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::NICKNAME)
                                .unwrap_or_default(),
                        );
                    }
                }
            } else if ini.is_header("Invulnerables") {
                while ini.read_value() {
                    if ini.is_value("invulnerable") {
                        let allow_player_damage = ini.get_bool(2);
                        let value = ini.get_number(1) as f32;
                        let invulnerable = MissionInvulnerable::new(
                            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::NICKNAME)
                                .unwrap_or_default(),
                            value,
                            allow_player_damage,
                        );
                        mission.invulnerables.borrow_mut().push(invulnerable);
                    }
                }
            } else if ini.is_header("Decloaked") {
                while ini.read_value() {
                    if ini.is_value("decloaked") {
                        mission.decloaked_objects.borrow_mut().push(
                            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::NICKNAME)
                                .unwrap_or_default(),
                        );
                    }
                }
            } else if ini.is_header("MsnVibeInfo") {
                self.read_vibe_info(ini);
            }
        }
        behaviors.clear();
        objectives.base.borrow_mut().clear();
        for ship in &ships {
            ship.delete();
        }
    }
    fn read_random_encounter(&self, ini: &mut IniReader) {
        let mission = self.mission_base();
        let mut nickname = String::new();
        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname = ini.get_string(0);
            } else if ini.is_value("enabled") {
                if eq_ignore_case(&nickname, "RandomMission") {
                    continue;
                }
                let encounters = mission.random_encounters.borrow().clone();
                for encounter in &encounters {
                    if eq_ignore_case(&encounter.name(), &nickname) {
                        encounter.enabled.set(ini.get_bool(0));
                        if encounter.enabled.get() {
                            encounter.ships_joined.set(0);
                        } else if !ini.is_empty(1) {
                            encounter.ships_joined.set(ini.get_int(1));
                        }
                    }
                }
            } else if ini.is_value("encounter_type") && eq_ignore_case(&nickname, "RandomMission") {
                let encounter = MissionRandomEncounter::new();
                encounter.set_name(nickname.clone());
                encounter.enabled.set(false);
                MissionBase::create_random_encounter(&encounter, &ini.get_string(0), ini);
                let parameters = encounter.parameters.borrow().clone();
                if let Some(parameters) = parameters {
                    parameters
                        .random_encounter_parameters_base()
                        .controller
                        .set(mission.id);
                    *parameters
                        .random_encounter_parameters_base()
                        .player
                        .borrow_mut() = mission.owner_player.borrow().clone();
                    mission.random_encounters.borrow_mut().push(encounter);
                }
            }
        }
    }
    fn save_random_encounters(&self, file: &mut String) {
        let encounters = self.mission_base().random_encounters.borrow().clone();
        for encounter in &encounters {
            write_line(file, "[RandomEncounter]");
            write_line(file, &format!("nickname = {}", encounter.name()));
            write_line(
                file,
                &format!(
                    "enabled = {}, {}",
                    if encounter.enabled.get() { 1 } else { 0 },
                    encounter.ships_joined.get()
                ),
            );
            let parameters = encounter.parameters.borrow().clone();
            if let Some(parameters) = parameters {
                parameters.dump(file);
            }
            write_line(file, "");
        }
    }
    fn store_objects(&self) {
        let mission = self.mission_base();
        let stored = mission.stored_formations.borrow().clone();
        for formation in &stored {
            formation.delete();
        }
        mission.stored_formations.borrow_mut().clear();
        let stored = mission.stored_encounters.borrow().clone();
        for encounter in &stored {
            encounter.delete();
        }
        mission.stored_encounters.borrow_mut().clear();
        mission.stored_solars.borrow_mut().clear();
        let mut followers: IndexMap<i32, Vec<Rc<NpcShip>>> = IndexMap::new();
        let mut leaders: Vec<i32> = Vec::new();
        let mut system: Option<Rc<SystemInfo>> = None;
        if ContentPlayer::find(mission.owner_client.get()).is_some() {
            system = self.required_owner_player().get_system();
        }
        let npc_ships: Vec<Rc<NpcShip>> = mission.npc_ships.borrow().values().cloned().collect();
        for npc in &npc_ships {
            if npc.has_label(MissionBase::random_encounter_id()) {
                let random_encounters = mission.random_encounters.borrow().clone();
                for wing in &random_encounters {
                    if !npc.has_label(wing.id.get().id) {
                        continue;
                    }
                    let existing = mission
                        .stored_encounters
                        .borrow()
                        .iter()
                        .find(|stored| stored.leader.get() == npc.get_leader_id())
                        .cloned();
                    let found = existing.is_some();
                    let record = match existing {
                        Some(record) => {
                            record.ship_count.set(record.ship_count.get() + 1);
                            record
                        }
                        None => {
                            let record = MissionStoredEncounter::new();
                            mission.stored_encounters.borrow_mut().push(record.clone());
                            record.owner.set(wing.id.get());
                            record.leader.set(npc.get_leader_id());
                            record.object_list_priority.set(npc.get_priority());
                            record.ship_count.set(1);
                            record
                        }
                    };
                    let members = npc.npc_directives_base().members.borrow().clone();
                    record
                        .ship_types
                        .borrow_mut()
                        .push((VectorSet::new_values(&members), 1.0));
                    record.names.borrow_mut().push(
                        NameLimits::cut(
                            Some(&npc.controlled_object_base().nickname),
                            NameLimits::NICKNAME,
                        )
                        .unwrap_or_default(),
                    );
                    if npc.npc_directives_base().formation_position.get() == 0
                        || npc.npc_directives_base().leader.get() == -1
                    {
                        let mut transform = record.transform.get();
                        transform.translation = npc.get_position();
                        transform.orientation = npc.get_orientation();
                        record.transform.set(transform);
                        if found {
                            record.object_list_priority.set(npc.get_priority());
                        }
                        let behavior = npc.behavior.object.borrow().clone();
                        if let Some(behavior) = behavior {
                            *record.behavior.borrow_mut() = Some(behavior.clone());
                            behavior.set_owner(None);
                        } else {
                            record.objectives.copy_from(&npc.get_directives());
                        }
                    }
                    break;
                }
            } else if npc.despawn_time.get() == NpcDespawnTime::NEVER {
                let leader = npc.npc_directives_base().leader.get();
                if leader != -1 {
                    followers
                        .entry(leader)
                        .or_insert_with(|| {
                            leaders.push(leader);
                            Vec::new()
                        })
                        .push(npc.clone());
                    continue;
                }
                let nickname = npc.controlled_object_base().nickname.clone();
                let Some(source) = self.find_mission_formation(&nickname) else {
                    continue;
                };
                let formation = MissionFormation::duplicate(&source);
                mission
                    .stored_formations
                    .borrow_mut()
                    .push(formation.clone());
                let shape = npc.npc_directives_base().formation.borrow().clone();
                if let Some(shape) = shape {
                    formation.formation.set(shape.id.get());
                }
                let record = self.find_mission_ship(&nickname).unwrap_or_else(|| {
                    panic!("The mission has no record of the ship {}.", nickname)
                });
                record
                    .mission_ship_base()
                    .object_list_priority
                    .set(npc.get_priority());
                record
                    .mission_ship_base()
                    .hit_points
                    .set(MissionBase::get_hit_points(npc));
                if let Some(ship_system) = npc.get_system() {
                    if let Some(system) = &system
                        && ship_system.get_id() == system.get_id()
                    {
                        let mut transform = formation.transform.get();
                        transform.translation = npc.get_position();
                        transform.orientation = npc.get_orientation();
                        formation.transform.set(transform);
                    }
                } else if record.mission_ship_base().jumper.get() {
                    formation.arrival_object_id.set(mission.jump_gate.get());
                }
                let copied = formation.ships.borrow().clone();
                for ship in &copied {
                    ship.delete();
                }
                formation.ships.borrow_mut().clear();
                record
                    .mission_ship_base()
                    .hit_points
                    .set(MissionBase::get_hit_points(npc));
                let copy = MissionShip::clone(&*record);
                formation.ships.borrow_mut().push(copy.clone());
                MissionBase::store_ship(&copy, npc);
            }
        }
        for leader in &leaders {
            let formation = MissionFormation::new();
            mission
                .stored_formations
                .borrow_mut()
                .push(formation.clone());
            let mut source: Option<Rc<MissionFormation>> = None;
            let mut ships: Vec<Rc<dyn MissionShip>> = Vec::new();
            let group = followers[leader].clone();
            for npc in &group {
                if npc.has_label(MissionBase::random_encounter_id()) {
                    break;
                }
                let nickname = npc.controlled_object_base().nickname.clone();
                let Some(record) = self.find_mission_ship(&nickname) else {
                    continue;
                };
                record
                    .mission_ship_base()
                    .object_list_priority
                    .set(npc.get_priority());
                record
                    .mission_ship_base()
                    .hit_points
                    .set(MissionBase::get_hit_points(npc));
                if npc.npc_directives_base().formation_position.get() != 0
                    && npc.npc_directives_base().leader.get() != -1
                {
                    ships.push(MissionShip::clone(&*record));
                    continue;
                }
                source = self.find_mission_formation(&nickname);
                let Some(found) = source.clone() else {
                    break;
                };
                formation.copy_from(&found);
                let shape = npc.npc_directives_base().formation.borrow().clone();
                if let Some(shape) = shape {
                    formation.formation.set(shape.id.get());
                }
                if let Some(ship_system) = npc.get_system() {
                    if let Some(system) = &system
                        && ship_system.get_id() == system.get_id()
                    {
                        let mut transform = formation.transform.get();
                        transform.translation = npc.get_position();
                        transform.orientation = npc.get_orientation();
                        formation.transform.set(transform);
                    }
                } else if record.mission_ship_base().jumper.get() {
                    formation.arrival_object_id.set(mission.jump_gate.get());
                }
                ships.insert(0, MissionShip::clone(&*record));
                let first = ships[0].clone();
                MissionBase::store_ship(&first, npc);
            }
            if source.is_some() {
                let replaced = formation.ships.borrow().clone();
                for ship in &replaced {
                    ship.delete();
                }
                formation.ships.borrow_mut().clear();
                for ship in &ships {
                    let copy = MissionShip::clone(&**ship);
                    formation.ships.borrow_mut().push(copy);
                }
            }
            let less = FormationPositionLess::new(self.mission_rc());
            let mut sorted = formation.ships.borrow().clone();
            ListSort::sort_as_visual_cpp(&mut sorted, |left, right| less.invoke(left, right));
            *formation.ships.borrow_mut() = sorted;
            for ship in &ships {
                ship.delete();
            }
        }
        let solars = mission.solars.borrow().clone();
        for solar in &solars {
            if let Some(system) = &system
                && system.get_id() == solar.mission_solar_base().system.get()
                && solar.mission_solar_base().state.get() == MissionSolarState::InSpace
            {
                mission.stored_solars.borrow_mut().push(solar.name());
            }
        }
        self.make_vibes();
    }
    fn restore_objects(&self, keep_hit_points: bool) {
        let mission = self.mission_base();
        let stored_formations = mission.stored_formations.borrow().clone();
        for wing in &stored_formations {
            if !keep_hit_points {
                let ships = wing.ships.borrow().clone();
                for ship in &ships {
                    ship.mission_ship_base().hit_points.set(-1);
                }
            }
            self.spawn_formation(wing);
        }
        let stored_encounters = mission.stored_encounters.borrow().clone();
        for encounter in &stored_encounters {
            let random_encounters = mission.random_encounters.borrow().clone();
            for wing in &random_encounters {
                let parameters = wing.parameters.borrow().clone();
                if encounter.owner.get().id == wing.id.get().id
                    && let Some(parameters) = parameters
                {
                    let objectives = DirectiveList::duplicate(&encounter.objectives);
                    let ship_types = encounter.ship_types.borrow().clone();
                    let mut names = encounter.names.take();
                    parameters.create_ships(
                        encounter.transform.get(),
                        encounter.ship_count.get(),
                        ShipOrders {
                            directives: &objectives,
                            priority: encounter.object_list_priority.get(),
                        },
                        Some(&ship_types),
                        Some(&mut names),
                        ObjectId::none(),
                    );
                    *encounter.names.borrow_mut() = names;
                    break;
                }
            }
        }
        let stored_formations = mission.stored_formations.borrow().clone();
        for wing in &stored_formations {
            let leader = wing.ships.borrow().first().cloned();
            let Some(leader) = leader else {
                continue;
            };
            let Some(ship) = self.find_ship_nickname(&leader.nickname()) else {
                continue;
            };
            let behavior = leader.mission_ship_base().behavior.object.borrow().clone();
            if let Some(behavior) = behavior {
                ship.set_behavior_new_behavior_reset(Some(&behavior), true, true);
            } else {
                ship.set_directives(&leader.mission_ship_base().objectives, ship.get_priority());
            }
        }
        let stored = mission.stored_formations.borrow().clone();
        for formation in &stored {
            formation.delete();
        }
        mission.stored_formations.borrow_mut().clear();
        let stored = mission.stored_encounters.borrow().clone();
        for encounter in &stored {
            encounter.delete();
        }
        mission.stored_encounters.borrow_mut().clear();
    }
    fn make_vibes(&self) {
        let mission = self.mission_base();
        mission.vibes.borrow_mut().clear();
        let owner_client = mission.owner_client.get();
        if ContentPlayer::find(owner_client).is_none() {
            return;
        }
        let Some(system) = self.required_owner_player().get_system() else {
            return;
        };
        let mut vibes: Vec<Rc<MissionVibe>> = Vec::new();
        let npc_ships: Vec<(ObjectId, Rc<NpcShip>)> = mission
            .npc_ships
            .borrow()
            .iter()
            .map(|(id, ship)| (*id, ship.clone()))
            .collect();
        let solars = mission.solars.borrow().clone();
        for (ship_id, ship) in &npc_ships {
            if !MissionBase::has_vibes(ship) {
                continue;
            }
            if ContentPlayer::find(owner_client).is_some() {
                vibes.push(MissionVibe::new_from_nickname_to_nickname_attitude(
                    ship.get_nickname(),
                    PlayerShip::SCRIPT_NICKNAME.to_string(),
                    MissionBase::get_player_attitude(*ship_id, owner_client),
                ));
            }
            for (other_id, other) in &npc_ships {
                if !MissionBase::has_vibes(other) {
                    continue;
                }
                let mut attitude = 0.0;
                if ShipAttitudes::get_ship_attitude(*ship_id, *other_id, &mut attitude) {
                    vibes.push(MissionVibe::new_from_nickname_to_nickname_attitude(
                        ship.get_nickname(),
                        other.get_nickname(),
                        attitude,
                    ));
                }
            }
            for solar in &solars {
                let solar_base = solar.mission_solar_base();
                if system.get_id() == solar_base.system.get()
                    && solar_base.state.get() == MissionSolarState::InSpace
                {
                    let mut attitude = 0.0;
                    if ShipAttitudes::get_ship_attitude(
                        *ship_id,
                        solar_base.id.get(),
                        &mut attitude,
                    ) {
                        vibes.push(MissionVibe::new_from_nickname_to_nickname_attitude(
                            ship.get_nickname(),
                            solar.name(),
                            attitude,
                        ));
                    }
                }
            }
            MissionBase::add_group_vibes(
                &mut vibes,
                &mission.vibe_groups,
                *ship_id,
                ship.controlled_object_base().nickname.clone(),
            );
        }
        for solar in &solars {
            let solar_base = solar.mission_solar_base();
            if system.get_id() != solar_base.system.get()
                || solar_base.state.get() != MissionSolarState::InSpace
            {
                continue;
            }
            if ContentPlayer::find(owner_client).is_some() {
                vibes.push(MissionVibe::new_from_nickname_to_nickname_attitude(
                    solar.name(),
                    PlayerShip::SCRIPT_NICKNAME.to_string(),
                    MissionBase::get_player_attitude(solar_base.id.get(), owner_client),
                ));
            }
            for (ship_id, ship) in &npc_ships {
                if !MissionBase::has_vibes(ship) {
                    continue;
                }
                let mut attitude = 0.0;
                if ShipAttitudes::get_ship_attitude(solar_base.id.get(), *ship_id, &mut attitude) {
                    vibes.push(MissionVibe::new_from_nickname_to_nickname_attitude(
                        solar.name(),
                        ship.get_nickname(),
                        attitude,
                    ));
                }
            }
            for other in &solars {
                let other_base = other.mission_solar_base();
                if system.get_id() == other_base.system.get()
                    && other_base.state.get() == MissionSolarState::InSpace
                {
                    let mut attitude = 0.0;
                    if ShipAttitudes::get_ship_attitude(
                        solar_base.id.get(),
                        other_base.id.get(),
                        &mut attitude,
                    ) {
                        vibes.push(MissionVibe::new_from_nickname_to_nickname_attitude(
                            solar.name(),
                            other.name(),
                            attitude,
                        ));
                    }
                }
            }
            MissionBase::add_group_vibes(
                &mut vibes,
                &mission.vibe_groups,
                solar_base.id.get(),
                solar.name(),
            );
        }
        let mut player_reputation = -1;
        Player::get_reputation(owner_client, &mut player_reputation);
        let groups = mission.vibe_groups.base.borrow().clone();
        for group in groups {
            let vibe = MissionVibe::new();
            vibe.from_reputation.set(group);
            vibe.set_to_nickname(PlayerShip::SCRIPT_NICKNAME.to_string());
            let mut attitude = vibe.attitude.get();
            Reputations::get_attitude(group, player_reputation, &mut attitude);
            vibe.attitude.set(attitude);
            vibes.push(vibe);
        }
        mission.vibes.borrow_mut().extend(vibes);
    }
    fn apply_vibes(&self) {
        let vibes = self.mission_base().vibes.borrow().clone();
        for vibe in &vibes {
            let mut from = -1;
            let mut target = -1;
            let from_nickname = vibe.from_nickname();
            if !from_nickname.is_empty() {
                SpaceObjects::get_reputation(self.find_object_id(&from_nickname), &mut from);
            } else {
                from = vibe.from_reputation.get();
            }
            let to_nickname = vibe.to_nickname();
            if !to_nickname.is_empty() {
                SpaceObjects::get_reputation(self.find_object_id(&to_nickname), &mut target);
            } else {
                target = vibe.to_reputation.get();
            }
            Reputations::set_attitude(from, target, vibe.attitude.get());
        }
    }
    fn read_vibe_info(&self, ini: &mut IniReader) {
        let mission = self.mission_base();
        while ini.read_value() {
            if !ini.is_value("vibe") {
                continue;
            }
            let vibe = MissionVibe::new();
            if !eq_ignore_case(&ini.get_string(0), "empty") {
                vibe.set_from_nickname(ini.get_string(0));
            } else {
                mission.vibe_groups.add_unique(&ini.get_int(2));
            }
            if !eq_ignore_case(&ini.get_string(1), "empty") {
                vibe.set_to_nickname(ini.get_string(1));
            } else {
                mission.vibe_groups.add_unique(&ini.get_int(3));
            }
            vibe.from_reputation.set(ini.get_int(2));
            vibe.to_reputation.set(ini.get_int(3));
            vibe.attitude.set(ini.get_float(4));
            mission.vibes.borrow_mut().push(vibe);
        }
    }
    fn add_ship(&self, ship: &Rc<NpcShip>) {
        let mission = self.mission_base();
        let id = ship.controlled_object_base().id.get();
        mission
            .npc_ships
            .borrow_mut()
            .entry(id)
            .or_insert_with(|| ship.clone());
        let invulnerables = mission.invulnerables.borrow().clone();
        MissionBase::apply_invulnerable(
            &invulnerables,
            &ship.controlled_object_base().nickname,
            id,
        );
        let decloaked = mission.decloaked_objects.borrow().clone();
        MissionBase::apply_decloaked(
            &decloaked,
            &ship.controlled_object_base().nickname,
            ship.get_id(),
        );
    }
    fn update_wings(&self, message: &Rc<dyn ControllerMessage>) {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none()
            || self.required_owner_player().ship.borrow().is_none()
        {
            return;
        }
        let encounters = mission.random_encounters.borrow().clone();
        for encounter in encounters {
            if !encounter.enabled.get() {
                continue;
            }
            let parameterizer = encounter.parameterizer.borrow().clone();
            let parameters = encounter.parameters.borrow().clone();
            if let (Some(parameterizer), Some(parameters)) = (parameterizer, parameters)
                && parameterizer.handle_event(&parameters, message)
            {
                encounter.ships_joined.set(0);
                parameters.spawn(true);
                encounter.enabled.set(false);
            }
        }
    }
    fn find_owned_ship(&self, nickname: &str) -> Option<Rc<MissionOwnedObject>> {
        let jumpers = self.mission_base().jumpers.borrow().clone();
        jumpers
            .into_iter()
            .find(|owned| nickname == owned.required_object().controlled_object_base().nickname)
    }
    fn remove_owned_ship(&self, ship: ObjectId) {
        let jumpers = self.mission_base().jumpers.borrow().clone();
        for (index, owned) in jumpers.iter().enumerate() {
            if owned.required_object().controlled_object_base().id.get() == ship {
                self.mission_base().jumpers.borrow_mut().remove(index);
                return;
            }
        }
    }
    fn on_jump_gate(&self, ship: ObjectId) {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none()
            || self.required_owner_player().ship.borrow().is_none()
        {
            return;
        }
        let owner_ship = self.required_owner_player().required_ship();
        if ship == owner_ship.controlled_object_base().id.get() {
            let mut jump_system = mission.jump_system.get();
            let mut jump_gate = mission.jump_gate.get();
            let found = SpaceObjects::get_jump_target(
                owner_ship.last_jump_object.get(),
                &mut jump_system,
                &mut jump_gate,
            );
            mission.jump_system.set(jump_system);
            mission.jump_gate.set(jump_gate);
            if found {
                let jumpers = mission.jumpers.borrow().clone();
                for owned in jumpers {
                    if owned.follow_stage.get() == MissionFollowStage::NotJumping {
                        owned
                            .follow_stage
                            .set(MissionFollowStage::JumpsInAfterPlayer);
                        owned_npc_ship(&owned).relocate(None, None, None);
                    }
                }
            }
            return;
        }
        if let Some(npc) = self.find_ship(ship)
            && let Some(owned) = self.find_owned_ship(&npc.controlled_object_base().nickname)
        {
            owned
                .follow_stage
                .set(MissionFollowStage::JoinsPlayerAfterJump);
            owned_npc_ship(&owned).relocate(None, None, None);
        }
    }
    fn update_jumpers(&self, delta: f32) {
        let mission = self.mission_base();
        if !mission.jumpers_waiting.get()
            || mission.jump_in_timer.get() == MissionBase::JUMP_IN_NOT_COUNTING
        {
            return;
        }
        if mission.jump_in_timer.get() < MissionBase::JUMP_IN_DELAY as f32 {
            mission
                .jump_in_timer
                .set(mission.jump_in_timer.get() + delta);
            return;
        }
        let jumpers = mission.jumpers.borrow().clone();
        for owned in jumpers {
            if owned.follow_stage.get() != MissionFollowStage::JumpsInAfterPlayer
                || !mission
                    .jumpers
                    .borrow()
                    .iter()
                    .any(|entry| Rc::ptr_eq(entry, &owned))
            {
                continue;
            }
            let npc = owned_npc_ship(&owned);
            let system = SystemInfo::require(mission.jump_system.get());
            system.jump_in(&npc, mission.jump_gate.get());
            npc.cancel_directives();
            npc.set_behavior_new_behavior_reset(None, false, false);
            let event = ShipSystemEnterMessage::new();
            event.ship.set(npc.controlled_object_base().id.get());
            event.system.set(system.get_id());
            event.gate.set(ObjectId::none());
            self.on_ship_system_enter(&event);
            owned.follow_stage.set(MissionFollowStage::NotJumping);
        }
        mission.jumpers_waiting.set(false);
        mission.jump_in_timer.set(MissionBase::JUMP_IN_NOT_COUNTING);
    }
    fn on_player_jumped(&self, message: &Rc<SystemEnterMessage>) {
        let mission = self.mission_base();
        let jumpers = mission.jumpers.borrow().clone();
        for owned in jumpers {
            if owned.follow_stage.get() == MissionFollowStage::JumpsInAfterPlayer {
                mission.jumpers_waiting.set(true);
                continue;
            }
            if owned.follow_stage.get() != MissionFollowStage::JoinsPlayerAfterJump {
                continue;
            }
            let mut r#type = ObjectType::None;
            SpaceObjects::get_type(message.gate.get(), &mut r#type);
            let mut transform = Transform::identity();
            let mut selection = MissionBase::NEAR_PLACE_POSITION;
            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            if r#type == ObjectType::JumpGate {
                SpaceObjects::get_location_orientation(
                    message.gate.get(),
                    &mut position,
                    &mut orientation,
                );
                position += Vector::new(0.0, 0.0, MissionBase::JUMP_GATE_EXIT_HEIGHT);
                selection = MissionBase::NEAR_JUMP_POSITION;
                transform.translation = position;
                transform.orientation = orientation;
            } else if r#type == ObjectType::JumpHole {
                SpaceObjects::get_location_orientation(
                    message.gate.get(),
                    &mut position,
                    &mut orientation,
                );
                selection = MissionBase::NEAR_JUMP_POSITION;
                transform.translation = position;
                transform.orientation = orientation;
            } else if ContentPlayer::find(mission.owner_client.get()).is_some() {
                SpaceObjects::get_location_orientation(
                    self.required_owner_player().get_ship_id(),
                    &mut position,
                    &mut orientation,
                );
                selection = MissionBase::NEAR_PLACE_POSITION;
                transform.translation = position;
                transform.orientation = orientation;
            }
            let mut radius = 0.0;
            SpaceObjects::get_radius(message.gate.get(), &mut radius, &mut position);
            let mut ship_radius = 0.0;
            let mut center = Vector::default();
            SpaceObjects::get_radius(
                owned.required_object().get_id(),
                &mut ship_radius,
                &mut center,
            );
            let distance = radius * 1.25;
            if SpaceObjects::get_empty_position(
                message.system.get(),
                transform,
                distance,
                ship_radius,
                selection,
                &mut position,
            ) {
                let npc = owned_npc_ship(&owned);
                npc.relocate(
                    SystemInfo::get(message.system.get()).as_ref(),
                    Some(position),
                    Some(orientation),
                );
                npc.cancel_directives();
                let event = ShipSystemEnterMessage::new();
                event.ship.set(npc.controlled_object_base().id.get());
                event.system.set(message.system.get());
                event.gate.set(message.gate.get());
                self.on_ship_system_enter(&event);
                owned.follow_stage.set(MissionFollowStage::NotJumping);
            }
        }
    }
    fn add_to_wing(&self, ship: &Rc<NpcShip>) {
        let mission = self.mission_base();
        let wings = mission.random_encounters.borrow().clone();
        for wing in wings {
            let parameters = wing.parameters.borrow().clone();
            let Some(parameters) = parameters.filter(|_| ship.has_label(wing.id.get().id)) else {
                continue;
            };
            ship.despawn_time.set(NpcDespawnTime::IN_WING);
            let leader = ship.npc_directives_base().leader.get();
            let mut found = false;
            let groups = wing.groups.borrow().clone();
            for group in &groups {
                if leader == group.leader.get() {
                    ship.labels.borrow_mut().push(group.member_label.get().id);
                    group.ships.borrow_mut().push(ship.get_id());
                    found = true;
                    break;
                }
            }
            if !found {
                let name = format!("{}_frm{}", wing.name(), wing.next_group.get());
                let group = MissionWingGroup::new();
                group.label.set(IdString::new_name(Some(&name)));
                group.member_label.set(IdString::new_name(Some(&name)));
                group.leader.set(leader);
                group.ships.borrow_mut().push(ship.get_id());
                ship.labels.borrow_mut().push(group.member_label.get().id);
                wing.groups.borrow_mut().push(group);
                wing.next_group.set(wing.next_group.get() + 1);
            }
            wing.ships_joined.set(wing.ships_joined.get() + 1);
            let base = parameters.random_encounter_parameters_base();
            if base.ships_created.get() == wing.ships_joined.get() {
                if base.launch_object.get().is_valid() {
                    let mut members: Vec<ObjectId> = Vec::new();
                    let groups = wing.groups.borrow().clone();
                    for group in &groups {
                        let mut member = mission.label_objects.first(group.member_label.get().id);
                        while let Some(node) = member {
                            members.push(node.value());
                            member = node.next();
                        }
                    }
                    let group_index = base.groups.pick();
                    if !members.is_empty() && group_index != -1 {
                        let mut ships: Vec<Rc<dyn NpcDirectives>> = members
                            .iter()
                            .map(|member| self.require_ship(*member) as Rc<dyn NpcDirectives>)
                            .collect();
                        let formation = base.groups.base.borrow()[group_index as usize]
                            .0
                            .formation
                            .borrow()
                            .clone()
                            .expect("The ship group has no formation.");
                        NpcGroups::form_ships(&mut ships, &formation, false);
                    } else {
                        NpcGroups::break_formation(&(ship.clone() as Rc<dyn NpcDirectives>));
                    }
                }
                let launched: Rc<dyn ControllerMessage> =
                    Rc::new_cyclic(|this| EncounterLaunchedMessage {
                        this: this.clone(),
                        base: ControllerMessageBase::new(),
                        wings: vec![wing.id.get().id],
                    });
                Controllers::send_message(mission.id, &launched);
                wing.ships_joined.set(0);
            }
            return;
        }
    }
    fn remove_from_groups(&self, ship: ObjectId) {
        let wings = self.mission_base().random_encounters.borrow().clone();
        for wing in wings {
            let groups = wing.groups.borrow().clone();
            for (index, group) in groups.iter().enumerate() {
                let position = group.ships.borrow().iter().position(|entry| *entry == ship);
                if let Some(position) = position {
                    group.ships.borrow_mut().remove(position);
                    if group.ships.borrow().is_empty() {
                        wing.groups.borrow_mut().remove(index);
                    }
                    break;
                }
            }
            if wing.groups.borrow().is_empty() {
                wing.groups.borrow_mut().clear();
                wing.next_group.set(0);
            }
        }
    }
    fn find_group_ship(&self, label: &str) -> Option<Rc<NpcShip>> {
        let wings = self.mission_base().random_encounters.borrow().clone();
        for wing in wings {
            let groups = wing.groups.borrow().clone();
            for group in groups {
                if !eq_ignore_case(&group.label.get().get_string(), label) {
                    continue;
                }
                let ships = group.ships.borrow().clone();
                for id in ships {
                    let npc_ships: Vec<Rc<NpcShip>> = self
                        .mission_base()
                        .npc_ships
                        .borrow()
                        .values()
                        .cloned()
                        .collect();
                    for npc in npc_ships {
                        if npc.controlled_object_base().id.get() == id {
                            if MissionBase::is_leader(&npc) {
                                return Some(npc);
                            }
                            break;
                        }
                    }
                }
            }
        }
        None
    }
    fn require_ship(&self, ship: ObjectId) -> Rc<NpcShip> {
        self.find_ship(ship)
            .expect("The mission has no NPC ship of this id.")
    }
    fn require_ship_nickname(&self, nickname: &str) -> Rc<NpcShip> {
        self.find_ship_nickname(nickname)
            .unwrap_or_else(|| panic!("The mission has no NPC ship {}.", nickname))
    }
    fn find_mission_ship(&self, nickname: &str) -> Option<Rc<dyn MissionShip>> {
        let formations = self.mission_base().formations.borrow().clone();
        for formation in formations {
            let ships = formation.ships.borrow().clone();
            for ship in ships {
                if eq_ignore_case(&ship.nickname(), nickname) {
                    return Some(ship);
                }
            }
        }
        None
    }
    fn find_solar(&self, nickname: &str) -> Option<Rc<dyn MissionSolar>> {
        let solars = self.mission_base().solars.borrow().clone();
        solars
            .into_iter()
            .find(|solar| eq_ignore_case(&solar.name(), nickname))
    }
    fn find_costume(&self, nickname: &str) -> Option<Costume> {
        if let Some(ship) = self.find_mission_ship(nickname) {
            let npc = self
                .mission_base()
                .npcs
                .borrow()
                .get(&ship.mission_ship_base().npc_nickname.get().id)
                .cloned();
            return npc.map(|npc| npc.costume.borrow().clone());
        }
        self.find_solar(nickname)
            .map(|solar| solar.mission_solar_base().costume.borrow().clone())
    }
    fn find_ship(&self, ship: ObjectId) -> Option<Rc<NpcShip>> {
        self.mission_base().npc_ships.borrow().get(&ship).cloned()
    }
    fn find_ship_nickname(&self, nickname: &str) -> Option<Rc<NpcShip>> {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_some()
            && self.required_owner_player().ship.borrow().is_some()
        {
            let npc_ships: Vec<Rc<NpcShip>> =
                mission.npc_ships.borrow().values().cloned().collect();
            for npc in npc_ships {
                if eq_ignore_case(&npc.controlled_object_base().nickname, nickname) {
                    return Some(npc);
                }
            }
        }
        self.find_formation_ship(nickname)
    }
    fn find_mission_formation(&self, nickname: &str) -> Option<Rc<MissionFormation>> {
        let formations = self.mission_base().formations.borrow().clone();
        for formation in formations {
            if eq_ignore_case(&formation.nickname(), nickname) {
                return Some(formation);
            }
            let found = formation
                .ships
                .borrow()
                .iter()
                .any(|ship| eq_ignore_case(&ship.nickname(), nickname));
            if found {
                return Some(formation);
            }
        }
        None
    }
    fn find_formation_ship(&self, nickname: &str) -> Option<Rc<NpcShip>> {
        let formations = self.mission_base().formations.borrow().clone();
        for formation in formations {
            if !eq_ignore_case(&formation.nickname(), nickname) {
                continue;
            }
            let ships = formation.ships.borrow().clone();
            for ship in ships {
                let ship_nickname = ship.nickname();
                let npc_ships: Vec<Rc<NpcShip>> = self
                    .mission_base()
                    .npc_ships
                    .borrow()
                    .values()
                    .cloned()
                    .collect();
                for npc in npc_ships {
                    if eq_ignore_case(&npc.controlled_object_base().nickname, &ship_nickname) {
                        if MissionBase::is_leader(&npc) {
                            return Some(npc);
                        }
                        break;
                    }
                }
            }
        }
        self.find_group_ship(nickname)
    }
    fn find_ship_id(&self, nickname: &str) -> ObjectId {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none()
            || self.required_owner_player().ship.borrow().is_none()
        {
            return ObjectId::none();
        }
        if eq_ignore_case(nickname, PlayerShip::SCRIPT_NICKNAME) {
            return self.required_owner_player().required_ship().get_id();
        }
        self.find_ship_nickname(nickname)
            .map_or(ObjectId::none(), |npc| npc.get_id())
    }
    fn find_solar_solar(&self, solar: ObjectId) -> Option<Rc<dyn MissionSolar>> {
        let solars = self.mission_base().solars.borrow().clone();
        solars
            .into_iter()
            .find(|entry| entry.mission_solar_base().id.get() == solar)
    }
    fn find_solar_id(&self, nickname: &str) -> ObjectId {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none()
            || self.required_owner_player().ship.borrow().is_none()
        {
            return ObjectId::none();
        }
        let mut id = ObjectId::none();
        let solars = mission.solars.borrow().clone();
        for solar in solars {
            if solar.name() == nickname {
                id = solar.mission_solar_base().id.get();
                break;
            }
        }
        if !id.is_valid() {
            id = ObjectId::from_nickname(Some(nickname));
            if !ShipAttitudes::is_solar(id) {
                id = ObjectId::none();
            }
        }
        id
    }
    fn find_loot(&self, loot: ObjectId) -> Option<Rc<dyn MissionLoot>> {
        let loots = self.mission_base().loots.borrow().clone();
        loots
            .into_iter()
            .find(|entry| entry.mission_loot_base().id.get() == loot)
    }
    fn find_loot_id(&self, nickname: &str) -> ObjectId {
        let loots = self.mission_base().loots.borrow().clone();
        for loot in loots {
            if loot.name() == nickname {
                return loot.mission_loot_base().id.get();
            }
        }
        ObjectId::none()
    }
    fn find_object_id(&self, name: &str) -> ObjectId {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none()
            || self.required_owner_player().ship.borrow().is_none()
        {
            return ObjectId::none();
        }
        let mut object_id = self.find_ship_id(name);
        if !object_id.is_valid() {
            object_id = self.find_loot_id(name);
        }
        if !object_id.is_valid() {
            object_id = self.find_solar_id(name);
        }
        object_id
    }
    fn get_object_name(&self, object_id: ObjectId) -> String {
        let mut name = String::new();
        if let Some(ship) = self.find_ship(object_id) {
            name = NameLimits::cut(
                Some(&ship.controlled_object_base().nickname),
                NameLimits::NICKNAME,
            )
            .unwrap_or_default();
        } else if let Some(solar) = self.find_solar_solar(object_id) {
            name = solar.name();
        } else if ContentPlayer::find(self.mission_base().owner_client.get()).is_some() {
            let ship = self.required_owner_player().ship.borrow().clone();
            if ship.is_some_and(|ship| object_id == ship.controlled_object_base().id.get()) {
                name = PlayerShip::SCRIPT_NICKNAME.to_string();
            } else if let Some(loot) = self.find_loot(object_id) {
                name = loot.name();
            }
        }
        name
    }
    fn is_docked_client(&self, id: ClientId) -> bool {
        self.mission_base().docked_clients.borrow().contains(&id)
    }
    fn spawn_formation(&self, formation: &Rc<MissionFormation>) {
        let mission = self.mission_base();
        let owner_client = mission.owner_client.get();
        let mut leader = formation.transform.get();
        let mut created: Vec<Rc<NpcShipInfo>> = Vec::new();
        let ships = formation.ships.borrow().clone();
        for (ship_index, ship) in ships.iter().enumerate() {
            let ship_base = ship.mission_ship_base();
            let npc = mission
                .npcs
                .borrow()
                .get(&ship_base.npc_nickname.get().id)
                .cloned();
            let Some(npc) = npc else {
                continue;
            };
            let info = NpcShipInfo::new();
            created.push(info.clone());
            let name = NpcReputationInfo::new();
            let reputation = &info.base.base.reputation;
            if ship_base.random_name.get() {
                let voice = if npc.voice.get() != 0 {
                    VoiceProperties::find_voice(npc.voice.get())
                } else {
                    None
                };
                if voice
                    .as_ref()
                    .is_some_and(|voice| voice.has(VoiceFlags::Male))
                {
                    name.gender.set(Gender::Male);
                } else if voice
                    .as_ref()
                    .is_some_and(|voice| voice.has(VoiceFlags::Female))
                {
                    name.gender.set(Gender::Female);
                } else {
                    NpcNames::pick_gender(npc.affiliation.get(), &name);
                }
                NpcNames::create(npc.affiliation.get(), NpcNameInfo::new(), &name, false);
                reputation.release();
                let mut object = reputation.object.borrow().clone();
                NpcReputation::create(&name, &mut object);
                *reputation.object.borrow_mut() = object;
            } else {
                reputation.release();
                let mut object = reputation.object.borrow().clone();
                NpcReputation::create_npc(&npc, &mut object);
                *reputation.object.borrow_mut() = object;
            }
            info.set_nickname(ship.nickname());
            let archetype = NpcShipArchetype::find(
                npc.npc_ship_archetype.get().id,
                &mission.npc_ship_archetypes.borrow(),
            );
            if let Some(archetype) = archetype {
                NpcShipInfo::apply_archetype(&info, Some(&archetype), None, None);
            } else if !NpcShipInfo::set_archetype(&info, npc.npc_ship_archetype.get().id) {
                let last = created.last().cloned().expect("Index was out of range.");
                last.delete();
                created.pop();
                continue;
            }
            info.voice.set(npc.voice.get());
            *info.costume.borrow_mut() = npc.costume.borrow().clone();
            let head = npc.costume.borrow().head;
            if (NicknameId::is_null(head) || NicknameId::is_null(npc.voice.get()))
                && let Some(properties) = FactionProperties::find(npc.affiliation.get())
            {
                if NicknameId::is_null(head) {
                    let mut costume = info.costume.borrow().clone();
                    properties.pick_costume(name.gender.get(), &mut costume);
                    *info.costume.borrow_mut() = costume;
                }
                if NicknameId::is_null(npc.voice.get()) {
                    let mut voice = info.voice.get();
                    properties.pick_voice(VoiceFlags(name.gender.get() as i32 as u32), &mut voice);
                    info.voice.set(voice);
                }
            }
            let mut transform = Transform::identity();
            if !formation.relative_position.get() {
                transform = formation.transform.get();
            } else {
                let mut origin = Transform::identity();
                let relative_object = formation.relative_object();
                if eq_ignore_case(&relative_object, PlayerShip::SCRIPT_NICKNAME) {
                    if ContentPlayer::find(owner_client).is_some() {
                        let player_ship = self.required_owner_player().ship.borrow().clone();
                        if let Some(player_ship) = player_ship {
                            origin.translation = player_ship.get_position();
                            origin.orientation = player_ship.get_orientation();
                        }
                    }
                } else if let Some(relative_ship) = self.find_ship_nickname(&relative_object) {
                    origin.translation = relative_ship.get_position();
                    origin.orientation = relative_ship.get_orientation();
                }
                if !formation.has_orientation.get() {
                    SpaceGeometry::get_random_placement(
                        origin,
                        formation.relative_angle.get(),
                        formation.relative_distance.get(),
                        &mut transform,
                    );
                } else {
                    let angle = formation.relative_angle.get() as f64;
                    let distance = formation.relative_distance.get() as f64;
                    let offset = Vector::new(
                        (angle.cos() * distance) as f32,
                        0.0,
                        (-(angle.sin() * distance)) as f32,
                    );
                    transform.translation = origin.rotate_translate(offset);
                }
            }
            if ContentPlayer::find(owner_client).is_some() {
                let system = self.required_owner_player().get_system();
                if let Some(system) = system
                    && ship_base.radius.get() > 0.0
                {
                    let mut empty = true;
                    SpaceObjects::is_position_empty(
                        system.get_id(),
                        transform.translation,
                        ship_base.radius.get(),
                        &mut empty,
                    );
                    if !empty {
                        let mut translation = transform.translation;
                        SpaceObjects::get_empty_position(
                            system.get_id(),
                            transform,
                            ship_base.radius.get(),
                            ship_base.radius.get(),
                            MissionBase::NEAR_PLACE_POSITION,
                            &mut translation,
                        );
                        transform.translation = translation;
                    }
                }
            }
            if ship_index == 0 {
                leader.translation = transform.translation;
                leader.orientation = transform.orientation;
            }
            info.position.set(transform.translation);
            info.orientation.set(transform.orientation);
            info.creation_type.set(NpcCreationType::Mission);
            info.base.controller.set(mission.id);
            let labels = ship_base.labels.borrow().clone();
            info.labels.borrow_mut().clear();
            info.labels.borrow_mut().extend(labels);
            info.dock_index.set(formation.arrival_index.get());
            let cargo = ship_base.cargo.borrow().clone();
            info.cargo.borrow_mut().clear();
            info.cargo.borrow_mut().extend(cargo);
            info.base.priority.set(ship_base.object_list_priority.get());
            info.base.base.hit_points.set(ship_base.hit_points.get());
            if let Some(record) = self.find_mission_ship(&info.nickname()) {
                record
                    .mission_ship_base()
                    .jumper
                    .set(ship_base.jumper.get());
            }
            let objectives = mission
                .object_lists
                .borrow()
                .get(&ship_base.initial_objectives.get().id)
                .cloned();
            if let Some(objectives) = objectives {
                info.base.directives.copy_from(&objectives);
            }
            let behaviors = mission
                .meta_behaviors
                .borrow()
                .get(&ship_base.initial_meta_behavior.get().id)
                .cloned();
            if let Some(behaviors) = behaviors {
                info.base.directives.base.borrow_mut().clear();
                *info.behavior.borrow_mut() = Some(behaviors[0].meta_behavior_info_rc());
            }
        }
        let mut failed = false;
        if !formation.formation.get().is_empty() {
            if let Some(shape) = Formation::find(formation.formation.get().id) {
                NpcGroups::form_up_ships(&created, Some(shape), leader);
            } else {
                failed = true;
            }
        }
        let mut arrival_object_id = formation.arrival_object_id.get();
        let arrival_object = formation.arrival_object();
        if !arrival_object.is_empty() {
            arrival_object_id = self.find_solar_id(&arrival_object);
        }
        let mut formation_system = formation.system.borrow().clone();
        if formation_system.is_none() && ContentPlayer::find(owner_client).is_some() {
            formation_system = self.required_owner_player().get_system();
        }
        if let Some(formation_system) = formation_system
            && !failed
        {
            formation_system.create_ships(&created, arrival_object_id, None);
        }
        for created_info in &created {
            created_info.delete();
        }
    }
    fn spawn_solar(&self, solar: &Rc<dyn MissionSolar>) {
        let mission = self.mission_base();
        let owner_client = mission.owner_client.get();
        if ContentPlayer::find(owner_client).is_none() {
            return;
        }
        let Some(system) = self.required_owner_player().get_system() else {
            return;
        };
        let solar_base = solar.mission_solar_base();
        let info = SpaceObjectsSolarInfo::new();
        *info.nickname.borrow_mut() = solar.name();
        let nickname = info.nickname.borrow().clone();
        solar_base.id.set(ObjectId::from_nickname(Some(&nickname)));
        if ServerSpace::get_live_object(solar_base.id.get()).is_some() {
            return;
        }
        info.archetype_id.set(solar_base.archetype.get());
        info.system.set(system.get_id());
        let mut position = solar_base.transform.get().translation;
        if solar_base.radius.get() > 0.0 {
            let mut empty = true;
            SpaceObjects::is_position_empty(
                system.get_id(),
                solar_base.transform.get().translation,
                solar_base.radius.get(),
                &mut empty,
            );
            if !empty {
                SpaceObjects::get_empty_position(
                    system.get_id(),
                    solar_base.transform.get(),
                    solar_base.radius.get(),
                    solar_base.radius.get(),
                    MissionBase::NEAR_PLACE_POSITION,
                    &mut position,
                );
            }
        }
        info.position.set(position);
        info.orientation.set(solar_base.transform.get().orientation);
        info.loadout.set(solar_base.loadout.get());
        info.base_2.set(solar_base.base_2.get());
        info.voice_id.set(solar_base.voice.get());
        info.visit.set(solar_base.visit.get());
        *info.costume.borrow_mut() = solar_base.costume.borrow().clone();
        let mut vibe = info.vibe.get();
        Reputations::alloc(&mut vibe, &solar_base.text, &FormattedText::new());
        info.vibe.set(vibe);
        Reputations::set_affiliation(info.vibe.get(), solar_base.faction.get());
        let head = solar_base.costume.borrow().head;
        if (NicknameId::is_null(head) || NicknameId::is_null(solar_base.voice.get()))
            && let Some(properties) = FactionProperties::find(solar_base.faction.get())
        {
            let mut gender = Gender::None;
            properties.pick_gender(&mut gender);
            if NicknameId::is_null(head) {
                let mut costume = info.costume.borrow().clone();
                properties.pick_costume(gender, &mut costume);
                *info.costume.borrow_mut() = costume;
            }
            if NicknameId::is_null(solar_base.voice.get()) {
                let mut voice = info.voice_id.get();
                properties.pick_voice(VoiceFlags(gender as i32 as u32), &mut voice);
                info.voice_id.set(voice);
            }
        }
        let mut id = solar_base.id.get();
        let solar_created = SpaceObjects::create_solar(&mut id, &info);
        solar_base.id.set(id);
        if !solar_created {
            return;
        }
        let parameters = ShipAiSetPersonalityParameters::new();
        parameters.state_graph.set(StateGraphs::get_state_graph(
            Some("NOTHING"),
            StateGraphsGraphType::Leader,
        ));
        *parameters.directive_callback.borrow_mut() = None;
        *parameters.content_callback.borrow_mut() = None;
        if solar_base.has_pilot.get() {
            parameters.personality_valid.set(true);
            parameters.personality.copy_from(&solar_base.personality);
        }
        let operation: Rc<dyn ShipAiOperation> = parameters;
        ShipAi::submit_state(solar_base.id.get(), &operation);
        solar_base.state.set(MissionSolarState::InSpace);
        let labels = solar_base.labels.borrow().clone();
        for label in labels {
            mission.label_objects.add(label, solar_base.id.get());
        }
        let invulnerables = mission.invulnerables.borrow().clone();
        MissionBase::apply_invulnerable(&invulnerables, &solar.name(), solar_base.id.get());
        let decloaked = mission.decloaked_objects.borrow().clone();
        MissionBase::apply_decloaked(&decloaked, &solar.name(), solar_base.id.get());
        let marked = mission.marked_objects.borrow().contains(&solar.name());
        if marked {
            Player::mark_object(owner_client, solar_base.id.get(), true);
        }
        system.add_solar(solar_base.id.get());
    }
    fn spawn_loot(&self, loot: &Rc<dyn MissionLoot>) {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none()
            || self.required_owner_player().get_system().is_none()
        {
            return;
        }
        let loot_base = loot.mission_loot_base();
        loot_base.loot.system.set(self.owner_system().get_id());
        loot_base.loot.can_ai_tractor.set(false);
        loot_base
            .loot
            .is_mission_loot
            .set(loot_base.is_mission_loot.get());
        if loot_base.relative_position.get() {
            let object_id = self.find_object_id(&loot.relative_object());
            if !object_id.is_valid() {
                return;
            }
            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            if !SpaceObjects::get_location_orientation(object_id, &mut position, &mut orientation) {
                return;
            }
            loot_base
                .loot
                .position
                .set(position + loot_base.relative_offset.get());
        }
        let mut id = loot_base.id.get();
        let loot_created = SpaceObjects::create_loot(&mut id, &loot_base.loot);
        loot_base.id.set(id);
        if !loot_created {
            return;
        }
        let labels = loot_base.labels.borrow().clone();
        for label in labels {
            mission.label_objects.add(label, loot_base.id.get());
        }
        let invulnerables = mission.invulnerables.borrow().clone();
        MissionBase::apply_invulnerable(&invulnerables, &loot.name(), loot_base.id.get());
    }
    fn reset_solars(&self) {
        let solars = self.mission_base().solars.borrow().clone();
        for solar in &solars {
            solar
                .mission_solar_base()
                .state
                .set(MissionSolarState::NotMade);
        }
        if let Some(system) = self.required_owner_player().get_system() {
            system.destroy_solars();
        }
    }
    fn spawn_solar_nickname_transform(&self, nickname: &str, transform: Option<Transform>) {
        let solars = self.mission_base().solars.borrow().clone();
        for solar in &solars {
            if !eq_ignore_case(&solar.name(), nickname) {
                continue;
            }
            let solar_base = solar.mission_solar_base();
            let saved = solar_base.transform.get();
            if let Some(place) = transform {
                let mut current = solar_base.transform.get();
                current.translation = place.translation;
                current.orientation = place.orientation;
                solar_base.transform.set(current);
            }
            self.spawn_solar(solar);
            let mut current = solar_base.transform.get();
            current.translation = saved.translation;
            current.orientation = saved.orientation;
            solar_base.transform.set(current);
        }
    }
    fn set_route_objectives(
        &self,
        system: &Rc<SystemInfo>,
        path: &[Rc<GuideWaypoint>],
        objectives: &Rc<dyn ObjectiveList>,
        settings: RouteObjectiveSettings,
        target: ObjectId,
        after_first: bool,
    ) -> bool {
        mission_set_route_objectives(
            self,
            system,
            path,
            objectives,
            settings,
            target,
            after_first,
        )
    }
}

pub fn mission_get_mission_system<This: Mission + ?Sized>(this: &This) -> SystemId {
    let _ = this;
    SystemId::default()
}

pub fn mission_get_jump_pref<This: Mission + ?Sized>(this: &This) -> ConnectionType {
    let _ = this;
    ConnectionType::Any
}

pub fn mission_fail_on_ship_lost<This: Mission + ?Sized>(this: &This) -> bool {
    let _ = this;
    true
}

pub fn mission_on_ship_system_enter<This: Mission + ?Sized>(
    this: &This,
    message: &Rc<ShipSystemEnterMessage>,
) {
    let _ = (this, message);
}

pub fn mission_destruct<This: Mission + ?Sized>(this: &This) {
    let mission = this.mission_base();
    mission.random_encounters.borrow_mut().clear();
    while let Some(player) = this.first_player() {
        this.remove_player_id(player.id);
    }
    let jumpers = mission.jumpers.borrow().clone();
    for owned in jumpers {
        let object = owned.object.borrow().clone();
        if let Some(object) = object
            && owned.follow_stage.get() != MissionFollowStage::NotJumping
        {
            object.delete();
            *owned.object.borrow_mut() = None;
            owned.follow_stage.set(MissionFollowStage::NotJumping);
        }
    }
    let stored_formations = mission.stored_formations.borrow().clone();
    for formation in stored_formations {
        formation.delete();
    }
    let behaviors: Vec<u32> = mission.meta_behaviors.borrow().keys().copied().collect();
    for key in behaviors {
        if let Some(list) = mission.meta_behaviors.borrow_mut().get_mut(&key) {
            list.clear();
        }
    }
    let objects: Vec<Rc<DirectiveList>> = mission.object_lists.borrow().values().cloned().collect();
    for list in objects {
        list.base.borrow_mut().clear();
    }
    let solars = mission.solars.borrow().clone();
    for solar in solars {
        solar.delete();
    }
    let formations = mission.formations.borrow().clone();
    for formation in formations {
        formation.delete();
    }
    let encounters = mission.stored_encounters.borrow().clone();
    for encounter in encounters {
        encounter.delete();
    }
    mission.mission_offer.delete();
    mission.mission_title.delete();
    content_object_destruct(this);
}

pub fn mission_handle_message<This: Mission + ?Sized>(
    this: &This,
    message: &Rc<dyn ControllerMessage>,
) {
    let mission = this.mission_base();
    if mission.destroyed.get() {
        return;
    }
    if !mission.ended.get() {
        this.on_message(message);
    }
    if mission.ended.get() {
        Controllers::destroy(mission.id);
        mission.destroyed.set(true);
    }
}

pub fn mission_on_message<This: Mission + ?Sized>(
    this: &This,
    message: &Rc<dyn ControllerMessage>,
) {
    let mission = this.mission_base();
    if ContentPlayer::find(mission.owner_client.get()).is_none() {
        return;
    }
    let logout = message_as::<LogoutMessage>(message);
    let removed = message_as::<GroupMemberRemovedMessage>(message);
    if logout.is_none() && removed.is_none() {
        this.update_wings(message);
    }
    if let Some(joined) = message_as::<GroupMemberAddedMessage>(message) {
        let client = joined.base.client.get();
        if ContentPlayer::find(mission.owner_client.get()).is_some()
            && this.required_owner_player().is_group_member(client)
        {
            ContentPlayer::require(client).set_mission(
                mission.id,
                mission.owner_client.get(),
                false,
                StringId::None,
            );
        }
    } else if logout.is_some() || removed.is_some() {
        let client = match (&logout, &removed) {
            (Some(logout), _) => logout.base.client.get(),
            (_, Some(removed)) => removed.base.client.get(),
            _ => unreachable!(),
        };
        this.remove_player_id(client);
        MissionBase::erase_client(&mut mission.docked_clients.borrow_mut(), client);
        this.on_player_left(client);
    } else if let Some(save_data) = message_as::<WriteSaveMessage>(message) {
        if ContentPlayer::find(mission.owner_client.get()).is_some()
            && save_data.client == mission.owner_client.get()
            && GameApi::single_player()
            && !mission.at_save_point.get()
        {
            if this.required_owner_player().ship.borrow().is_some() {
                this.store_objects();
            }
            let mut file = std::mem::take(&mut *save_data.file.borrow_mut());
            this.save(&mut file);
            this.save_random_encounters(&mut file);
            *save_data.file.borrow_mut() = file;
        }
    } else if let Some(load_data) = message_as::<CharacterLoadedMessage>(message) {
        if ContentPlayer::find(mission.owner_client.get()).is_some()
            && load_data.client == mission.owner_client.get()
        {
            let mut ini = load_data.ini.borrow_mut();
            let state = ini.position();
            ini.reset();
            this.load(&mut ini);
            ini.set_position(state);
        }
    } else if let Some(launch) = message_as::<PlayerLaunchMessage>(message) {
        if GameApi::single_player() && launch.client.get() == mission.owner_client.get() {
            let names = mission.stored_solars.borrow().clone();
            for name in names {
                this.spawn_solar_nickname_transform(&name, None);
            }
            mission.stored_solars.borrow_mut().clear();
        }
    } else if let Some(heartbeat) = message_as::<HeartbeatMessage>(message) {
        this.update_jumpers(heartbeat.seconds);
    } else if let Some(jumped) = message_as::<ShipJumpedMessage>(message) {
        this.on_jump_gate(jumped.ship.get());
    } else if message_as::<JumpInCompleteMessage>(message).is_some() {
        if mission.jumpers_waiting.get() {
            mission.jump_in_timer.set(0.0);
        }
    } else if let Some(docked) = message_as::<DockedMessage>(message) {
        if let Some(player) = ContentPlayer::find_by_ship(docked.ship.get()) {
            mission.docked_clients.borrow_mut().push(player.client);
        }
    } else if let Some(launched) = message_as::<PlayerLaunchedMessage>(message) {
        MissionBase::erase_client(
            &mut mission.docked_clients.borrow_mut(),
            launched.client.get(),
        );
        this.on_launch(&launched);
    } else if let Some(abort) = message_as::<AbortMissionMessage>(message) {
        if abort.base.client.get() == mission.owner_client.get()
            && ContentPlayer::find(mission.owner_client.get()).is_some()
            && this.required_owner_player().mission.get() == mission.id
        {
            this.fail();
        }
    } else if let Some(destroyed) = message_as::<ShipDestroyedMessage>(message) {
        if GameApi::single_player() && destroyed.client.get() == mission.owner_client.get() {
            this.store_objects();
        }
    } else if let Some(enter) = message_as::<SystemEnterMessage>(message) {
        this.on_player_jumped(&enter);
    } else if let Some(destroyed) = message_as::<ObjectDestroyedMessage>(message) {
        this.on_object_destroyed(&destroyed);
    } else if message_as::<ShipTargetMessage>(message).is_some() {
        this.fail();
    } else if let Some(created) = message_as::<NpcCreatedMessage>(message) {
        this.on_npc_created(&created.ship);
    } else if let Some(new_leader) = message_as::<NewLeaderMessage>(message) {
        this.on_new_leader(&new_leader.ships);
    }
    if ContentPlayer::find(mission.owner_client.get()).is_some()
        && this.required_owner_player().mission.get() == mission.id
    {
        this.update_objective_resend(message);
    }
}

pub fn mission_update_objective_resend<This: Mission + ?Sized>(
    this: &This,
    message: &Rc<dyn ControllerMessage>,
) {
    let mission = this.mission_base();
    if let Some(exit) = message_as::<BaseExitMessage>(message) {
        if exit.base.base.client.get() == mission.owner_client.get()
            && mission.owner_client.get() != ClientId::default()
        {
            ContentModule::current().resend_objectives.set(false);
        }
    } else if let Some(heartbeat) = message_as::<HeartbeatMessage>(message) {
        if ContentModule::current().resend_objectives.get() {
            mission
                .resend_timer
                .set(mission.resend_timer.get() + heartbeat.seconds);
            if mission.resend_timer.get() >= MissionBase::OBJECTIVE_RESEND_TIME {
                let players: Vec<ClientId> = mission.players.borrow().keys().copied().collect();
                for key in players {
                    if let Some(player) = this.find_player(key) {
                        player.set_resending(true);
                        player.send_objectives();
                        player.set_resending(false);
                    }
                }
            }
        }
    } else if let Some(launched) = message_as::<PlayerLaunchedMessage>(message)
        && launched.client.get() == mission.owner_client.get()
        && mission.owner_client.get() != ClientId::default()
    {
        ContentModule::current().resend_objectives.set(true);
    }
}

pub fn mission_set_client<This: Mission + ?Sized>(this: &This, client: ClientId) {
    let mission = this.mission_base();
    mission.owner_client.set(client);
    *mission.owner_player.borrow_mut() = ContentPlayer::find(client);
}

pub fn mission_end_mission<This: Mission + ?Sized>(this: &This) {
    let mission = this.mission_base();
    while let Some(player) = this.first_player() {
        this.remove_player_id(player.id);
    }
    mission.mission_title.clear();
    mission.mission_offer.clear();
    mission.npcs.borrow_mut().clear();
    mission.npc_ships.borrow_mut().clear();
    let formations = mission.formations.borrow().clone();
    for formation in formations {
        formation.delete();
    }
    mission.formations.borrow_mut().clear();
    let objects: Vec<Rc<DirectiveList>> = mission.object_lists.borrow().values().cloned().collect();
    for list in objects {
        list.base.borrow_mut().clear();
    }
    mission.object_lists.borrow_mut().clear();
    let behaviors: Vec<u32> = mission.meta_behaviors.borrow().keys().copied().collect();
    for key in behaviors {
        if let Some(list) = mission.meta_behaviors.borrow_mut().get_mut(&key) {
            list.clear();
        }
    }
    mission.meta_behaviors.borrow_mut().clear();
    let solars = mission.solars.borrow().clone();
    for solar in solars {
        solar.delete();
    }
    mission.solars.borrow_mut().clear();
    mission.random_encounters.borrow_mut().clear();
    mission.ended.set(true);
}

pub fn mission_succeed<This: Mission + ?Sized>(this: &This) {
    let mission = this.mission_base();
    let Some(owner) = ContentPlayer::find(mission.owner_client.get()) else {
        this.end_mission();
        return;
    };
    owner.reward_group(((mission.reward.get() as u32) / owner.get_group_size()) as i32);
    let players: Vec<Rc<MissionPlayer>> = mission.players.borrow().values().cloned().collect();
    for player in players {
        player.clear_objectives();
        player.send_objectives();
    }
    this.end_mission();
    owner.end_mission(VisitedMissionState::Succeeded, true);
}

pub fn mission_fail<This: Mission + ?Sized>(this: &This) {
    let mission = this.mission_base();
    let players: Vec<Rc<MissionPlayer>> = mission.players.borrow().values().cloned().collect();
    for player in players {
        player.clear_objectives();
        player.send_objectives();
    }
    let owner = ContentPlayer::find(mission.owner_client.get());
    match owner {
        Some(owner) if owner.mission.get() == mission.id => {
            this.end_mission();
            owner.end_mission(VisitedMissionState::Failed, true);
        }
        _ => this.end_mission(),
    }
}

pub fn mission_get_player<This: Mission + ?Sized>(
    this: &This,
    id: ClientId,
) -> Option<Rc<MissionPlayer>> {
    let mission = this.mission_base();
    let existing = mission.players.borrow().get(&id).cloned();
    if existing.is_some() {
        return existing;
    }
    let record = ContentPlayer::find(id);
    match record {
        None => return None,
        Some(record) if !GameApi::single_player() && record.get_system().is_none() => return None,
        _ => {}
    }
    let player = MissionPlayer::new(id, Some(this.mission_rc()));
    mission
        .players
        .borrow_mut()
        .entry(id)
        .or_insert_with(|| player.clone());
    Some(player)
}

pub fn mission_find_player<This: Mission + ?Sized>(
    this: &This,
    id: ClientId,
) -> Option<Rc<MissionPlayer>> {
    this.mission_base().players.borrow().get(&id).cloned()
}

pub fn mission_first_player<This: Mission + ?Sized>(this: &This) -> Option<Rc<MissionPlayer>> {
    this.mission_base()
        .players
        .borrow()
        .values()
        .next()
        .cloned()
}

pub fn mission_emove_player_id<This: Mission + ?Sized>(this: &This, id: ClientId) {
    let player = this.find_player(id);
    this.remove_player(player.as_ref());
}

pub fn mission_emove_player<This: Mission + ?Sized>(
    this: &This,
    player: Option<&Rc<MissionPlayer>>,
) {
    let Some(player) = player else {
        return;
    };
    player.objectives.delete_all();
    player.send_objectives();
    this.mission_base().players.borrow_mut().remove(&player.id);
    player.delete();
}

pub fn mission_ead_ini<This: Mission + ?Sized>(this: &This, ini: &mut IniReader) {
    let mission = this.mission_base();
    ini.reset();
    mission.mission_title.clear();
    mission.mission_offer.clear();
    while ini.read_header() {
        if ini.is_header("MsnLoot") {
            let loot: Rc<dyn MissionLoot> = MissionLootBase::new_rc();
            mission.loots.borrow_mut().push(loot.clone());
            let base = loot.mission_loot_base();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    loot.set_name(ini.get_string(0));
                    let name = loot.name();
                    base.labels
                        .borrow_mut()
                        .push(NicknameId::create(Some(&name)));
                } else if ini.is_value("archetype") {
                    let archetype =
                        NameLimits::cut(Some(&ini.get_string(0)), NameLimits::LONG_NAME)
                            .unwrap_or_default();
                    let mut archetype_id = base.loot.archetype_id.get();
                    GameApi::get_equipment_id(&mut archetype_id, Some(&archetype));
                    base.loot.archetype_id.set(archetype_id);
                } else if ini.is_value("string_id") {
                    base.loot.infocard.set(StringId(ini.get_int(0) as u32));
                } else if ini.is_value("position") {
                    base.loot.position.set(MissionBase::read_vector(ini));
                } else if ini.is_value("rel_pos_obj") {
                    loot.set_relative_object(ini.get_string(0));
                    base.relative_position.set(true);
                } else if ini.is_value("rel_pos_offset") {
                    let z = ini.get_number(2) as f32;
                    let y = ini.get_number(1) as f32;
                    let x = ini.get_number(0) as f32;
                    base.relative_offset.set(Vector::new(x, y, z));
                } else if ini.is_value("orientation") {
                    base.loot
                        .orientation
                        .set(Matrix3::from_quaternion(MissionBase::read_quaternion(ini)));
                } else if ini.is_value("velocity") {
                    base.loot.velocity.set(MissionBase::read_vector(ini));
                } else if ini.is_value("angular_velocity") {
                    base.loot
                        .angular_velocity
                        .set(MissionBase::read_vector(ini));
                } else if ini.is_value("equip_amount") {
                    base.loot.count.set(ini.get_int(0) as u32);
                } else if ini.is_value("health") {
                    base.loot.hit_points_fraction.set(ini.get_float(0));
                } else if ini.is_value("label") {
                    base.labels
                        .borrow_mut()
                        .push(NicknameId::create(Some(&ini.get_string(0))));
                } else if ini.is_value("can_jettison") {
                    base.is_mission_loot.set(!ini.get_bool(0));
                }
            }
        } else if ini.is_header("MsnSolar") {
            let solar: Rc<dyn MissionSolar> = MissionSolarBase::new_rc();
            mission.solars.borrow_mut().push(solar.clone());
            let fields = MissionBase::solar_fields();
            while ini.read_value() {
                if ini.is_value("position") {
                    let z = ini.get_number(2) as f32;
                    let y = ini.get_number(1) as f32;
                    let x = ini.get_number(0) as f32;
                    let mut transform = solar.mission_solar_base().transform.get();
                    transform.translation = Vector::new(x, y, z);
                    solar.mission_solar_base().transform.set(transform);
                } else {
                    fields.read(ini, &solar);
                }
            }
        } else if ini.is_header("MsnShip") || ini.is_header("MsnFormation") {
            let formation = MissionFormation::new();
            mission.formations.borrow_mut().push(formation.clone());
            let mut formations = mission.formations.borrow().clone();
            this.read_ship(ini, &formation, &mut formations);
            *mission.formations.borrow_mut() = formations;
        } else if ini.is_header("MsnRandEnc") {
            let encounter = MissionRandomEncounter::new();
            encounter.enabled.set(false);
            while ini.read_value() {
                if ini.is_value("nickname") {
                    encounter.set_name(ini.get_string(0));
                    encounter
                        .id
                        .set(IdString::new_name(Some(&ini.get_string(0))));
                } else if ini.is_value("encounter_type") {
                    MissionBase::create_random_encounter(&encounter, &ini.get_string(0), ini);
                    let parameters = encounter.parameters.borrow().clone();
                    if let Some(parameters) = parameters {
                        let base = parameters.random_encounter_parameters_base();
                        base.labels.borrow_mut().push(encounter.id.get().id);
                        base.labels
                            .borrow_mut()
                            .push(MissionBase::random_encounter_id());
                        base.controller.set(mission.id);
                        *base.player.borrow_mut() = mission.owner_player.borrow().clone();
                    }
                }
            }
            if encounter.parameters.borrow().is_some() {
                mission.random_encounters.borrow_mut().push(encounter);
            }
        } else if ini.is_header("ObjList") {
            let objects = DirectiveList::new();
            let mut nickname = IdString::new();
            NpcDirectiveBase::read_objective_list(ini, &objects, &mut nickname);
            mission
                .object_lists
                .borrow_mut()
                .entry(nickname.get_id())
                .or_insert(objects);
        } else if ini.is_header("MetaBehavior") {
            let mut behaviors: Vec<Rc<dyn MetaBehaviorDefinition>> = Vec::new();
            let mut nickname = IdString::new();
            MetaBehaviorBase::read_definitions(ini, &mut behaviors, &mut nickname);
            mission
                .meta_behaviors
                .borrow_mut()
                .entry(nickname.get_id())
                .or_insert(behaviors);
        } else if ini.is_header("Dialog") {
            ini.read_value();
            if ini.is_value("nickname") {
                let nickname = NicknameId::create(Some(&ini.get_string(0)));
                let dialog = Dialog::new(mission.id);
                dialog.read(ini);
                ContentModule::current()
                    .dialogs
                    .borrow_mut()
                    .entry(nickname)
                    .or_insert(dialog);
            }
        } else if ini.is_header("Mission") {
            while ini.read_value() {
                if ini.is_value("mission_title") {
                    mission
                        .mission_title
                        .begin_mad_lib(StringId(ini.get_int(0) as u32));
                } else if ini.is_value("mission_offer") {
                    mission
                        .mission_offer
                        .begin_mad_lib(StringId(ini.get_int(0) as u32));
                } else if ini.is_value("reward") {
                    mission.reward.set(ini.get_int(0));
                } else if ini.is_value("npc_ship_file") {
                    let mut npc_ini = IniReader::new();
                    ContentData::open_ini(Some(&ini.get_string(0)), &mut npc_ini);
                    NpcShipArchetype::load_all(&mut npc_ini, &mission.npc_ship_archetypes);
                    npc_ini.close();
                }
            }
        } else if ini.is_header("NNObjective") {
            let objectives: Rc<dyn ObjectiveList> = this.required_first_player().objectives.clone();
            MissionObjectiveBase::read_mission_objectives(
                ini,
                Some(&this.mission_rc()),
                &objectives,
            );
        }
    }
}

pub fn mission_set_route_objectives<This: Mission + ?Sized>(
    this: &This,
    system: &Rc<SystemInfo>,
    path: &[Rc<GuideWaypoint>],
    objectives: &Rc<dyn ObjectiveList>,
    settings: RouteObjectiveSettings,
    target: ObjectId,
    after_first: bool,
) -> bool {
    let RouteObjectiveSettings {
        first_ids,
        lane_ids,
        point_ids,
        first_state,
        lane_state,
        point_state,
    } = settings;
    let count = || objectives.objective_list_base().base.borrow().len() as i32;
    let at = |index: i32| objectives.objective_list_base().base.borrow()[index as usize].clone();
    let mut first_nav_index = 0;
    while first_nav_index < count()
        && at(first_nav_index).get_objective_type() != MissionObjectiveType::Object
    {
        first_nav_index += 1;
    }
    let mut nav_end_index = first_nav_index;
    while nav_end_index < count()
        && at(nav_end_index).get_objective_type() == MissionObjectiveType::Object
    {
        nav_end_index += 1;
    }
    if path.is_empty() {
        if first_nav_index == count() {
            return false;
        }
        objectives.delete_range(first_nav_index, nav_end_index);
        return true;
    }
    if first_nav_index != count() {
        let start = &path[0];
        let position = if start.kind.get() == GuideWaypointKind::StraightFlight {
            start.end.get()
        } else {
            start.start.get()
        };
        let objective = mission_object_objective_of(&at(first_nav_index));
        if position.equal(objective.object_objective_base().marker.position.get(), 1.0) {
            return false;
        }
        objectives.delete_range(first_nav_index, nav_end_index);
    }
    let mut insert_index = if after_first && count() > 0 { 1 } else { 0 };
    let mut destination_system = system.get_id();
    if target != ObjectId::none()
        && !SystemPaths::get_jump_destination(system.get_id(), target, &mut destination_system)
    {
        destination_system = system.get_id();
    }
    let mission = this.mission_rc();
    let mut insert_nav_objective = || {
        let objective = ObjectObjectiveBase::new_rc(Some(&mission));
        let inserted: Rc<dyn MissionObjective> = objective.clone();
        objectives
            .objective_list_base()
            .base
            .borrow_mut()
            .insert(insert_index as usize, inserted);
        insert_index += 1;
        objective
    };
    let place_nav_objective = |objective: &Rc<ObjectObjectiveBase>, position: Vector| {
        objective.system.set(destination_system);
        objective.marker.ids_name.set(FormattedStringIds::IDS_SPACE);
        objective.marker.position.set(position);
        objective.marker.system.set(system.get_id());
    };
    for (index, waypoint) in path.iter().enumerate() {
        let objective = insert_nav_objective();
        if waypoint.kind.get() == GuideWaypointKind::TradeLane {
            if index == 0 {
                objective.set_state(first_state);
                objective.mission_objective_base().text_id.set(first_ids);
            } else {
                objective.set_state(lane_state);
                objective.mission_objective_base().text_id.set(lane_ids);
            }
            let mut reputation = -1;
            SpaceObjects::get_reputation(waypoint.start_ring.get(), &mut reputation);
            objective.reputation.set(reputation);
            place_nav_objective(&objective, waypoint.start.get());
            let exit = insert_nav_objective();
            reputation = -1;
            SpaceObjects::get_reputation(waypoint.end_ring.get(), &mut reputation);
            exit.set_state(lane_state);
            exit.mission_objective_base().text_id.set(lane_ids);
            exit.reputation.set(reputation);
            place_nav_objective(&exit, waypoint.end.get());
        } else if waypoint.kind.get() == GuideWaypointKind::StraightFlight {
            let mut reputation = -1;
            if target != ObjectId::none() {
                SpaceObjects::get_reputation(target, &mut reputation);
            }
            objective.set_state(point_state);
            objective.mission_objective_base().text_id.set(point_ids);
            objective.reputation.set(reputation);
            place_nav_objective(&objective, waypoint.end.get());
        }
    }
    true
}

fn mission_guide_behavior_of(behavior: &Rc<dyn MetaBehavior>) -> Rc<dyn GuideBehavior> {
    let any: Rc<dyn Any> = behavior.clone();
    match any.downcast::<DockGuideBehavior>() {
        Ok(dock) => dock,
        Err(any) => match any.downcast::<GotoGuideBehaviorBase>() {
            Ok(goto) => goto,
            Err(_) => panic!("Unable to cast object to type 'GuideBehavior'."),
        },
    }
}

fn mission_object_objective_of(objective: &Rc<dyn MissionObjective>) -> Rc<dyn ObjectObjective> {
    let any: Rc<dyn Any> = objective.clone();
    match any.downcast::<ObjectObjectiveBase>() {
        Ok(object) => object,
        Err(any) => match any.downcast::<ObjectObjective6>() {
            Ok(object) => object,
            Err(_) => panic!("Unable to cast object to type 'ObjectObjective'."),
        },
    }
}

fn owned_npc_ship(owned: &Rc<MissionOwnedObject>) -> Rc<NpcShip> {
    (owned.required_object() as Rc<dyn Any>)
        .downcast::<NpcShip>()
        .expect("Specified cast is not valid.")
}
