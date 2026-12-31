use crate::common::AmbientScriptType;
use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::BehaviorOfferKind;
use crate::common::CharacterId;
use crate::common::ClientId;
use crate::common::CollisionGroupState;
use crate::common::DamageCause;
use crate::common::DamageEntry;
use crate::common::DamageEntrySubObjectFate;
use crate::common::FormattedText;
use crate::common::NewsIcon;
use crate::common::ObjectId;
use crate::common::Occupancy;
use crate::common::OfferResponseType;
use crate::common::Posture;
use crate::common::ReputationGroupId;
use crate::common::RoomId;
use crate::common::SequenceScriptType;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::VisitState;
use crate::common::ai::BehaviorType;
use crate::content::MissionKind;
use crate::network::CommonActivateCruisePacket;
use crate::network::CommonActivateEquipmentPacket;
use crate::network::CommonActivateThrustersPacket;
use crate::network::CommonChatMessagePacket;
use crate::network::CommonFireWeaponPacket;
use crate::network::CommonGoTradelanePacket;
use crate::network::CommonJettisonCargoPacket;
use crate::network::CommonPlayerTradePacket;
use crate::network::CommonPopUpDialogPacket;
use crate::network::CommonRequestBestPathPacket;
use crate::network::CommonRequestGroupPositionsPacket;
use crate::network::CommonRequestPlayerStatsPacket;
use crate::network::CommonRequestRankLevelPacket;
use crate::network::CommonSetInterfaceStatePacket;
use crate::network::CommonSetMissionLogPacket;
use crate::network::CommonSetVisitedStatePacket;
use crate::network::CommonSetWeaponGroupPacket;
use crate::network::CommonStopTradelanePacket;
use crate::network::CommonTractorObjectsPacket;
use crate::network::CommonUpdateObjectPacket;
use crate::network::PacketCostume;
use crate::network::PacketEnum;
use crate::network::PacketEquipItem;
use crate::network::PlayerTradeEvent;
use crate::network::ServerCancelMusicPacket;
use crate::network::ServerCharacterInfoPacket;
use crate::network::ServerCharacterInfoPacketCharacter;
use crate::network::ServerConnectResponsePacket;
use crate::network::ServerCreateLootPacket;
use crate::network::ServerCreateLootPacketItem;
use crate::network::ServerCreateSolarPacket;
use crate::network::ServerDamageObjectPacket;
use crate::network::ServerFormationUpdatePacket;
use crate::network::ServerGameflowCompleteAmbientScriptListPacket;
use crate::network::ServerGameflowCompleteCharacterListPacket;
use crate::network::ServerGameflowCompleteMissionComputerListPacket;
use crate::network::ServerGameflowCompleteNewsBroadcastListPacket;
use crate::network::ServerGameflowCompleteScriptBehaviorListPacket;
use crate::network::ServerGameflowDestroyAmbientScriptPacket;
use crate::network::ServerGameflowDestroyCharacterPacket;
use crate::network::ServerGameflowDestroyMissionComputerPacket;
use crate::network::ServerGameflowDestroyNewsBroadcastPacket;
use crate::network::ServerGameflowDestroyScriptBehaviorPacket;
use crate::network::ServerGameflowMissionVendorAcceptancePacket;
use crate::network::ServerGameflowMissionVendorWhyEmptyPacket;
use crate::network::ServerGameflowScriptBehaviorPacket;
use crate::network::ServerGameflowUpdateAmbientScriptPacket;
use crate::network::ServerGameflowUpdateCharacterPacket;
use crate::network::ServerGameflowUpdateMissionComputerPacket;
use crate::network::ServerGameflowUpdateNewsBroadcastPacket;
use crate::network::ValuePacket;
use crate::network::ValuePairPacket;
use crate::network::packet_round_trip::Gen;
use crate::network::packet_round_trip::PacketCase;
use crate::network::packet_round_trip::case;
use crate::network::packet_round_trip::cases_core::fill_create_object;
use crate::server::BestPathWaypoint;
use crate::server::ChatId;
use crate::server::DialogButton;
use crate::server::GroupPosition;
use crate::server::InterfaceState;
use crate::server::MissionLogChange;
use crate::server::MissionVendorEmptyReason;
use crate::server::ReputationRelation;
use crate::server::ShipTypeKills;
use crate::server::TradeResult;
use crate::server::VisitEntry;
use crate::server::space::LootKind;
use glam::Vec3;
use std::rc::Rc;

