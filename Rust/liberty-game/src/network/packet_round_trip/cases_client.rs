use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CharacterId;
use crate::common::CollisionGroupState;
use crate::common::GoodId;
use crate::common::ObjectId;
use crate::common::OfferResponseType;
use crate::common::SystemId;
use crate::network::CharacterIdPacket;
use crate::network::ClientAbortMissionPacket;
use crate::network::ClientBadlandsObjectCollisionPacket;
use crate::network::ClientBuyGoodPacket;
use crate::network::ClientBuyShipPacket;
use crate::network::ClientCargoScanPacket;
use crate::network::ClientCommCompletePacket;
use crate::network::ClientCreateNewCharacterPacket;
use crate::network::ClientDestroyCharacterPacket;
use crate::network::ClientDockPacket;
use crate::network::ClientEnterBasePacket;
use crate::network::ClientEnterLocationPacket;
use crate::network::ClientExitBasePacket;
use crate::network::ClientExitLocationPacket;
use crate::network::ClientGameflowSelectObjectPacket;
use crate::network::ClientHailPacket;
use crate::network::ClientJumpInCompletePacket;
use crate::network::ClientLaunchCompletePacket;
use crate::network::ClientLoginPacket;
use crate::network::ClientMineAsteroidPacket;
use crate::network::ClientMissionResponsePacket;
use crate::network::ClientMissionSaveBPacket;
use crate::network::ClientMountItemPacket;
use crate::network::ClientMunitionCollisionPacket;
use crate::network::ClientObjectCollisionPacket;
use crate::network::ClientRepairPacket;
use crate::network::ClientRequestBaseInfoPacket;
use crate::network::ClientRequestCancelPacket;
use crate::network::ClientRequestChangeCashPacket;
use crate::network::ClientRequestCharacterInfoPacket;
use crate::network::ClientRequestCollisionGroupsPacket;
use crate::network::ClientRequestCreateShipPacket;
use crate::network::ClientRequestDifficultyScalePacket;
use crate::network::ClientRequestEventPacket;
use crate::network::ClientRequestHullStatusPacket;
use crate::network::ClientRequestInvincibilityPacket;
use crate::network::ClientRequestLaunchPacket;
use crate::network::ClientRequestLocationInfoPacket;
use crate::network::ClientRequestSetCashPacket;
use crate::network::ClientRequestShipArchetypePacket;
use crate::network::ClientRequestUseItemPacket;
use crate::network::ClientRtcDonePacket;
use crate::network::ClientSaveGamePacket;
use crate::network::ClientSelectCharacterPacket;
use crate::network::ClientSellGoodPacket;
use crate::network::ClientSetManeuverPacket;
use crate::network::ClientSkipAutosavePacket;
use crate::network::ClientSystemSwitchOutCompletePacket;
use crate::network::ClientUnmountItemPacket;
use crate::network::CollisionGroupListPacket;
use crate::network::EquipmentListPacket;
use crate::network::FloatPacket;
use crate::network::InfoRequestPacket;
use crate::network::PacketEnum;
use crate::network::PacketEquipItem;
use crate::network::ValuePacket;
use crate::network::ValuePairPacket;
use crate::network::ValueTripletPacket;
use crate::network::packet_round_trip::PacketCase;
use crate::network::packet_round_trip::case;
use crate::server::CommResult;
use crate::server::InvincibilityReason;
use crate::server::space::ShipRequest;

