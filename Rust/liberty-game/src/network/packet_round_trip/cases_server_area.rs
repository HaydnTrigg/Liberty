use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::content::MissionKind;
use crate::network::Packet;
use crate::network::PacketEnum;
use crate::network::PacketType;
use crate::network::packet_round_trip::Gen;
use crate::network::packet_round_trip::PacketCase;
use crate::network::packet_round_trip::case;
use crate::server::ActivateObjectPacket;
use crate::server::BurnFusePacket;
use crate::server::CharacterSelectVerifiedPacket;
use crate::server::CreateGuidedPacket;
use crate::server::CreateMinePacket;
use crate::server::DestroyObjectPacket;
use crate::server::DestroyType;
use crate::server::DirectiveKind;
use crate::server::ExplodeAsteroidMinePacket;
use crate::server::GotoType;
use crate::server::ItemTractoredPacket;
use crate::server::LandPacket;
use crate::server::LaunchPacket;
use crate::server::LoginResponseCode;
use crate::server::LoginResponsePacket;
use crate::server::MissionMessageType;
use crate::server::MissionObjectiveText;
use crate::server::ObjectiveState;
use crate::server::RequestSpaceScriptPacket;
use crate::server::SessionSettings;
use crate::server::SetCameraPacket;
use crate::server::SetDirectivePacket;
use crate::server::SetMissionMessagePacket;
use crate::server::SetMissionObjectiveStatePacket;
use crate::server::SetMissionObjectivesPacket;
use crate::server::SystemSwitchInPacket;
use crate::server::SystemSwitchOutPacket;
use crate::server::UseItemPacket;
use std::rc::Rc;

fn object(generator: &mut Gen) -> ObjectId {
    ObjectId::new(generator.u32())
}

fn fill_mine(generator: &mut Gen, packet: &CreateMinePacket) {
    packet.id.set(object(generator));
    packet.archetype_id.set(ArchetypeId::new(generator.u32()));
    packet.owner_id.set(object(generator));
    packet.launcher_id.set(generator.u16());
    packet.position.set(generator.vector());
    packet.orientation.set(generator.quaternion());
    packet.velocity.set(generator.vector());
    packet.angular_velocity.set(generator.vector());
}