const TRADE_EVENTS: [u8; 9] = [1, 2, 4, 8, 16, 32, 64, 128, 3];

pub fn fill_text(generator: &mut Gen, text: &Rc<FormattedText>) {
    let count = generator.count(2);
    for _ in 0..count {
        text.append_int(generator.u32());
    }
}

fn fire_coordinate(generator: &mut Gen, allow_short: bool) -> f32 {
    match generator.pick(if allow_short { 3 } else { 2 }) {
        0 => generator.unit() * 63.0,
        1 => generator.f32() * 100.0,
        _ => generator.f32() * 8.0,
    }
}

fn common_costume(generator: &mut Gen) -> Rc<PacketCostume> {
    let costume = PacketCostume::new();
    costume.body.set(generator.u32());
    costume.head.set(generator.u32());
    costume.left_hand.set(generator.u32());
    costume.right_hand.set(generator.u32());
    let accessories = generator.count(3);
    costume.accessory_count.set(accessories as u32);
    *costume.accessories.borrow_mut() = (0..accessories).map(|_| generator.u32()).collect();
    costume
}

fn common_equip_item(generator: &mut Gen) -> Rc<PacketEquipItem> {
    let item = PacketEquipItem::new();
    item.archetype_id.set(ArchetypeId::new(generator.u32()));
    item.count.set(generator.i32());
    item.status.set(generator.fraction());
    item.sub_object_id.set(generator.u16());
    item.equipped.set(generator.bool());
    item.temporary.set(generator.bool());
    *item.hardpoint.borrow_mut() = if generator.bool() {
        None
    } else {
        Some(generator.ansi())
    };
    item
}

fn enum_of<T: PacketEnum>(value: i32) -> T {
    T::from_bits(value as u32)
}