pub fn cases() -> Vec<PacketCase> {
    vec![
        case(
            "ClientAbortMissionPacket",
            |_generator| (ClientAbortMissionPacket::new()) as _,
            || ClientAbortMissionPacket::new(),
        ),
        case(
            "ClientBadlandsObjectCollisionPacket",
            |generator| {
                let packet = ClientBadlandsObjectCollisionPacket::new();
                packet.object.set(ObjectId::new(generator.u32()));
                packet.mine.set(ObjectId::new(generator.u32()));
                packet
            },
            || ClientBadlandsObjectCollisionPacket::new(),
        ),
        case(
            "ClientCargoScanPacket",
            |generator| {
                let packet = ClientCargoScanPacket::new();
                packet.value_pair_packet_base().first.set(generator.u32());
                packet.value_pair_packet_base().second.set(generator.u32());
                packet
            },
            || ClientCargoScanPacket::new(),
        ),
        case(
            "ClientCommCompletePacket",
            |generator| {
                let packet = ClientCommCompletePacket::new();
                packet.sender.set(ObjectId::new(generator.u32()));
                packet.receiver.set(ObjectId::new(generator.u32()));
                packet.line.set(generator.u32());
                packet.result.set(CommResult(generator.i32()));
                packet
            },
            || ClientCommCompletePacket::new(),
        ),
        case(
            "ClientCreateNewCharacterPacket",
            |generator| {
                let packet = ClientCreateNewCharacterPacket::new();
                *packet.data.name.borrow_mut() = generator.text();
                packet.data.nickname.set(generator.u32());
                packet.data.base_2.set(BaseId::new(generator.u32()));
                packet.data.package.set(generator.u32());
                packet.data.pilot.set(generator.u32());
                packet
            },
            || ClientCreateNewCharacterPacket::new(),
        ),
        case(
            "ClientDestroyCharacterPacket",
            |generator| {
                let packet = ClientDestroyCharacterPacket::new();
                *packet.character_id_packet_base().id.borrow_mut() =
                    CharacterId::new_name(Some(&generator.ansi()));
                packet
            },
            || ClientDestroyCharacterPacket::new(),
        ),
        case(
            "ClientDockPacket",
            |generator| {
                let packet = ClientDockPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientDockPacket::new(),
        ),
        case(
            "ClientEnterBasePacket",
            |generator| {
                let packet = ClientEnterBasePacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientEnterBasePacket::new(),
        ),
        case(
            "ClientEnterLocationPacket",
            |generator| {
                let packet = ClientEnterLocationPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientEnterLocationPacket::new(),
        ),
        case(
            "ClientExitBasePacket",
            |generator| {
                let packet = ClientExitBasePacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientExitBasePacket::new(),
        ),
        case(
            "ClientExitLocationPacket",
            |generator| {
                let packet = ClientExitLocationPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientExitLocationPacket::new(),
        ),
        case(
            "ClientGameflowSelectObjectPacket",
            |generator| {
                let packet = ClientGameflowSelectObjectPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientGameflowSelectObjectPacket::new(),
        ),
        case(
            "ClientHailPacket",
            |generator| {
                let packet = ClientHailPacket::new();
                packet
                    .value_triplet_packet_base()
                    .first
                    .set(generator.u32());
                packet
                    .value_triplet_packet_base()
                    .second
                    .set(generator.u32());
                packet
                    .value_triplet_packet_base()
                    .third
                    .set(generator.u32());
                packet
            },
            || ClientHailPacket::new(),
        ),
        case(
            "ClientJumpInCompletePacket",
            |generator| {
                let packet = ClientJumpInCompletePacket::new();
                packet.value_pair_packet_base().first.set(generator.u32());
                packet.value_pair_packet_base().second.set(generator.u32());
                packet
            },
            || ClientJumpInCompletePacket::new(),
        ),
        case(
            "ClientLaunchCompletePacket",
            |generator| {
                let packet = ClientLaunchCompletePacket::new();
                packet.value_pair_packet_base().first.set(generator.u32());
                packet.value_pair_packet_base().second.set(generator.u32());
                packet
            },
            || ClientLaunchCompletePacket::new(),
        ),
        case(
            "ClientLoginPacket",
            |generator| {
                let packet = ClientLoginPacket::new();
                *packet.data.borrow().account.borrow_mut() = generator.text();
                packet.data.borrow().new_account.set(generator.bool());
                packet
            },
            || ClientLoginPacket::new(),
        ),
        case(
            "ClientMineAsteroidPacket",
            |generator| {
                let packet = ClientMineAsteroidPacket::new();
                packet.system_id.set(SystemId::new(generator.u32()));
                packet.position.set(generator.vector());
                packet.crate_id.set(ArchetypeId::new(generator.u32()));
                packet.loot_id.set(ArchetypeId::new(generator.u32()));
                packet.count.set(generator.u32());
                packet
            },
            || ClientMineAsteroidPacket::new(),
        ),
        case(
            "ClientMissionResponsePacket",
            |generator| {
                let packet = ClientMissionResponsePacket::new();
                packet.id.set(generator.u32());
                packet
                    .kind
                    .set(<OfferResponseType as PacketEnum>::from_bits(
                        generator.pick(3) as u32,
                    ));
                packet.accepted.set(generator.bool());
                packet
            },
            || ClientMissionResponsePacket::new(),
        ),
        case(
            "ClientMissionSaveBPacket",
            |generator| {
                let packet = ClientMissionSaveBPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientMissionSaveBPacket::new(),
        ),
        case(
            "ClientMunitionCollisionPacket",
            |generator| {
                let packet = ClientMunitionCollisionPacket::new();
                packet.munition.set(ArchetypeId::new(generator.u32()));
                packet.attacker.set(ObjectId::new(generator.u32()));
                packet.target.set(ObjectId::new(generator.u32()));
                packet.sub_object.set(generator.u16());
                packet
            },
            || ClientMunitionCollisionPacket::new(),
        ),
        case(
            "ClientObjectCollisionPacket",
            |generator| {
                let packet = ClientObjectCollisionPacket::new();
                packet.target.set(ObjectId::new(generator.u32()));
                packet.sub_object.set(generator.u16());
                packet.attacker.set(ObjectId::new(generator.u32()));
                packet.damage.set(generator.f32());
                packet
            },
            || ClientObjectCollisionPacket::new(),
        ),
        case(
            "ClientBuyGoodPacket",
            |generator| {
                let packet = ClientBuyGoodPacket::new();
                packet.good.set(GoodId::new(generator.u32()));
                packet.count.set(generator.i32());
                packet.mounted.set(generator.bool());
                match generator.pick(3) {
                    0 => *packet.hardpoint.borrow_mut() = None,
                    1 => packet.set_hardpoint(&generator.ansi()),
                    _ => *packet.hardpoint.borrow_mut() = Some(generator.ansi()),
                }
                packet
            },
            || ClientBuyGoodPacket::new(),
        ),
        case(
            "ClientRequestBaseInfoPacket",
            |generator| {
                let packet = ClientRequestBaseInfoPacket::new();
                packet.info_request_packet_base().id.set(generator.u32());
                packet
                    .info_request_packet_base()
                    .enter
                    .set(generator.bool());
                packet
            },
            || ClientRequestBaseInfoPacket::new(),
        ),
        case(
            "ClientRequestCancelPacket",
            |generator| {
                let packet = ClientRequestCancelPacket::new();
                packet.request_type.set(ShipRequest(generator.u8() as u32));
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.target.set(ObjectId::new(generator.u32()));
                packet
            },
            || ClientRequestCancelPacket::new(),
        ),
        case(
            "ClientRequestChangeCashPacket",
            |generator| {
                let packet = ClientRequestChangeCashPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientRequestChangeCashPacket::new(),
        ),
        case(
            "ClientRequestCharacterInfoPacket",
            |_generator| (ClientRequestCharacterInfoPacket::new()) as _,
            || ClientRequestCharacterInfoPacket::new(),
        ),
        case(
            "ClientRequestCollisionGroupsPacket",
            |generator| {
                let packet = ClientRequestCollisionGroupsPacket::new();
                let count = generator.count(3);
                for _ in 0..count {
                    let group = CollisionGroupState {
                        id: generator.u16(),
                        health: generator.f32(),
                    };
                    packet
                        .collision_group_list_packet_base()
                        .groups
                        .borrow_mut()
                        .push(group);
                }
                packet
            },
            || ClientRequestCollisionGroupsPacket::new(),
        ),
        case(
            "ClientRequestCreateShipPacket",
            |_generator| (ClientRequestCreateShipPacket::new()) as _,
            || ClientRequestCreateShipPacket::new(),
        ),
        case(
            "ClientRequestDifficultyScalePacket",
            |generator| {
                let packet = ClientRequestDifficultyScalePacket::new();
                packet.float_packet_base().value.set(generator.f32());
                packet
            },
            || ClientRequestDifficultyScalePacket::new(),
        ),
        case(
            "ClientBuyShipPacket",
            |generator| {
                let packet = ClientBuyShipPacket::new();
                packet.package.set(GoodId::new(generator.u32()));
                let count = generator.count(3);
                for _ in 0..count {
                    let item = PacketEquipItem::new();
                    item.archetype_id.set(ArchetypeId::new(generator.u32()));
                    item.count.set(generator.i32());
                    item.status.set(generator.f32());
                    item.sub_object_id.set(generator.u16());
                    item.equipped.set(generator.bool());
                    item.temporary.set(generator.bool());
                    *item.hardpoint.borrow_mut() = if generator.bool() {
                        Some(generator.ansi())
                    } else {
                        None
                    };
                    packet.equipment_list_packet_base().equipment.add(&item);
                }
                packet
            },
            || ClientBuyShipPacket::new(),
        ),
        case(
            "ClientRequestEventPacket",
            |generator| {
                let packet = ClientRequestEventPacket::new();
                packet.request_type.set(ShipRequest(generator.u8() as u32));
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.target.set(ObjectId::new(generator.u32()));
                packet.next_ring.set(ObjectId::new(generator.u32()));
                packet.no_timeout.set(generator.bool());
                packet
            },
            || ClientRequestEventPacket::new(),
        ),
        case(
            "ClientRequestHullStatusPacket",
            |generator| {
                let packet = ClientRequestHullStatusPacket::new();
                packet.float_packet_base().value.set(generator.f32());
                packet
            },
            || ClientRequestHullStatusPacket::new(),
        ),
        case(
            "ClientRequestInvincibilityPacket",
            |generator| {
                let packet = ClientRequestInvincibilityPacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet
                    .reason
                    .set(InvincibilityReason(generator.u8() as i32));
                packet.enable.set(generator.bool());
                packet
            },
            || ClientRequestInvincibilityPacket::new(),
        ),
        case(
            "ClientRequestLaunchPacket",
            |generator| {
                let packet = ClientRequestLaunchPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientRequestLaunchPacket::new(),
        ),
        case(
            "ClientRequestLocationInfoPacket",
            |generator| {
                let packet = ClientRequestLocationInfoPacket::new();
                packet.info_request_packet_base().id.set(generator.u32());
                packet
                    .info_request_packet_base()
                    .enter
                    .set(generator.bool());
                packet
            },
            || ClientRequestLocationInfoPacket::new(),
        ),
        case(
            "ClientMountItemPacket",
            |generator| {
                let packet = ClientMountItemPacket::new();
                packet.slot_id.set(generator.u32());
                match generator.pick(3) {
                    0 => *packet.hardpoint.borrow_mut() = None,
                    1 => packet.set_hardpoint(&generator.ansi()),
                    _ => *packet.hardpoint.borrow_mut() = Some(generator.ansi()),
                }
                packet
            },
            || ClientMountItemPacket::new(),
        ),
        case(
            "ClientRepairPacket",
            |generator| {
                let packet = ClientRepairPacket::new();
                let mut request = packet.request.borrow_mut();
                request.hull = generator.bool();
                request.groups = (0..generator.pick(3))
                    .map(|_| generator.u32() as u16)
                    .collect();
                request.equipment = (0..generator.pick(3))
                    .map(|_| generator.u32() as u16)
                    .collect();
                drop(request);
                packet
            },
            || ClientRepairPacket::new(),
        ),
        case(
            "ClientUnmountItemPacket",
            |generator| {
                let packet = ClientUnmountItemPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientUnmountItemPacket::new(),
        ),
        case(
            "ClientSellGoodPacket",
            |generator| {
                let packet = ClientSellGoodPacket::new();
                packet.value_pair_packet_base().first.set(generator.u32());
                packet.value_pair_packet_base().second.set(generator.u32());
                packet
            },
            || ClientSellGoodPacket::new(),
        ),
        case(
            "ClientRequestSetCashPacket",
            |generator| {
                let packet = ClientRequestSetCashPacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientRequestSetCashPacket::new(),
        ),
        case(
            "ClientRequestShipArchetypePacket",
            |generator| {
                let packet = ClientRequestShipArchetypePacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientRequestShipArchetypePacket::new(),
        ),
        case(
            "ClientRequestUseItemPacket",
            |generator| {
                let packet = ClientRequestUseItemPacket::new();
                packet.ship.set(ObjectId::new(generator.u32()));
                packet.id.set(generator.u16());
                packet.count.set(generator.u16());
                packet
            },
            || ClientRequestUseItemPacket::new(),
        ),
        case(
            "ClientRtcDonePacket",
            |generator| {
                let packet = ClientRtcDonePacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientRtcDonePacket::new(),
        ),
        case(
            "ClientSaveGamePacket",
            |generator| {
                let packet = ClientSaveGamePacket::new();
                match generator.pick(3) {
                    0 => *packet.description.borrow_mut() = None,
                    1 => packet.set_description(Some(&generator.text())),
                    _ => *packet.description.borrow_mut() = Some(generator.text()),
                }
                packet
            },
            || ClientSaveGamePacket::new(),
        ),
        case(
            "ClientSelectCharacterPacket",
            |generator| {
                let packet = ClientSelectCharacterPacket::new();
                *packet.character_id_packet_base().id.borrow_mut() =
                    CharacterId::new_name(Some(&generator.ansi()));
                packet
            },
            || ClientSelectCharacterPacket::new(),
        ),
        case(
            "ClientSetManeuverPacket",
            |generator| {
                let packet = ClientSetManeuverPacket::new();
                packet
                    .value_triplet_packet_base()
                    .first
                    .set(generator.u32());
                packet
                    .value_triplet_packet_base()
                    .second
                    .set(generator.u32());
                packet
                    .value_triplet_packet_base()
                    .third
                    .set(generator.u32());
                packet
            },
            || ClientSetManeuverPacket::new(),
        ),
        case(
            "ClientSkipAutosavePacket",
            |_generator| (ClientSkipAutosavePacket::new()) as _,
            || ClientSkipAutosavePacket::new(),
        ),
        case(
            "ClientSystemSwitchOutCompletePacket",
            |generator| {
                let packet = ClientSystemSwitchOutCompletePacket::new();
                packet.value_packet_base().value.set(generator.u32());
                packet
            },
            || ClientSystemSwitchOutCompletePacket::new(),
        ),
    ]
}