pub fn cases() -> Vec<PacketCase> {
    vec![
        case(
            "ActivateObjectPacket",
            |generator| {
                let packet = ActivateObjectPacket::new();
                packet.id.set(object(generator));
                packet.active.set(generator.bool());
                packet.dock_point_or_ship.set(generator.u32());
                packet
            },
            || ActivateObjectPacket::new(),
        ),
        case(
            "BurnFusePacket",
            |generator| {
                let packet = BurnFusePacket::new();
                packet.inflictor.set(object(generator));
                packet.object.set(object(generator));
                packet.fuse_id.set(generator.u32());
                packet.sub_object.set(generator.u16());
                packet.time.set(generator.f32());
                packet.lifetime.set(generator.f32());
                packet.ignite.set(generator.bool());
                packet
            },
            || BurnFusePacket::new(),
        ),
        case(
            "CharacterSelectVerifiedPacket",
            |generator| {
                let packet = CharacterSelectVerifiedPacket::new();
                packet.vibe.set(generator.u32());
                packet.accepted.set(generator.bool());
                packet
            },
            || CharacterSelectVerifiedPacket::new(),
        ),
        case(
            "CreateGuidedPacket",
            |generator| {
                let packet = CreateGuidedPacket::new();
                packet.id.set(object(generator));
                packet.position.set(generator.vector());
                packet.orientation.set(generator.quaternion());
                packet.target_id.set(object(generator));
                packet.target_sub_object.set(generator.u16());
                packet.archetype_id.set(ArchetypeId::new(generator.u32()));
                packet.owner_id.set(object(generator));
                packet.launcher_id.set(generator.u16());
                packet
            },
            || CreateGuidedPacket::new(),
        ),
        case(
            "CreateMinePacket",
            |generator| {
                let packet = CreateMinePacket::new();
                fill_mine(generator, &packet);
                packet
            },
            || CreateMinePacket::new(),
        ),
        case(
            "CreateMinePacket.Countermeasure",
            |generator| {
                let packet = CreateMinePacket::new();
                packet.set_type(PacketType::CreateCountermeasure);
                fill_mine(generator, &packet);
                packet
            },
            || {
                let packet = CreateMinePacket::new();
                packet.set_type(PacketType::CreateCountermeasure);
                packet as Rc<dyn Packet>
            },
        ),
        case(
            "DestroyObjectPacket",
            |generator| {
                let packet = DestroyObjectPacket::new();
                packet.id.set(object(generator));
                packet
                    .destruction
                    .set(DestroyType::from_bits(generator.pick(3) as u32));
                packet
            },
            || DestroyObjectPacket::new(),
        ),
        case(
            "ExplodeAsteroidMinePacket",
            |generator| {
                let packet = ExplodeAsteroidMinePacket::new();
                packet.asteroid_id.set(object(generator));
                packet.position.set(generator.vector());
                packet
            },
            || ExplodeAsteroidMinePacket::new(),
        ),
        case(
            "ItemTractoredPacket",
            |generator| {
                let packet = ItemTractoredPacket::new();
                packet.loot.set(object(generator));
                packet.ship.set(object(generator));
                packet.tractor.set(generator.u16());
                packet.count.set(generator.u16());
                packet
            },
            || ItemTractoredPacket::new(),
        ),
        case(
            "LandPacket",
            |generator| {
                let packet = LandPacket::new();
                packet.ship.set(object(generator));
                packet.dock_object.set(object(generator));
                packet.base_2.set(BaseId::new(generator.u32()));
                packet
            },
            || LandPacket::new(),
        ),
        case(
            "LaunchPacket",
            |generator| {
                let packet = LaunchPacket::new();
                packet.ship.set(object(generator));
                packet.dock_object.set(object(generator));
                packet.dock_index.set(generator.u32());
                packet.orientation.set(generator.quaternion());
                packet.position.set(generator.vector());
                packet
            },
            || LaunchPacket::new(),
        ),
        case(
            "LoginResponsePacket",
            |generator| {
                let packet = LoginResponsePacket::new();
                packet
                    .result
                    .set(LoginResponseCode::from_bits(generator.pick(7) as u32));
                packet.session.set(if generator.pick(2) == 0 {
                    SessionSettings::SINGLE_PLAYER
                } else {
                    SessionSettings::DEDICATED_SERVER
                });
                packet
            },
            || LoginResponsePacket::new(),
        ),
        case(
            "RequestSpaceScriptPacket",
            |generator| {
                let packet = RequestSpaceScriptPacket::new();
                packet.object.set(object(generator));
                *packet.script.borrow_mut() = generator.ansi();
                packet
            },
            || RequestSpaceScriptPacket::new(),
        ),
        case(
            "SetCameraPacket",
            |generator| {
                let packet = SetCameraPacket::new();
                packet.position.set(generator.vector());
                packet.orientation.set(generator.quaternion());
                packet
            },
            || SetCameraPacket::new(),
        ),
        case(
            "SetDirectivePacket",
            |generator| {
                let packet = SetDirectivePacket::new();
                packet
                    .kind
                    .set(DirectiveKind::from_bits(generator.pick(6) as u32));
                packet.dock_use_index.set(generator.bool());
                packet.delay_time.set(generator.f32());
                packet.dock_target.set(object(generator));
                packet.dock_direction_ring.set(object(generator));
                packet.dock_index.set(generator.i32());
                packet.pace_object.set(object(generator));
                packet.pace_near_distance.set(generator.f32());
                packet.pace_far_distance.set(generator.f32());
                packet.follow_target.set(object(generator));
                packet.follow_distance.set(generator.f32());
                packet.follow_offset.set(generator.vector());
                packet.follow_max_range.set(generator.f32());
                packet
                    .goto_type
                    .set(GotoType::from_bits(generator.pick(4) as u32));
                packet.goto_position.set(generator.vector());
                packet.goto_target.set(object(generator));
                packet.goto_spline0.set(generator.vector());
                packet.goto_spline1.set(generator.vector());
                packet.goto_spline2.set(generator.vector());
                packet.goto_spline3.set(generator.vector());
                packet.goto_range.set(generator.f32());
                packet.goto_thrust.set(generator.f32());
                packet.goto_keep_moving.set(generator.bool());
                packet.goto_force_cruise.set(generator.bool());
                packet.goto_no_cruise.set(generator.bool());
                packet.goto_no_avoidance.set(generator.bool());
                packet
            },
            || SetDirectivePacket::new(),
        ),
        case(
            "SetMissionMessagePacket",
            |generator| {
                let packet = SetMissionMessagePacket::new();
                packet
                    .kind
                    .set(MissionMessageType::from_bits(generator.pick(9) as u32));
                packet
            },
            || SetMissionMessagePacket::new(),
        ),
        case(
            "SetMissionObjectiveStatePacket",
            |generator| {
                let packet = SetMissionObjectiveStatePacket::new();
                packet.mission_id.set(generator.u32());
                packet.objective.set(generator.u8());
                packet
                    .state
                    .set(ObjectiveState::from_number(generator.u16() as u32));
                packet
            },
            || SetMissionObjectiveStatePacket::new(),
        ),
        case(
            "SetMissionObjectivesPacket",
            |generator| {
                let packet = SetMissionObjectivesPacket::new();
                packet.mission_id.set(generator.u32());
                packet.mission_type.set(MissionKind(generator.u8()));
                let count = generator.count(3);
                packet.objective_count.set(count as u32);
                let mut objectives = Vec::new();
                for _ in 0..count {
                    let objective = MissionObjectiveText::new();
                    objective
                        .state
                        .set(ObjectiveState::from_number(generator.u8() as u32));
                    objectives.push(objective);
                }
                *packet.objectives.borrow_mut() = objectives;
                packet
            },
            || SetMissionObjectivesPacket::new(),
        ),
        case(
            "SystemSwitchInPacket",
            |generator| {
                let packet = SystemSwitchInPacket::new();
                packet.ship.set(object(generator));
                packet.gate_type.set(ObjectType(generator.u32()));
                packet.position.set(generator.vector());
                packet.orientation.set(generator.quaternion());
                packet
            },
            || SystemSwitchInPacket::new(),
        ),
        case(
            "SystemSwitchOutPacket",
            |generator| {
                let packet = SystemSwitchOutPacket::new();
                packet.ship.set(object(generator));
                packet.gate.set(object(generator));
                packet
            },
            || SystemSwitchOutPacket::new(),
        ),
        case(
            "UseItemPacket",
            |generator| {
                let packet = UseItemPacket::new();
                packet.ship.set(object(generator));
                packet.id.set(generator.u16());
                packet.count.set(generator.u16());
                packet
            },
            || UseItemPacket::new(),
        ),
    ]
}
