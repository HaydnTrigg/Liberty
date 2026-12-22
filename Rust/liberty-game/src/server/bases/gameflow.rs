use crate::common::AmbientScriptDescription;
use crate::common::AmbientScriptProperties;
use crate::common::BaseData;
use crate::common::BaseId;
use crate::common::CharacterBehaviorDescription;
use crate::common::CharacterDescription;
use crate::common::CharacterPlacementInfo;
use crate::common::CharacterProperties;
use crate::common::ClientId;
use crate::common::Costume;
use crate::common::CostumeDescriptions;
use crate::common::CostumePart;
use crate::common::FormattedText;
use crate::common::GameConstants;
use crate::common::Gender;
use crate::common::MissionVendorOfferDescription;
use crate::common::MissionVendorProperties;
use crate::common::NewsBroadcastDescription;
use crate::common::NewsBroadcastProperties;
use crate::common::NicknameId;
use crate::common::Posture;
use crate::common::RoomId;
use crate::common::ScriptBehavior;
use crate::common::SystemId;
use crate::common::Universe;
use crate::common::UniverseStarSystemSystemObject;
use crate::server::MissionVendorEmptyReason;
use crate::server::ServerModule;
use crate::server::bases::BaseDatabase;
use crate::server::bases::ServerBaseInfo;
use liberty_engine::mathematics::Vector;
use liberty_platform::Log;
use std::rc::Rc;

pub struct Gameflow;

