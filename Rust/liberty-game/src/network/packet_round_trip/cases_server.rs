use crate::common::ArchetypeId;
use crate::common::ClientId;
use crate::common::CollisionGroupState;
use crate::common::Costume;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::ai::BehaviorType;
use crate::network::PacketEquipItem;
use crate::network::PacketEquipList;
use crate::network::PlayerListAction;
use crate::network::ServerClockPongPacket;
use crate::network::ServerLoadHintPacket;
use crate::network::ServerMarkObjectPacket;
use crate::network::ServerMiscellaneousObjectUpdatePacket;
use crate::network::ServerMissionSaveAPacket;
use crate::network::ServerObjectCargoUpdatePacket;
use crate::network::ServerPlaySoundEffectPacket;
use crate::network::ServerPlayerListPacket;
use crate::network::ServerRemoteObjectCargoUpdatePacket;
use crate::network::ServerRequestCreateShipResponsePacket;
use crate::network::ServerRequestReturnedPacket;
use crate::network::ServerRevertCameraPacket;
use crate::network::ServerScanNotifyPacket;
use crate::network::ServerSendCommPacket;
use crate::network::ServerSendNeuroNetMessagePacket;
use crate::network::ServerSetAddItemPacket;
use crate::network::ServerSetCollisionGroupsPacket;
use crate::network::ServerSetEquipmentPacket;
use crate::network::ServerSetHullStatusPacket;
use crate::network::ServerSetManeuversPacket;
use crate::network::ServerSetMusicPacket;
use crate::network::ServerSetRemoveItemPacket;
use crate::network::ServerSetReputationPacket;
use crate::network::ServerSetShipArchetypePacket;
use crate::network::ServerSetStartRoomPacket;
use crate::network::ServerTimePacket;
use crate::network::packet_round_trip::Gen;
use crate::network::packet_round_trip::PacketCase;
use crate::network::packet_round_trip::case;
use crate::server::ReputationRelation;
use crate::server::space::ShipRequest;
use std::rc::Rc;

fn fill_equipment(generator: &mut Gen, list: &Rc<PacketEquipList>) {
    let items = generator.count(3);
    for _ in 0..items {
        let item = PacketEquipItem::new();
        item.count.set(generator.i32());
        item.status.set(generator.f32());
        item.archetype_id.set(ArchetypeId::new(generator.u32()));
        item.sub_object_id.set(generator.u16());
        item.equipped.set(generator.bool());
        item.temporary.set(generator.bool());
        *item.hardpoint.borrow_mut() = match generator.pick(3) {
            0 => None,
            1 => Some("HpWeapon02".to_string()),
            _ => Some(generator.ansi()),
        };
        list.add(&item);
    }
}

fn accessories(generator: &mut Gen) -> Vec<u32> {
    let count = generator.count(8);
    (0..count).map(|_| generator.u32()).collect()
}

