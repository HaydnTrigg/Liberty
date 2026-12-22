use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::CacheString;
use liberty_game::common::ClientId;
use liberty_game::common::Costume;
use liberty_game::common::FormattedText;
use liberty_game::common::GoodId;
use liberty_game::common::IdString;
use liberty_game::common::ObjectId;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::RoomId;
use liberty_game::common::SystemId;
use liberty_game::content::messages::EncounterLaunchedMessage;
use liberty_game::content::messages::JumpgateActivatedMessage;
use liberty_game::content::messages::NpcCreatedMessage;
use liberty_game::content::messages::NpcSystemExitMessage;
use liberty_game::content::messages::RumorHeardMessage;
use liberty_game::content::messages::ShipSystemEnterMessage;
use liberty_game::content::messages::ShipTetherMessage;
use liberty_game::server::messages::BaseEnterMessage;
use liberty_game::server::messages::BaseExitMessage;
use liberty_game::server::messages::CommCompleteMessage;
use liberty_game::server::messages::DamageMessage;
use liberty_game::server::messages::GameflowObjectSelectedMessage;
use liberty_game::server::messages::HeartbeatMessage;
use liberty_game::server::messages::JumpInCompleteMessage;
use liberty_game::server::messages::LaunchCompleteMessage;
use liberty_game::server::messages::LocationEnterMessage;
use liberty_game::server::messages::LocationExitMessage;
use liberty_game::server::messages::ManeuverMessage;
use liberty_game::server::messages::MissionResponseMessage;
use liberty_game::server::messages::ObjectDestroyedMessage;
use liberty_game::server::messages::PlayerLaunchMessage;
use liberty_game::server::messages::PlayerLaunchedMessage;
use liberty_game::server::messages::PopUpDialogMessage;
use liberty_game::server::messages::RtcDoneMessage;
use liberty_game::server::messages::ScanCargoMessage;
use liberty_game::server::messages::ShipDestroyedMessage;
use liberty_game::server::messages::SystemEnterMessage;
use liberty_game::server::messages::SystemExitMessage;
use liberty_game::server::messages::TractoredMessage;
use liberty_game::server::messages::TradelaneEnterMessage;
use liberty_game::server::messages::TradelaneLeaveMessage;
use std::any::TypeId;
use std::cell::RefCell;
use std::collections::BTreeMap;

pub fn f(value: f32) -> String {
    format!("f{:08x}", value.to_bits())
}

pub fn sp_IdString(value: &IdString, o: &mut String) {
    o.push_str(&format!("#{}", value.id));
}

pub fn sp_ObjectId(value: &ObjectId, o: &mut String) {
    o.push_str(&format!("{}", value.value));
}

pub fn sp_SystemId(value: &SystemId, o: &mut String) {
    o.push_str(&format!("{}", value.value));
}

pub fn sp_BaseId(value: &BaseId, o: &mut String) {
    o.push_str(&format!("{}", value.value));
}

pub fn sp_RoomId(value: &RoomId, o: &mut String) {
    o.push_str(&format!("{}", value.value));
}

pub fn sp_ReputationGroupId(value: &ReputationGroupId, o: &mut String) {
    o.push_str(&format!("{}", value.value));
}

pub fn sp_ArchetypeId(value: &ArchetypeId, o: &mut String) {
    o.push_str(&format!("{}", value.value));
}

pub fn sp_GoodId(value: &GoodId, o: &mut String) {
    o.push_str(&format!("{}", value.value));
}

pub fn sp_ClientId(value: &ClientId, o: &mut String) {
    o.push_str(&format!("{}", value.value));
}

pub fn sp_Vector(value: &Vector, o: &mut String) {
    o.push_str(&format!("({},{},{})", f(value.x), f(value.y), f(value.z)));
}

pub fn sp_Quaternion(value: &Quaternion, o: &mut String) {
    o.push_str(&format!(
        "({},{},{},{})",
        f(value.w),
        f(value.x),
        f(value.y),
        f(value.z)
    ));
}

pub fn sp_Matrix3(value: &Matrix3, o: &mut String) {
    o.push_str(&format!(
        "[{},{},{},{},{},{},{},{},{}]",
        f(value.m00),
        f(value.m01),
        f(value.m02),
        f(value.m10),
        f(value.m11),
        f(value.m12),
        f(value.m20),
        f(value.m21),
        f(value.m22)
    ));
}