impl Gameflow {
    pub fn find_location(base: BaseId, nickname: Option<&str>) -> RoomId {
        BaseData::make_location_id(base, nickname)
    }
    pub fn get_spaceflight_location() -> RoomId {
        GameConstants::spaceflight_location_id()
    }
    pub fn get_base_position(system: SystemId, base: BaseId, position: &mut Vector) {
        if !base.is_valid() || !system.is_valid() {
            return;
        }
        let last_position = ServerModule::current().last_base_position.clone();
        if base == last_position.base_2.get() {
            *position = last_position.position.get();
            return;
        }
        let Some(universe_system) = Universe::get_system(system) else {
            return;
        };
        let count = universe_system.get_object_count() as i32;
        for object_index in 0..count {
            let system_object = UniverseStarSystemSystemObject::new();
            if universe_system.get_object(object_index, &system_object)
                && system_object.dock_with.get() == base
            {
                last_position.base_2.set(base);
                last_position.position.set(system_object.position.get());
                *position = system_object.position.get();
                return;
            }
        }
    }
    pub fn get_costume_by_id(id: i32, costume: &mut Costume) {
        CostumeDescriptions::required().get_costume_id(id, costume);
    }
    pub fn get_body_part(name: Option<&str>, kind: CostumePart) -> i32 {
        let part = CostumeDescriptions::required().find_bodypart_name(kind, name);
        match part {
            None => {
                Log::error(&format!("Cannot find bodypart {}", name.unwrap_or("")));
                0
            }
            Some(part) => part.id.get() as i32,
        }
    }
    pub fn get_accessory(name: Option<&str>) -> i32 {
        let part = CostumeDescriptions::required().find_accessory_name(name);
        match part {
            None => {
                Log::error(&format!("Cannot find accessory {}", name.unwrap_or("")));
                0
            }
            Some(part) => part.id.get() as i32,
        }
    }
    pub fn get_costume_skeleton_gender(costume: &Costume, gender: &mut Gender) {
        *gender = CostumeDescriptions::required().get_costume_gender(costume);
    }
    pub fn character_create(description: &Rc<CharacterDescription>) -> u32 {
        let properties = CharacterProperties::new();
        properties.initialize(description);
        BaseDatabase::get().add_character(&properties, description.client.get())
    }
    pub fn character_destroy(character: &mut u32) {
        if !NicknameId::is_null(*character) {
            BaseDatabase::get().remove_character(*character);
            *character = 0;
        }
    }
    pub fn character_set_behavior(character: u32, behavior: u32) {
        BaseDatabase::get().set_character_behavior(character, behavior);
    }
    pub fn character_behavior_create(description: &Rc<CharacterBehaviorDescription>) -> u32 {
        let behavior = ScriptBehavior::new();
        behavior.initialize(description);
        BaseDatabase::get().add_behavior(&behavior, description.client.get())
    }
    pub fn character_behavior_destroy(behavior: &mut u32) {
        if *behavior != u32::MAX {
            BaseDatabase::get().remove_behavior(*behavior);
            *behavior = u32::MAX;
        }
    }
    pub fn ambient_script_create(description: &Rc<AmbientScriptDescription>) -> u32 {
        let properties = AmbientScriptProperties::new();
        properties.initialize(description);
        BaseDatabase::get().add_ambient(&properties, description.client.get())
    }
    pub fn ambient_script_destroy(script: &mut u32) {
        if *script != u32::MAX {
            BaseDatabase::get().remove_ambient(*script);
            *script = u32::MAX;
        }
    }
    pub fn mission_vendor_offer_create(description: &Rc<MissionVendorOfferDescription>) -> u32 {
        let properties = MissionVendorProperties::new();
        properties.initialize(description);
        BaseDatabase::get().add_mission(&properties, description.client.get())
    }
    pub fn mission_vendor_offer_destroy(offer: &mut u32) {
        if *offer != u32::MAX {
            BaseDatabase::get().remove_mission(*offer);
            *offer = u32::MAX;
        }
    }
    pub fn mission_vendor_acceptance(
        mission: u32,
        accepted: bool,
        text: &Rc<FormattedText>,
        client: ClientId,
    ) {
        BaseDatabase::get().mission_acceptance(mission, accepted, text, client);
    }
    pub fn report_why_mission_vendor_empty(client: ClientId, reason: MissionVendorEmptyReason) {
        ServerModule::current()
            .client()
            .send_mission_vendor_why_empty(client, reason);
    }
    pub fn news_broadcast_create(description: &Rc<NewsBroadcastDescription>) -> u32 {
        let properties = NewsBroadcastProperties::new();
        properties.initialize(description);
        BaseDatabase::get().add_news(&properties, ClientId::all())
    }
    pub fn news_broadcast_destroy(news: &mut u32) {
        if *news != u32::MAX {
            BaseDatabase::get().remove_news(*news);
            *news = u32::MAX;
        }
    }
    pub fn get_character_placement_count(location: RoomId) -> i32 {
        let room = BaseDatabase::get().get_room(location);
        match room {
            Some(room) => room.get_placement_count(),
            None => 0,
        }
    }
    pub fn get_character_placement_by_name(
        location: RoomId,
        name: Option<&str>,
        index: &mut i32,
    ) -> bool {
        let Some(room) = BaseDatabase::get().get_room(location) else {
            return false;
        };
        *index = room.find_placement(name);
        *index != -1
    }
    pub fn get_character_placement_name(location: RoomId, index: i32) -> Option<String> {
        let placement = Self::find_placement(location, index);
        match placement {
            Some(placement) => placement.name.borrow().clone(),
            None => Some(String::new()),
        }
    }
    pub fn get_character_placement_posture(location: RoomId, index: i32, posture: &mut Posture) {
        let Some(placement) = Self::find_placement(location, index) else {
            return;
        };
        *posture = placement.posture.get();
    }
    pub fn find_placement(location: RoomId, index: i32) -> Option<Rc<CharacterPlacementInfo>> {
        let room = BaseDatabase::get().get_room(location);
        match room {
            Some(room) => room.get_placement(index),
            None => None,
        }
    }
    pub fn find_market(base: BaseId) -> Option<Rc<ServerBaseInfo>> {
        if base.is_valid() {
            BaseDatabase::get().get_base(base)
        } else {
            None
        }
    }
}
