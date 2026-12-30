use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::CollisionGroupState;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::network::CommonSetTargetPacket;
use crate::network::CreateObjectPacket;
use crate::network::PacketEquipItem;
use crate::network::ServerBoughtItemsPacket;
use crate::network::ServerCreateShipPacket;
use crate::network::ServerSetCashPacket;
use crate::network::ValuePacket;
use crate::network::packet_round_trip::Gen;
use crate::network::packet_round_trip::PacketCase;
use crate::network::packet_round_trip::case;

pub fn fill_create_object(generator: &mut Gen, packet: &dyn CreateObjectPacket) {
    let object = packet.create_object_packet_base();
    object.id.set(ObjectId::new(generator.u32()));
    object.archetype_id.set(ArchetypeId::new(generator.u32()));
    object.base_2.set(BaseId::new(generator.u32()));
    object.reputation.set(generator.i32());
    object.costume.head.set(generator.u32());
    object.costume.body.set(generator.u32());
    let accessories = generator.count(3);
    object.costume.accessory_count.set(accessories as u32);
    *object.costume.accessories.borrow_mut() = (0..accessories).map(|_| generator.u32()).collect();
    object.voice_id.set(generator.u32());
    object.position.set(generator.vector());
    object.orientation.set(generator.quaternion());
    object.hit_points.set(generator.i32());
    object.loadout.set(generator.u32());
    let items = generator.count(4);
    for _ in 0..items {
        let item = PacketEquipItem::new();
        item.archetype_id.set(ArchetypeId::new(generator.u32()));
        item.count.set(match generator.pick(3) {
            0 => 1,
            1 => generator.count(255),
            _ => generator.i32(),
        });
        item.status.set(if generator.bool() {
            1.0
        } else {
            generator.fraction()
        });
        item.sub_object_id.set(if generator.bool() {
            generator.u8() as u16
        } else {
            generator.u16()
        });
        item.equipped.set(generator.bool());
        item.temporary.set(generator.bool());
        *item.hardpoint.borrow_mut() = match generator.pick(3) {
            0 => None,
            1 => Some("HpWeapon02".to_string()),
            _ => Some(generator.ansi()),
        };
        object.equipment.add(&item);
    }
    let groups = generator.count(3);
    for _ in 0..groups {
        let group = CollisionGroupState {
            id: generator.u16(),
            health: generator.fraction(),
        };
        object.groups.borrow_mut().push(group);
    }
}

pub fn cases() -> Vec<PacketCase> {
    vec![
        case(
            "CommonSetTargetPacket",
            |generator| {
                let packet = CommonSetTargetPacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.target.set(ObjectId::new(generator.u32()));
                packet.slot.set(generator.u16());
                packet.sub_object_id.set(generator.u16());
                packet
            },
            || CommonSetTargetPacket::new(),
        ),
        case(
            "ServerBoughtItemsPacket",
            |generator| {
                let packet = ServerBoughtItemsPacket::new();
                *packet.items.borrow_mut() = (0..generator.pick(3))
                    .map(|_| generator.u32() as u16)
                    .collect();
                packet
            },
            || ServerBoughtItemsPacket::new(),
        ),
        case(
            "ServerSetCashPacket",
            |generator| {
                let packet = ServerSetCashPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ServerSetCashPacket::new(),
        ),
        case(
            "ServerCreateShipPacket",
            |generator| {
                let packet = ServerCreateShipPacket::new();
                fill_create_object(generator, packet.as_ref());
                packet.using_tradelane.set(generator.bool());
                packet.velocity.set(generator.vector());
                packet.owner_player.set(if generator.bool() {
                    ClientId::new(generator.count(255) as u32)
                } else {
                    ClientId::none()
                });
                packet.rank.set(generator.u8());
                packet.group_id.set(generator.u16());
                packet.set_name(Some(&generator.text()));
                packet
                    .affiliation
                    .set(ReputationGroupId::new(generator.u32()));
                packet.attitude.set(generator.unit());
                packet.flagged.set(generator.bool());
                packet
            },
            || ServerCreateShipPacket::new(),
        ),
    ]
}
