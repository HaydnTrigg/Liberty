use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::common::TerminalType;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::directives::DirectiveKey;
use crate::content::directives::LaunchType;
use crate::content::directives::NpcAvoidanceDirective;
use crate::content::directives::NpcBreakFormationDirective;
use crate::content::directives::NpcCancelObjectiveDirective;
use crate::content::directives::NpcDelayDirective;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcDockDirective;
use crate::content::directives::NpcFaceDirective;
use crate::content::directives::NpcFollowObjectDirective;
use crate::content::directives::NpcFollowPlayerDirective;
use crate::content::directives::NpcGotoDirective;
use crate::content::directives::NpcGotoPositionDirective;
use crate::content::directives::NpcGotoShipDirective;
use crate::content::directives::NpcGotoSplineDirective;
use crate::content::directives::NpcGuideDirective;
use crate::content::directives::NpcGuideShipDirective;
use crate::content::directives::NpcIdleDirective;
use crate::content::directives::NpcInstantTradelaneDirective;
use crate::content::directives::NpcLaunchDirective;
use crate::content::directives::NpcMakeNewFormationDirective;
use crate::content::directives::NpcSetLifeTimeDirective;
use crate::content::directives::NpcSetPriorityDirective;
use crate::content::directives::NpcStayInRangeDirective;
use crate::content::directives::NpcStayOutOfRangeDirective;
use crate::content::directives::NpcTractorBeamDirective;
use crate::content::directives::NpcTrailDirective;
use crate::content::directives::NpcWaitForPlayerManeuverDirective;
use crate::content::directives::npc_goto_directive_of;
use crate::server::ShipAi;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiGotoDirective;
use crate::server::ShipAiGuideDirective;
use crate::server::ShipAiOperation;
use crate::server::ShipAiSetZoneBehaviorParameters;
use crate::server::UserZoneType;
use crate::server::ZoneMode;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static NPC_DIRECTIVE_LAUNCH_TYPES: RefCell<Vec<Rc<LaunchType>>> = RefCell::new(vec![
        launch_type("NONE", TerminalType::None),
        launch_type("BERTH", TerminalType::Berth),
        launch_type("PAD", TerminalType::Unnamed),
        launch_type("MOOR_SMALL", TerminalType::MoorSmall),
        launch_type("MOOR_MEDIUM", TerminalType::MoorMedium),
        launch_type("MOOR_LARGE", TerminalType::MoorLarge),
        launch_type("RING", TerminalType::Ring),
        launch_type("JUMP_GATE", TerminalType::Jump),
    ]);
    static NPC_DIRECTIVE_DIRECTIVE_KEYS: RefCell<Vec<Rc<DirectiveKey>>> = RefCell::new(vec![
        directive_key("Avoidance", NpcDirectiveType::Avoidance),
        directive_key("BreakFormation", NpcDirectiveType::BreakFormation),
        directive_key("CancelObjective", NpcDirectiveType::CancelObjective),
        directive_key("Delay", NpcDirectiveType::Delay),
        directive_key("Idle", NpcDirectiveType::Idle),
        directive_key("Dock", NpcDirectiveType::Dock),
        directive_key("InstantTradelane", NpcDirectiveType::InstantTradelane),
        directive_key("Follow", NpcDirectiveType::Follow),
        directive_key("Guide", NpcDirectiveType::Guide),
        directive_key("GuideShip", NpcDirectiveType::GuideShip),
        directive_key("GotoShip", NpcDirectiveType::GotoShip),
        directive_key("GotoSpline", NpcDirectiveType::GotoSpline),
        directive_key("GotoVec", NpcDirectiveType::GotoPosition),
        directive_key("Face", NpcDirectiveType::Face),
        directive_key("Launch", NpcDirectiveType::Launch),
        directive_key("MakeNewFormation", NpcDirectiveType::MakeNewFormation),
        directive_key("FollowPlayer", NpcDirectiveType::FollowPlayer),
        directive_key("SetPriority", NpcDirectiveType::SetPriority),
        directive_key("SetLifeTime", NpcDirectiveType::SetLifeTime),
        directive_key("StayInRange", NpcDirectiveType::StayInRange),
        directive_key("StayOutOfRange", NpcDirectiveType::StayOutOfRange),
        directive_key("Trail", NpcDirectiveType::Trail),
        directive_key("WaitForPlayerManeuver", NpcDirectiveType::WaitForPlayerManeuver),
    ]);
}