pub fn cases() -> Vec<PacketCase> {
    vec![
        case(
            "CommonActivateCruisePacket",
            |generator| {
                let packet = CommonActivateCruisePacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.activate.set(generator.bool());
                packet.disrupted.set(generator.bool());
                packet
            },
            || CommonActivateCruisePacket::new(),
        ),
        case(
            "CommonActivateEquipmentPacket",
            |generator| {
                let packet = CommonActivateEquipmentPacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.activate.set(generator.bool());
                packet.id.set(generator.u16());
                packet
            },
            || CommonActivateEquipmentPacket::new(),
        ),
        case(
            "CommonActivateThrustersPacket",
            |generator| {
                let packet = CommonActivateThrustersPacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.activate.set(generator.bool());
                packet
            },
            || CommonActivateThrustersPacket::new(),
        ),
        case(
            "CommonChatMessagePacket",
            |generator| {
                let packet = CommonChatMessagePacket::new();
                let to_number = generator.u16();
                packet
                    .to
                    .set(ChatId::new_number_is_channel(to_number, generator.bool()));
                let from_number = generator.u16();
                packet
                    .from
                    .set(ChatId::new_number_is_channel(from_number, generator.bool()));
                let size = generator.count(12);
                let bytes: Vec<u8> = (0..size).map(|_| generator.u8()).collect();
                packet.set_message(Some(&bytes), size as u32);
                packet
            },
            || CommonChatMessagePacket::new(),
        ),
        case(
            "CommonFireWeaponPacket",
            |generator| {
                let packet = CommonFireWeaponPacket::new();
                packet.object.set(ObjectId::new(generator.u32()));
                let x = fire_coordinate(generator, true);
                let y = fire_coordinate(generator, true);
                let z = fire_coordinate(generator, false);
                packet.target.set(Vec3::new(x, y, z));
                let count = generator.count(3);
                for _ in 0..count {
                    packet.hardpoint_ids.borrow_mut().push(generator.u16());
                }
                packet
            },
            || CommonFireWeaponPacket::new(),
        ),
        case(
            "CommonGoTradelanePacket",
            |generator| {
                let packet = CommonGoTradelanePacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.first_ring.set(ObjectId::new(generator.u32()));
                packet.second_ring.set(ObjectId::new(generator.u32()));
                packet.instant.set(generator.bool());
                packet
            },
            || CommonGoTradelanePacket::new(),
        ),
        case(
            "CommonJettisonCargoPacket",
            |generator| {
                let packet = CommonJettisonCargoPacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.slot.set(generator.u16());
                packet.count.set(generator.u32());
                packet
            },
            || CommonJettisonCargoPacket::new(),
        ),
        case(
            "CommonPlayerTradePacket",
            |generator| {
                let packet = CommonPlayerTradePacket::new();
                packet.event.set(PlayerTradeEvent(
                    TRADE_EVENTS[generator.pick(TRADE_EVENTS.len() as i32) as usize],
                ));
                packet.reason.set(TradeResult(generator.pick(7) as u32));
                packet.target.set(generator.u32());
                packet.money.set(generator.u32());
                packet.accept.set(generator.bool());
                packet.archetype_id.set(ArchetypeId::new(generator.u32()));
                packet.count.set(generator.u32());
                packet.status.set(generator.fraction());
                packet.id.set(generator.u16());
                packet
            },
            || CommonPlayerTradePacket::new(),
        ),
        case(
            "CommonPopUpDialogPacket",
            |generator| {
                let packet = CommonPopUpDialogPacket::new();
                fill_text(generator, &packet.title);
                fill_text(generator, &packet.text);
                packet.set_button(DialogButton(generator.pick(16) as u32));
                packet
            },
            || CommonPopUpDialogPacket::new(),
        ),
        case(
            "CommonRequestBestPathPacket",
            |generator| {
                let packet = CommonRequestBestPathPacket::new();
                packet.path.id.set(generator.u32());
                packet.path.failed.set(generator.bool());
                let count = generator.count(3);
                for _ in 0..count {
                    let waypoint = BestPathWaypoint {
                        position: generator.vector(),
                        object: ObjectId::new(generator.u32()),
                        system: SystemId::new(generator.u32()),
                    };
                    packet.path.waypoints.borrow_mut().push(waypoint);
                }
                packet
            },
            || CommonRequestBestPathPacket::new(),
        ),
        case(
            "CommonRequestGroupPositionsPacket",
            |generator| {
                let packet = CommonRequestGroupPositionsPacket::new();
                let count = generator.count(3);
                for _ in 0..count {
                    let position = GroupPosition {
                        position: generator.vector(),
                        base_2: BaseId::new(generator.u32()),
                        system: SystemId::new(generator.u32()),
                        reputation: generator.i32(),
                    };
                    packet.positions.borrow_mut().push(position);
                }
                packet
            },
            || CommonRequestGroupPositionsPacket::new(),
        ),
        case(
            "CommonRequestPlayerStatsPacket",
            |generator| {
                let packet = CommonRequestPlayerStatsPacket::new();
                packet.is_answer.set(generator.pick(4) != 0);
                let stats = &packet.stats;
                stats.missions_completed.set(generator.i32());
                stats.time_played.set(generator.f32());
                stats.systems_visited.set(generator.i32());
                stats.bases_visited.set(generator.i32());
                stats.holes_visited.set(generator.i32());
                stats.rank.set(generator.i32());
                stats.worth.set(generator.i32());
                stats.money_to_next_rank.set(generator.i32());
                let kills = generator.count(3);
                for _ in 0..kills {
                    let kill = ShipTypeKills {
                        ship_archetype: ArchetypeId::new(generator.u32()),
                        count: generator.i32(),
                    };
                    stats.kills.borrow_mut().push(kill);
                }
                let feelings = generator.count(3);
                for _ in 0..feelings {
                    let feeling = ReputationRelation {
                        group: ReputationGroupId::new(generator.u32()),
                        feeling: generator.unit(),
                    };
                    stats.feelings.borrow_mut().push(feeling);
                }
                packet
            },
            || CommonRequestPlayerStatsPacket::new(),
        ),
        case(
            "CommonRequestRankLevelPacket",
            |generator| {
                let packet = CommonRequestRankLevelPacket::new();
                packet.level.set(generator.i32());
                packet
            },
            || CommonRequestRankLevelPacket::new(),
        ),
        case(
            "CommonSetInterfaceStatePacket",
            |generator| {
                let packet = CommonSetInterfaceStatePacket::new();
                packet.state.set(InterfaceState(generator.i32()));
                packet
            },
            || CommonSetInterfaceStatePacket::new(),
        ),
        case(
            "CommonSetMissionLogPacket",
            |generator| {
                let packet = CommonSetMissionLogPacket::new();
                packet.log.change.set(MissionLogChange(generator.pick(2)));
                let count = generator.count(2);
                for _ in 0..count {
                    let entry = FormattedText::new();
                    fill_text(generator, &entry);
                    packet.log.entries.borrow_mut().push(entry);
                }
                packet
            },
            || CommonSetMissionLogPacket::new(),
        ),
        case(
            "CommonSetVisitedStatePacket",
            |generator| {
                let packet = CommonSetVisitedStatePacket::new();
                let count = generator.count(4);
                for _ in 0..count {
                    let mut visit = VisitEntry::new();
                    visit.id = generator.u32();
                    visit.visit = VisitState(generator.u8());
                    packet.visits.borrow_mut().push(visit);
                }
                packet
            },
            || CommonSetVisitedStatePacket::new(),
        ),
        case(
            "CommonSetWeaponGroupPacket",
            |generator| {
                let packet = CommonSetWeaponGroupPacket::new();
                *packet.groups.borrow_mut() = generator.ansi();
                packet
            },
            || CommonSetWeaponGroupPacket::new(),
        ),
        case(
            "CommonStopTradelanePacket",
            |generator| {
                let packet = CommonStopTradelanePacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.first_ring.set(ObjectId::new(generator.u32()));
                packet.second_ring.set(ObjectId::new(generator.u32()));
                packet
            },
            || CommonStopTradelanePacket::new(),
        ),
        case(
            "CommonTractorObjectsPacket",
            |generator| {
                let packet = CommonTractorObjectsPacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.tractor.set(generator.u16());
                let count = generator.count(4);
                for _ in 0..count {
                    packet
                        .objects
                        .borrow_mut()
                        .push(ObjectId::new(generator.u32()));
                }
                packet
            },
            || CommonTractorObjectsPacket::new(),
        ),
        case(
            "CommonUpdateObjectPacket",
            |generator| {
                let packet = CommonUpdateObjectPacket::new();
                let mut data = packet.data.get();
                data.state = BehaviorType(generator.i8() as i32);
                data.object_id = ObjectId::new(generator.u32());
                data.motion.position = generator.vector();
                data.motion.orientation = generator.quaternion();
                data.motion.velocity = generator.vector();
                data.motion.angular_velocity = generator.vector();
                data.throttle = generator.unit();
                packet.data.set(data);
                packet
            },
            || CommonUpdateObjectPacket::new(),
        ),
        case(
            "ServerCancelMusicPacket",
            |_| ServerCancelMusicPacket::new(),
            || ServerCancelMusicPacket::new(),
        ),
        case(
            "ServerCharacterInfoPacket",
            |generator| {
                let packet = ServerCharacterInfoPacket::new();
                let count = generator.count(2);
                let mut characters = Vec::new();
                for _ in 0..count {
                    let character = ServerCharacterInfoPacketCharacter::new();
                    *character.id.borrow_mut() = CharacterId::new_name(Some(&generator.ansi()));
                    character.is_new_game.set(generator.bool());
                    character.is_auto_save.set(generator.bool());
                    character.in_use.set(generator.bool());
                    character.story.set(generator.bool());
                    *character.name.borrow_mut() = generator.text();
                    *character.description.borrow_mut() = generator.text();
                    character
                        .description_string_id
                        .set(StringId(generator.u32()));
                    character.time_low.set(generator.u32());
                    character.time_high.set(generator.u32());
                    character.ship.set(ArchetypeId::new(generator.u32()));
                    character.money.set(generator.u32());
                    character.system.set(SystemId::new(generator.u32()));
                    character.base_2.set(BaseId::new(generator.u32()));
                    character.room.set(RoomId::new(generator.u32()));
                    character.voice.set(generator.u32());
                    character.rank.set(generator.u32());
                    character.hull_status.set(generator.fraction());
                    if generator.bool() {
                        *character.comm_costume.borrow_mut() = Some(common_costume(generator));
                    }
                    if generator.bool() {
                        *character.base_costume.borrow_mut() = Some(common_costume(generator));
                    }
                    let items = generator.count(3);
                    for _ in 0..items {
                        character.equipment.add(&common_equip_item(generator));
                    }
                    let groups = generator.count(2);
                    for _ in 0..groups {
                        let group = CollisionGroupState {
                            id: generator.u16(),
                            health: generator.fraction(),
                        };
                        character.collision_groups.borrow_mut().push(group);
                    }
                    characters.push(character);
                }
                packet.set_characters(&characters);
                packet.failed_saves.set(generator.u32());
                packet
            },
            || ServerCharacterInfoPacket::new(),
        ),
        case(
            "ServerConnectResponsePacket",
            |generator| {
                let packet = ServerConnectResponsePacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ServerConnectResponsePacket::new(),
        ),
        case(
            "ServerCreateLootPacket",
            |generator| {
                let packet = ServerCreateLootPacket::new();
                packet.owner_id.set(ObjectId::new(generator.u32()));
                packet.reason.set(LootKind(generator.pick(6) as u32));
                let count = generator.count(3);
                for _ in 0..count {
                    let mut item = ServerCreateLootPacketItem::new();
                    item.id = ObjectId::new(generator.u32());
                    item.contents_archetype_id = ArchetypeId::new(generator.u32());
                    item.contents_hit_points = generator.f32();
                    item.units = generator.u16();
                    item.archetype_id = ArchetypeId::new(generator.u32());
                    item.hit_points = generator.f32();
                    item.name = StringId(generator.u32());
                    item.position = generator.vector();
                    item.velocity = generator.vector();
                    item.orientation = generator.quaternion();
                    item.flagged = generator.bool();
                    item.temporary = generator.bool();
                    packet.add_item(item);
                }
                packet
            },
            || ServerCreateLootPacket::new(),
        ),
        case(
            "ServerCreateSolarPacket",
            |generator| {
                let packet = ServerCreateSolarPacket::new();
                fill_create_object(generator, packet.as_ref());
                packet.flagged.set(generator.bool());
                fill_text(generator, &packet.first_name);
                fill_text(generator, &packet.second_name);
                packet
                    .affiliation
                    .set(ReputationGroupId::new(generator.u32()));
                packet.attitude.set(generator.unit());
                packet
            },
            || ServerCreateSolarPacket::new(),
        ),
        case(
            "ServerDamageObjectPacket",
            |generator| {
                let packet = ServerDamageObjectPacket::new();
                packet.object.set(ObjectId::new(generator.u32()));
                packet.damage.destroyed.set(generator.bool());
                packet.damage.cause.set(DamageCause(generator.i32()));
                packet
                    .damage
                    .inflictor_id
                    .set(ObjectId::new(generator.u32()));
                let count = generator.count(3);
                for _ in 0..count {
                    let sub_object_id = generator.u16();
                    let health = generator.f32();
                    let fate = DamageEntrySubObjectFate(generator.pick(6));
                    packet.damage.damage_entries.borrow_mut().push(
                        DamageEntry::new_sub_object_id_health_fate(sub_object_id, health, fate),
                    );
                }
                packet
            },
            || ServerDamageObjectPacket::new(),
        ),
        case(
            "ServerFormationUpdatePacket",
            |generator| {
                let packet = ServerFormationUpdatePacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.offset.set(generator.vector());
                packet
            },
            || ServerFormationUpdatePacket::new(),
        ),
        case(
            "ServerGameflowCompleteAmbientScriptListPacket",
            |generator| {
                let packet = ServerGameflowCompleteAmbientScriptListPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ServerGameflowCompleteAmbientScriptListPacket::new(),
        ),
        case(
            "ServerGameflowCompleteCharacterListPacket",
            |generator| {
                let packet = ServerGameflowCompleteCharacterListPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ServerGameflowCompleteCharacterListPacket::new(),
        ),
        case(
            "ServerGameflowCompleteMissionComputerListPacket",
            |generator| {
                let packet = ServerGameflowCompleteMissionComputerListPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ServerGameflowCompleteMissionComputerListPacket::new(),
        ),
        case(
            "ServerGameflowCompleteNewsBroadcastListPacket",
            |generator| {
                let packet = ServerGameflowCompleteNewsBroadcastListPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ServerGameflowCompleteNewsBroadcastListPacket::new(),
        ),
        case(
            "ServerGameflowCompleteScriptBehaviorListPacket",
            |generator| {
                let packet = ServerGameflowCompleteScriptBehaviorListPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ServerGameflowCompleteScriptBehaviorListPacket::new(),
        ),
        case(
            "ServerGameflowDestroyAmbientScriptPacket",
            |generator| {
                let packet = ServerGameflowDestroyAmbientScriptPacket::new();
                packet.value_pair_packet_base().first.set(generator.u32());
                packet.value_pair_packet_base().second.set(generator.u32());
                packet
            },
            || ServerGameflowDestroyAmbientScriptPacket::new(),
        ),
        case(
            "ServerGameflowDestroyCharacterPacket",
            |generator| {
                let packet = ServerGameflowDestroyCharacterPacket::new();
                packet.value_pair_packet_base().first.set(generator.u32());
                packet.value_pair_packet_base().second.set(generator.u32());
                packet
            },
            || ServerGameflowDestroyCharacterPacket::new(),
        ),
        case(
            "ServerGameflowDestroyMissionComputerPacket",
            |generator| {
                let packet = ServerGameflowDestroyMissionComputerPacket::new();
                packet.value_pair_packet_base().first.set(generator.u32());
                packet.value_pair_packet_base().second.set(generator.u32());
                packet
            },
            || ServerGameflowDestroyMissionComputerPacket::new(),
        ),
        case(
            "ServerGameflowDestroyNewsBroadcastPacket",
            |generator| {
                let packet = ServerGameflowDestroyNewsBroadcastPacket::new();
                packet.value_pair_packet_base().first.set(generator.u32());
                packet.value_pair_packet_base().second.set(generator.u32());
                packet
            },
            || ServerGameflowDestroyNewsBroadcastPacket::new(),
        ),
        case(
            "ServerGameflowDestroyScriptBehaviorPacket",
            |generator| {
                let packet = ServerGameflowDestroyScriptBehaviorPacket::new();
                packet.value_pair_packet_base().first.set(generator.u32());
                packet.value_pair_packet_base().second.set(generator.u32());
                packet
            },
            || ServerGameflowDestroyScriptBehaviorPacket::new(),
        ),
        case(
            "ServerGameflowMissionVendorAcceptancePacket",
            |generator| {
                let packet = ServerGameflowMissionVendorAcceptancePacket::new();
                packet.acceptance.mission.set(generator.u32());
                packet.acceptance.base_2.set(BaseId::new(generator.u32()));
                packet.acceptance.accepted.set(generator.bool());
                fill_text(generator, &packet.acceptance.text);
                packet
            },
            || ServerGameflowMissionVendorAcceptancePacket::new(),
        ),
        case(
            "ServerGameflowMissionVendorWhyEmptyPacket",
            |generator| {
                let packet = ServerGameflowMissionVendorWhyEmptyPacket::new();
                packet
                    .reason
                    .set(MissionVendorEmptyReason(generator.u8() as i32));
                packet
            },
            || ServerGameflowMissionVendorWhyEmptyPacket::new(),
        ),
        case(
            "ServerGameflowScriptBehaviorPacket",
            |generator| {
                let packet = ServerGameflowScriptBehaviorPacket::new();
                let behavior = &packet.behavior;
                behavior.id.set(generator.u32());
                behavior.room.set(RoomId::new(generator.u32()));
                behavior.place_entities.set(generator.bool());
                behavior.autoplay.set(generator.bool());
                behavior.skippable.set(generator.bool());
                behavior.relocate_location.set(RoomId::new(generator.u32()));
                behavior.start_room.set(RoomId::new(generator.u32()));
                behavior.bind_character.set(generator.bool());
                behavior.character_count.set(generator.count(3));
                for index in 0..behavior.character_count.get() as usize {
                    behavior.characters.borrow_mut()[index] = generator.u32();
                    behavior.fixtures.borrow_mut()[index] = generator.ansi();
                }
                behavior.script_line_count.set(generator.count(3));
                for index in 0..behavior.script_line_count.get() as usize {
                    behavior.script_lines.borrow_mut()[index] = generator.ansi();
                    behavior.script_line_types.borrow_mut()[index] =
                        enum_of::<SequenceScriptType>(generator.pick(7));
                }
                behavior
                    .offer_kind
                    .set(enum_of::<BehaviorOfferKind>(generator.pick(6)));
                behavior.user.set(generator.u32());
                behavior
                    .response_type
                    .set(enum_of::<OfferResponseType>(generator.pick(3)));
                fill_text(generator, &behavior.offer_text);
                fill_text(generator, &behavior.offer_information);
                behavior.rtc.set(generator.u32());
                packet
            },
            || ServerGameflowScriptBehaviorPacket::new(),
        ),
        case(
            "ServerGameflowUpdateAmbientScriptPacket",
            |generator| {
                let packet = ServerGameflowUpdateAmbientScriptPacket::new();
                packet.script.id.set(generator.u32());
                packet.script.room.set(RoomId::new(generator.u32()));
                packet
                    .script
                    .r#type
                    .set(enum_of::<AmbientScriptType>(generator.pick(4)));
                packet.script.r#loop.set(generator.bool());
                *packet.script.name.borrow_mut() = generator.ansi();
                packet
            },
            || ServerGameflowUpdateAmbientScriptPacket::new(),
        ),
        case(
            "ServerGameflowUpdateCharacterPacket",
            |generator| {
                let packet = ServerGameflowUpdateCharacterPacket::new();
                let character = &packet.character;
                character.id.set(generator.u32());
                character.client.set(ClientId::new(generator.u32()));
                character.room.set(RoomId::new(generator.u32()));
                character.individual_name.set(StringId(generator.u32()));
                character
                    .affiliation
                    .set(ReputationGroupId::new(generator.u32()));
                *character.name.borrow_mut() = generator.text();
                {
                    let mut costume = character.costume.borrow_mut();
                    costume.head = generator.u32();
                    costume.body = generator.u32();
                    costume.left_hand = generator.u32();
                    costume.right_hand = generator.u32();
                }
                let accessories = generator.count(3);
                let ids: Vec<u32> = (0..accessories).map(|_| generator.u32()).collect();
                character.costume.borrow_mut().set_accessories(&ids);
                *character.script.borrow_mut() = generator.ansi();
                character.behavior.set(generator.i32());
                *character.placement.borrow_mut() = generator.ansi();
                character
                    .occupancy
                    .set(enum_of::<Occupancy>(generator.pick(4) - 1));
                character
                    .posture
                    .set(enum_of::<Posture>(generator.pick(5) - 1));
                character.voice.set(generator.u32());
                packet
            },
            || ServerGameflowUpdateCharacterPacket::new(),
        ),
        case(
            "ServerGameflowUpdateMissionComputerPacket",
            |generator| {
                let packet = ServerGameflowUpdateMissionComputerPacket::new();
                let mission = &packet.mission;
                mission.id.set(generator.u32());
                mission.base_2.set(BaseId::new(generator.u32()));
                mission.offer_id.set(generator.u32());
                mission
                    .response_type
                    .set(enum_of::<OfferResponseType>(generator.pick(3)));
                mission.mission_type.set(MissionKind(generator.u8()));
                fill_text(generator, &mission.destination);
                fill_text(generator, &mission.title);
                fill_text(generator, &mission.text);
                mission.reward.set(generator.u32());
                packet
            },
            || ServerGameflowUpdateMissionComputerPacket::new(),
        ),
        case(
            "ServerGameflowUpdateNewsBroadcastPacket",
            |generator| {
                let packet = ServerGameflowUpdateNewsBroadcastPacket::new();
                let news = &packet.news;
                news.id.set(generator.u32());
                news.base_2.set(BaseId::new(generator.u32()));
                news.breaking.set(generator.bool());
                news.autoselect.set(generator.bool());
                news.icon.set(NewsIcon(generator.i32()));
                fill_text(generator, &news.category);
                fill_text(generator, &news.headline);
                fill_text(generator, &news.text);
                *news.logo.borrow_mut() = generator.ansi();
                news.audio.set(generator.u32());
                packet
            },
            || ServerGameflowUpdateNewsBroadcastPacket::new(),
        ),
    ]
}