pub fn cases() -> Vec<PacketCase> {
    vec![
        case(
            "ServerLoadHintPacket",
            |generator| {
                let packet = ServerLoadHintPacket::new();
                let mut costume = Costume::default();
                costume.head = generator.u32();
                costume.body = generator.u32();
                costume.left_hand = generator.u32();
                costume.right_hand = generator.u32();
                costume.set_accessories(&accessories(generator));
                *packet.costume.borrow_mut() = costume;
                packet
            },
            || ServerLoadHintPacket::new(),
        ),
        case(
            "ServerMarkObjectPacket",
            |generator| {
                let packet = ServerMarkObjectPacket::new();
                packet.object.set(ObjectId::new(generator.u32()));
                packet.marked.set(generator.bool());
                packet
            },
            || ServerMarkObjectPacket::new(),
        ),
        case(
            "ServerMiscellaneousObjectUpdatePacket",
            |generator| {
                let packet = ServerMiscellaneousObjectUpdatePacket::new();
                if generator.bool() {
                    packet.player.set(Some(ClientId::new(generator.u32())));
                }
                if generator.bool() {
                    packet.ship.set(Some(ObjectId::new(generator.u32())));
                }
                if generator.bool() {
                    packet.rank.set(Some(generator.u16()));
                }
                if generator.bool() {
                    packet.system.set(Some(SystemId::new(generator.u32())));
                }
                if generator.bool() {
                    packet.group.set(Some(generator.u32()));
                }
                if generator.bool() {
                    let id = generator.u32();
                    let set_by = ClientId::new(generator.u32());
                    packet.mission.set(Some((id, set_by)));
                }
                if generator.bool() {
                    *packet.message_of_the_day.borrow_mut() = Some(generator.text());
                }
                if generator.bool() {
                    packet
                        .affiliation
                        .set(Some(ReputationGroupId::new(generator.u32())));
                }
                if generator.bool() {
                    let count = generator.count(4);
                    *packet.formation.borrow_mut() =
                        Some((0..count).map(|_| ObjectId::new(generator.u32())).collect());
                }
                packet
            },
            || ServerMiscellaneousObjectUpdatePacket::new(),
        ),
        case(
            "ServerMissionSaveAPacket",
            |generator| {
                let packet = ServerMissionSaveAPacket::new();
                packet.base.value.set(generator.u32());
                packet
            },
            || ServerMissionSaveAPacket::new(),
        ),
        case(
            "ServerObjectCargoUpdatePacket",
            |generator| {
                let packet = ServerObjectCargoUpdatePacket::new();
                packet.object.set(ObjectId::new(generator.u32()));
                packet.archetype_id.set(ArchetypeId::new(generator.u32()));
                packet.id.set(generator.u16());
                packet.count.set(generator.u16());
                packet.status.set(generator.f32());
                packet.temporary.set(generator.bool());
                packet
            },
            || ServerObjectCargoUpdatePacket::new(),
        ),
        case(
            "ServerPlaySoundEffectPacket",
            |generator| {
                let packet = ServerPlaySoundEffectPacket::new();
                packet.base.value.set(generator.u32());
                packet
            },
            || ServerPlaySoundEffectPacket::new(),
        ),
        case(
            "ServerPlayerListPacket",
            |generator| {
                let packet = ServerPlayerListPacket::new();
                packet
                    .action
                    .set(PlayerListAction(generator.pick(3) as u32));
                let player = ClientId::new(generator.u32());
                if generator.bool() {
                    let name = generator.text();
                    packet.set_name(Some(&name), player);
                } else {
                    packet.set_name(None, player);
                }
                packet.quiet.set(generator.bool());
                packet
            },
            || ServerPlayerListPacket::new(),
        ),
        case(
            "ServerRemoteObjectCargoUpdatePacket",
            |generator| {
                let packet = ServerRemoteObjectCargoUpdatePacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                fill_equipment(generator, &packet.base.equipment);
                packet
            },
            || ServerRemoteObjectCargoUpdatePacket::new(),
        ),
        case(
            "ServerRequestCreateShipResponsePacket",
            |generator| {
                let packet = ServerRequestCreateShipResponsePacket::new();
                packet.response.set(generator.bool());
                packet.ship.set(ObjectId::new(generator.u32()));
                packet
            },
            || ServerRequestCreateShipResponsePacket::new(),
        ),
        case(
            "ServerRequestReturnedPacket",
            |generator| {
                let packet = ServerRequestReturnedPacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet
                    .request_type
                    .set(ShipRequest(generator.pick(3) as u32));
                packet.response.set(generator.i8());
                packet.port.set(generator.i8());
                packet
            },
            || ServerRequestReturnedPacket::new(),
        ),
        case(
            "ServerRevertCameraPacket",
            |_| ServerRevertCameraPacket::new(),
            || ServerRevertCameraPacket::new(),
        ),
        case(
            "ServerScanNotifyPacket",
            |generator| {
                let packet = ServerScanNotifyPacket::new();
                packet.base.first.set(generator.u32());
                packet.base.second.set(generator.u32());
                packet
            },
            || ServerScanNotifyPacket::new(),
        ),
        case(
            "ServerSendCommPacket",
            |generator| {
                let packet = ServerSendCommPacket::new();
                packet.sender.set(ObjectId::new(generator.u32()));
                packet.receiver.set(ObjectId::new(generator.u32()));
                packet.voice.set(generator.u32());
                packet.has_costume.set(generator.bool());
                if packet.has_costume.get() {
                    let mut costume = Costume::default();
                    costume.head = generator.u32();
                    costume.body = generator.u32();
                    costume.set_accessories(&accessories(generator));
                    *packet.costume.borrow_mut() = costume;
                }
                packet.name.set(StringId(generator.u32()));
                let count = generator.count(6);
                let lines: Vec<u32> = (0..count).map(|_| generator.u32()).collect();
                packet.set_lines(&lines, count);
                packet.kind.set(StringId(generator.u32()));
                packet.radio_silence.set(generator.fraction() * 10.0);
                packet
            },
            || ServerSendCommPacket::new(),
        ),
        case(
            "ServerSendNeuroNetMessagePacket",
            |generator| {
                let packet = ServerSendNeuroNetMessagePacket::new();
                packet.base.value.set(generator.u32());
                packet
            },
            || ServerSendNeuroNetMessagePacket::new(),
        ),
        case(
            "ServerSetAddItemPacket",
            |generator| {
                let packet = ServerSetAddItemPacket::new();
                packet.archetype_id.set(ArchetypeId::new(generator.u32()));
                packet.count.set(generator.u32());
                packet.combined.set(generator.bool());
                packet.id.set(generator.u32());
                packet.status.set(generator.f32());
                packet.equipped.set(generator.bool());
                packet.temporary.set(generator.bool());
                packet.set_hardpoint(&generator.ansi());
                packet
            },
            || ServerSetAddItemPacket::new(),
        ),
        case(
            "ServerSetCollisionGroupsPacket",
            |generator| {
                let packet = ServerSetCollisionGroupsPacket::new();
                let count = generator.count(4);
                for _ in 0..count {
                    let group = CollisionGroupState {
                        id: generator.u16(),
                        health: generator.fraction(),
                    };
                    packet.base.groups.borrow_mut().push(group);
                }
                packet
            },
            || ServerSetCollisionGroupsPacket::new(),
        ),
        case(
            "ServerSetEquipmentPacket",
            |generator| {
                let packet = ServerSetEquipmentPacket::new();
                fill_equipment(generator, &packet.base.equipment);
                packet
            },
            || ServerSetEquipmentPacket::new(),
        ),
        case(
            "ServerSetHullStatusPacket",
            |generator| {
                let packet = ServerSetHullStatusPacket::new();
                packet.base.value.set(generator.f32());
                packet
            },
            || ServerSetHullStatusPacket::new(),
        ),
        case(
            "ServerSetManeuversPacket",
            |generator| {
                let packet = ServerSetManeuversPacket::new();
                packet.locked.set(generator.bool());
                *packet.disabled.borrow_mut() = (0..generator.count(4))
                    .map(|_| BehaviorType(generator.i32()))
                    .collect();
                packet
            },
            || ServerSetManeuversPacket::new(),
        ),
        case(
            "ServerTimePacket",
            |generator| {
                let packet = ServerTimePacket::new();
                packet
                    .time
                    .set(f64::from(generator.u32()) * crate::common::ServerClock::TICK);
                packet
            },
            || ServerTimePacket::new(),
        ),
        case(
            "ServerClockPongPacket",
            |generator| {
                let packet = ServerClockPongPacket::new();
                packet.sent.set(generator.f64());
                packet.time.set(generator.f64());
                packet
            },
            || ServerClockPongPacket::new(),
        ),
        case(
            "ServerSetMusicPacket",
            |generator| {
                let packet = ServerSetMusicPacket::new();
                packet.space_music.set(generator.u32());
                packet.danger_music.set(generator.u32());
                packet.battle_music.set(generator.u32());
                packet.override_music.set(generator.u32());
                packet.play_once.set(generator.bool());
                packet.cross_fade_duration.set(generator.f32());
                packet
            },
            || ServerSetMusicPacket::new(),
        ),
        case(
            "ServerSetRemoveItemPacket",
            |generator| {
                let packet = ServerSetRemoveItemPacket::new();
                packet.base.first.set(generator.u32());
                if generator.bool() {
                    packet.base.second.set(generator.u32());
                    packet.base.third.set(generator.u32());
                }
                packet
            },
            || ServerSetRemoveItemPacket::new(),
        ),
        case(
            "ServerSetReputationPacket",
            |generator| {
                let packet = ServerSetReputationPacket::new();
                packet.reputation.set(generator.u32());
                if generator.bool() {
                    packet
                        .affiliation
                        .set(ReputationGroupId::new(generator.u32()));
                }
                packet.attitude.set(generator.f32());
                packet.set_name(generator.text());
                *packet.relations.borrow_mut() = (0..generator.pick(3))
                    .map(|_| ReputationRelation {
                        group: ReputationGroupId::new(generator.u32()),
                        feeling: generator.f32(),
                    })
                    .collect();
                packet
            },
            || ServerSetReputationPacket::new(),
        ),
        case(
            "ServerSetShipArchetypePacket",
            |generator| {
                let packet = ServerSetShipArchetypePacket::new();
                packet.base.value.set(generator.u32());
                packet
            },
            || ServerSetShipArchetypePacket::new(),
        ),
        case(
            "ServerSetStartRoomPacket",
            |generator| {
                let packet = ServerSetStartRoomPacket::new();
                packet.base.first.set(generator.u32());
                packet.base.second.set(generator.u32());
                packet
            },
            || ServerSetStartRoomPacket::new(),
        ),
    ]
}