fn launch_type(name: &str, r#type: TerminalType) -> Rc<LaunchType> {
    Rc::new_cyclic(|this| LaunchType {
        this: this.clone(),
        name: Some(name.to_string()),
        r#type,
    })
}

fn directive_key(key: &str, r#type: NpcDirectiveType) -> Rc<DirectiveKey> {
    Rc::new_cyclic(|this| DirectiveKey {
        this: this.clone(),
        key: Some(key.to_string()),
        r#type,
    })
}

fn require_as<T: NpcDirective>(r#type: NpcDirectiveType) -> Rc<T> {
    (NpcDirectiveBase::require(r#type) as Rc<dyn Any>)
        .downcast::<T>()
        .expect("Specified cast is not valid.")
}

#[derive(Default)]
pub struct NpcDirectiveBase {
    pub source_line: RefCell<String>,
}

impl NpcDirectiveBase {
    pub const DEFAULT_FOLLOW_DISTANCE: f32 = 2500.0;
    pub fn with_launch_types<R>(f: impl FnOnce(&RefCell<Vec<Rc<LaunchType>>>) -> R) -> R {
        NPC_DIRECTIVE_LAUNCH_TYPES.with(f)
    }
    pub fn with_directive_keys<R>(f: impl FnOnce(&RefCell<Vec<Rc<DirectiveKey>>>) -> R) -> R {
        NPC_DIRECTIVE_DIRECTIVE_KEYS.with(f)
    }
    pub const DIRECTIVE_EVENT_DELAY_SECONDS: f32 = 10.0;
    pub fn new() -> Self {
        Self {
            source_line: RefCell::new("".to_string()),
        }
    }
    pub fn create_with_priority(
        r#type: NpcDirectiveType,
        priority: ShipAiDirectivePriority,
    ) -> Rc<NpcDelayDirective> {
        let directive = require_as::<NpcDelayDirective>(r#type);
        directive.operation.base.fire_weapons.set(priority);
        directive
    }
    pub fn create_with_priority_npc_directive_type_npc_dock_directive_directive_priority(
        r#type: NpcDirectiveType,
        priority: ShipAiDirectivePriority,
    ) -> Rc<NpcDockDirective> {
        let directive = require_as::<NpcDockDirective>(r#type);
        directive.operation.base.fire_weapons.set(priority);
        directive
    }
    pub fn create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(
        r#type: NpcDirectiveType,
        priority: ShipAiDirectivePriority,
    ) -> Rc<dyn NpcGotoDirective> {
        let directive = npc_goto_directive_of(&NpcDirectiveBase::require(r#type))
            .expect("Specified cast is not valid.");
        directive
            .npc_goto_directive_base()
            .operation
            .base
            .fire_weapons
            .set(priority);
        directive
    }
    pub fn create_with_priority_npc_directive_type_npc_guide_directive_directive_priority(
        r#type: NpcDirectiveType,
        priority: ShipAiDirectivePriority,
    ) -> Rc<NpcGuideDirective> {
        let directive = require_as::<NpcGuideDirective>(r#type);
        directive.operation.base.fire_weapons.set(priority);
        directive
    }
    pub fn create_with_priority_npc_directive_type_npc_launch_directive_directive_priority(
        r#type: NpcDirectiveType,
        priority: ShipAiDirectivePriority,
    ) -> Rc<NpcLaunchDirective> {
        let directive = require_as::<NpcLaunchDirective>(r#type);
        directive.operation.base.fire_weapons.set(priority);
        directive
    }
    pub fn create_with_priority_npc_directive_type_npc_tractor_beam_directive_directive_priority(
        r#type: NpcDirectiveType,
        priority: ShipAiDirectivePriority,
    ) -> Rc<NpcTractorBeamDirective> {
        let directive = require_as::<NpcTractorBeamDirective>(r#type);
        directive.operation.base.fire_weapons.set(priority);
        directive
    }
    pub fn create_with_priority_npc_directive_type_npc_trail_directive_directive_priority(
        r#type: NpcDirectiveType,
        priority: ShipAiDirectivePriority,
    ) -> Rc<NpcTrailDirective> {
        let directive = require_as::<NpcTrailDirective>(r#type);
        directive.operation.base.fire_weapons.set(priority);
        directive
    }
    pub fn submit_to_group(npc: &Rc<dyn NpcDirectives>, operation: &Rc<dyn ShipAiOperation>) {
        let Some(system) = npc.get_system() else {
            return;
        };

        let ships = system.ships.borrow().clone();
        for ship in ships {
            if ship.get_id() != npc.get_id()
                && npc.get_leader_id() != -1
                && ship.get_leader_id() == npc.get_leader_id()
            {
                ShipAi::submit_state(ship.get_id(), operation);
            }
        }
    }
    pub fn read_zone(
        ini: &mut IniReader,
        mode: ZoneMode,
        parameters: &Rc<ShipAiSetZoneBehaviorParameters>,
        target_name: &mut String,
    ) {
        let mut value_index = 0u32;
        fn next(value_index: &mut u32) -> u32 {
            let index = *value_index;
            *value_index += 1;
            index
        }

        parameters.mode.set(mode);

        if !ini.is_empty(5) {
            parameters.zone_type.set(UserZoneType::Box);
            let mut corner = parameters.corner.get();
            corner.x = ini.get_float(next(&mut value_index));
            corner.y = ini.get_float(next(&mut value_index));
            corner.z = ini.get_float(next(&mut value_index));
            parameters.corner.set(corner);
            let mut opposite_corner = parameters.opposite_corner.get();
            opposite_corner.x = ini.get_float(next(&mut value_index));
            opposite_corner.y = ini.get_float(next(&mut value_index));
            opposite_corner.z = ini.get_float(next(&mut value_index));
            parameters.opposite_corner.set(opposite_corner);
        } else if !ini.is_empty(3) {
            parameters.zone_type.set(UserZoneType::Sphere);
            let mut position = parameters.position.get();
            position.x = ini.get_int(next(&mut value_index)) as f32;
            position.y = ini.get_int(next(&mut value_index)) as f32;
            position.z = ini.get_int(next(&mut value_index)) as f32;
            parameters.position.set(position);
            parameters
                .radius
                .set(ini.get_int(next(&mut value_index)) as f32);
        } else {
            parameters.zone_type.set(UserZoneType::ObjectSphere);
            *target_name = NameLimits::cut(
                Some(&ini.get_string(next(&mut value_index))),
                NameLimits::NICKNAME,
            )
            .unwrap_or_default();
            parameters
                .radius
                .set(ini.get_int(next(&mut value_index)) as f32);
        }

        if !ini.is_empty(value_index) && !ini.get_bool(value_index) {
            parameters.mode.set(ZoneMode::Clear);
        }
    }
    pub fn execute_zone(
        npc: &Rc<dyn NpcDirectives>,
        parameters: &Rc<ShipAiSetZoneBehaviorParameters>,
        target_name: &str,
    ) -> bool {
        if !target_name.is_empty() {
            parameters
                .object
                .set(Self::find_directive_object(npc, target_name));
            if !parameters.object.get().is_valid() {
                npc.next_directive();
                return true;
            }
        }

        let operation: Rc<dyn ShipAiOperation> = parameters.clone();
        Self::set_default_priority(&operation, npc);
        ShipAi::submit_state(npc.get_id(), &operation);
        Self::submit_to_group(npc, &operation);

        npc.next_directive();
        true
    }
    pub fn read_goto_kind(kind: &str, operation: &Rc<ShipAiGotoDirective>) {
        if eq_ignore_case(kind, "goto_no_cruise") {
            operation.no_cruise.set(true);
        } else if eq_ignore_case(kind, "goto_cruise") {
            operation.force_cruise.set(true);
        }
    }
    pub fn read_goto_pace(
        ini: &mut IniReader,
        first_value_index: u32,
        pace_name: &mut String,
        operation: &Rc<ShipAiGotoDirective>,
        report: &mut StringId,
    ) {
        if ini.is_empty(first_value_index) {
            return;
        }

        *pace_name = NameLimits::cut(
            Some(&ini.get_string(first_value_index)),
            NameLimits::NICKNAME,
        )
        .unwrap_or_default();
        operation
            .pace_near_distance
            .set(ini.get_int(first_value_index + 1) as f32);
        operation
            .pace_far_distance
            .set(ini.get_int(first_value_index + 2) as f32);
        if !ini.is_empty(first_value_index + 3) {
            operation
                .pace_speed_ratio
                .set(ini.get_float(first_value_index + 3));
        }
        if !ini.is_empty(first_value_index + 4) {
            *report = StringId::from(ini.get_int(first_value_index + 4) as u32);
        }
    }
    pub fn read_guide_options(
        ini: &mut IniReader,
        first_value_index: u32,
        operation: &Rc<ShipAiGuideDirective>,
        report: &mut StringId,
    ) {
        if !ini.is_empty(first_value_index) {
            operation.lead.set(ini.get_bool(first_value_index));
        }
        if !ini.is_empty(first_value_index + 2) {
            operation.period.set(ini.get_float(first_value_index + 2));
        }
        if !ini.is_empty(first_value_index + 3) {
            operation
                .max_closing
                .set(ini.get_float(first_value_index + 3));
        }
        if !ini.is_empty(first_value_index + 4) {
            operation
                .min_closing
                .set(ini.get_float(first_value_index + 4));
        }
        if !ini.is_empty(first_value_index + 5) {
            operation
                .max_angle
                .set(ini.get_float(first_value_index + 5));
        }
        if !ini.is_empty(first_value_index + 6) {
            *report = StringId::from(ini.get_int(first_value_index + 6) as u32);
        }
    }
    pub fn execute_goto_position(
        npc: &Rc<dyn NpcDirectives>,
        pace_name: &str,
        operation: &Rc<ShipAiGotoDirective>,
    ) -> bool {
        let mut pace_object = operation.pace_object.get();
        let missing = Self::is_named_object_missing(npc, pace_name, &mut pace_object);
        operation.pace_object.set(pace_object);
        if missing {
            npc.next_directive();
            return true;
        }

        let operation: Rc<dyn ShipAiOperation> = operation.clone();
        Self::set_default_priority(&operation, npc);
        Self::delay_ship_events(npc);
        npc.submit_directive(&operation)
    }
    pub fn require(r#type: NpcDirectiveType) -> Rc<dyn NpcDirective> {
        Self::create(r#type).expect("No directive has this type.")
    }
    pub fn create(r#type: NpcDirectiveType) -> Option<Rc<dyn NpcDirective>> {
        match r#type {
            NpcDirectiveType::Avoidance => Some(NpcAvoidanceDirective::new()),
            NpcDirectiveType::Delay => Some(NpcDelayDirective::new()),
            NpcDirectiveType::Idle => Some(NpcIdleDirective::new()),
            NpcDirectiveType::GotoShip => Some(NpcGotoShipDirective::new()),
            NpcDirectiveType::GotoSpline => Some(NpcGotoSplineDirective::new()),
            NpcDirectiveType::GotoPosition => Some(NpcGotoPositionDirective::new()),
            NpcDirectiveType::Trail => Some(NpcTrailDirective::new()),
            NpcDirectiveType::Follow => Some(NpcFollowObjectDirective::new()),
            NpcDirectiveType::Guide => Some(NpcGuideDirective::new()),
            NpcDirectiveType::GuideShip => Some(NpcGuideShipDirective::new()),
            NpcDirectiveType::Face => Some(NpcFaceDirective::new()),
            NpcDirectiveType::SetLifeTime => Some(NpcSetLifeTimeDirective::new()),
            NpcDirectiveType::SetPriority => Some(NpcSetPriorityDirective::new()),
            NpcDirectiveType::StayInRange => Some(NpcStayInRangeDirective::new()),
            NpcDirectiveType::StayOutOfRange => Some(NpcStayOutOfRangeDirective::new()),
            NpcDirectiveType::MakeNewFormation => Some(NpcMakeNewFormationDirective::new()),
            NpcDirectiveType::FollowPlayer => Some(NpcFollowPlayerDirective::new()),
            NpcDirectiveType::BreakFormation => Some(NpcBreakFormationDirective::new()),
            NpcDirectiveType::CancelObjective => Some(NpcCancelObjectiveDirective::new()),
            NpcDirectiveType::Dock => Some(NpcDockDirective::new()),
            NpcDirectiveType::InstantTradelane => Some(NpcInstantTradelaneDirective::new()),
            NpcDirectiveType::Launch => Some(NpcLaunchDirective::new()),
            NpcDirectiveType::WaitForPlayerManeuver => {
                Some(NpcWaitForPlayerManeuverDirective::new())
            }
            NpcDirectiveType::TractorBeam => Some(NpcTractorBeamDirective::new()),
        }
    }
    pub fn read_objective_list(
        ini: &mut IniReader,
        directives: &Rc<DirectiveList>,
        nickname: &mut IdString,
    ) {
        nickname.id = NicknameId::create(Some(""));

        let keys = Self::with_directive_keys(|keys| keys.borrow().clone());
        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname.id = NicknameId::create(Some(&ini.value()));
                continue;
            }

            for key in &keys {
                if ini.is_value(key.key.as_deref().unwrap_or_default()) {
                    let directive = Self::require(key.r#type);
                    directive.set_source_line_ini_reader(ini);
                    directive.read(ini);
                    directives.base.borrow_mut().push(directive);
                    break;
                }
            }
        }
    }
    pub fn find_directive_object(npc: &Rc<dyn NpcDirectives>, name: &str) -> ObjectId {
        let Some(system) = npc.get_system() else {
            return ObjectId::none();
        };
        system.find_object_id(name, npc.npc_directives_base().controller)
    }
    pub fn is_named_object_missing(
        npc: &Rc<dyn NpcDirectives>,
        name: &str,
        object_id: &mut ObjectId,
    ) -> bool {
        if name.is_empty() {
            return false;
        }
        *object_id = Self::find_directive_object(npc, name);
        !object_id.is_valid()
    }
    pub fn delay_ship_events(npc: &Rc<dyn NpcDirectives>) {
        if npc.is_npc_ship() {
            let ship = (npc.clone() as Rc<dyn Any>)
                .downcast::<NpcShip>()
                .expect("Specified cast is not valid.");
            if !ship.is_space_pop() && !ship.is_quiet() {
                ContentModule::current()
                    .npc_ship_events
                    .delay(&ship, Self::DIRECTIVE_EVENT_DELAY_SECONDS);
            }
        }
    }
    pub fn set_default_priority(operation: &Rc<dyn ShipAiOperation>, npc: &Rc<dyn NpcDirectives>) {
        let base = operation.ship_ai_operation_base();
        if base.fire_weapons.get() == ShipAiDirectivePriority::HoldFire {
            base.fire_weapons.set(npc.get_priority());
        }
    }
}

pub trait NpcDirective: Any {
    fn npc_directive_base(&self) -> &NpcDirectiveBase;
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective>;
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool;
    fn read(&self, ini: &mut IniReader) {
        npc_directive_ead(self, ini)
    }
    fn get_directive_type(&self) -> NpcDirectiveType;
    fn set_source_line_ini_reader(&self, ini: &mut IniReader) {
        self.set_source_line(ini.line());
    }
    fn source_line(&self) -> String {
        self.npc_directive_base().source_line.borrow().clone()
    }
    fn set_source_line(&self, value: String) {
        *self.npc_directive_base().source_line.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::LINE).unwrap_or_default();
    }
    fn dump(&self, stream: &mut String) {
        npc_directive_dump(self, stream)
    }
}

pub fn npc_directive_ead<This: NpcDirective + ?Sized>(_this: &This, _ini: &mut IniReader) {}

pub fn npc_directive_dump<This: NpcDirective + ?Sized>(this: &This, stream: &mut String) {
    let source_line = this.source_line();
    if !source_line.is_empty() {
        stream.push_str(&source_line);
        stream.push_str("\r\n");
    }
}