pub fn sp_Transform(value: &Transform, o: &mut String) {
    o.push('{');
    sp_Matrix3(&value.orientation, o);
    o.push(' ');
    sp_Vector(&value.translation, o);
    o.push('}');
}

pub fn sp_Costume(value: &Costume, o: &mut String) {
    let accessories: Vec<String> = value
        .accessories()
        .iter()
        .map(|id| id.to_string())
        .collect();
    o.push_str(&format!(
        "costume({},{},{},{},[{}])",
        value.head,
        value.body,
        value.left_hand,
        value.right_hand,
        accessories.join(",")
    ));
}

pub fn sp_FormattedText(value: &FormattedText, o: &mut String) {
    o.push_str(&format!("text({})", value.string_id.get().0));
}

pub fn sp_CacheString(value: &CacheString, o: &mut String) {
    o.push_str(&format!("\"{}\"", value.value));
}

thread_local! {
    static TYPE_NAMES: RefCell<BTreeMap<u64, String>> = const { RefCell::new(BTreeMap::new()) };
}

fn type_key(id: TypeId) -> u64 {
    use std::hash::Hash;
    use std::hash::Hasher;
    let mut hasher = std::collections::hash_map::DefaultHasher::new();
    id.hash(&mut hasher);
    hasher.finish()
}

pub fn register_type_name<T: 'static>(name: &str) {
    TYPE_NAMES.with(|names| {
        names
            .borrow_mut()
            .insert(type_key(TypeId::of::<T>()), name.to_string())
    });
}

pub fn sp_TypeId(value: &TypeId, o: &mut String) {
    let name = TYPE_NAMES.with(|names| names.borrow().get(&type_key(*value)).cloned());
    o.push_str(&name.unwrap_or_else(|| "?type".to_string()));
}

pub fn register_message_types() {
    register_type_name::<BaseEnterMessage>("BaseEnterMessage");
    register_type_name::<BaseExitMessage>("BaseExitMessage");
    register_type_name::<CommCompleteMessage>("CommCompleteMessage");
    register_type_name::<DamageMessage>("DamageMessage");
    register_type_name::<EncounterLaunchedMessage>("EncounterLaunchedMessage");
    register_type_name::<GameflowObjectSelectedMessage>("GameflowObjectSelectedMessage");
    register_type_name::<HeartbeatMessage>("HeartbeatMessage");
    register_type_name::<JumpInCompleteMessage>("JumpInCompleteMessage");
    register_type_name::<JumpgateActivatedMessage>("JumpgateActivatedMessage");
    register_type_name::<LaunchCompleteMessage>("LaunchCompleteMessage");
    register_type_name::<LocationEnterMessage>("LocationEnterMessage");
    register_type_name::<LocationExitMessage>("LocationExitMessage");
    register_type_name::<ManeuverMessage>("ManeuverMessage");
    register_type_name::<MissionResponseMessage>("MissionResponseMessage");
    register_type_name::<NpcCreatedMessage>("NpcCreatedMessage");
    register_type_name::<NpcSystemExitMessage>("NpcSystemExitMessage");
    register_type_name::<ObjectDestroyedMessage>("ObjectDestroyedMessage");
    register_type_name::<PlayerLaunchMessage>("PlayerLaunchMessage");
    register_type_name::<PlayerLaunchedMessage>("PlayerLaunchedMessage");
    register_type_name::<PopUpDialogMessage>("PopUpDialogMessage");
    register_type_name::<RtcDoneMessage>("RtcDoneMessage");
    register_type_name::<RumorHeardMessage>("RumorHeardMessage");
    register_type_name::<ScanCargoMessage>("ScanCargoMessage");
    register_type_name::<ShipDestroyedMessage>("ShipDestroyedMessage");
    register_type_name::<ShipSystemEnterMessage>("ShipSystemEnterMessage");
    register_type_name::<ShipTetherMessage>("ShipTetherMessage");
    register_type_name::<SystemEnterMessage>("SystemEnterMessage");
    register_type_name::<SystemExitMessage>("SystemExitMessage");
    register_type_name::<TractoredMessage>("TractoredMessage");
    register_type_name::<TradelaneEnterMessage>("TradelaneEnterMessage");
    register_type_name::<TradelaneLeaveMessage>("TradelaneLeaveMessage");
}
