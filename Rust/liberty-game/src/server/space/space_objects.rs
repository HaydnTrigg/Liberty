use crate::GameRandom;
use crate::common::Archetype;
use crate::common::ArchetypeEquippedObject;
use crate::common::ArchetypeId;
use crate::common::ArchetypeRoot;
use crate::common::ArchetypeShip;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::ControlExclusion;
use crate::common::Costume;
use crate::common::DamageCause;
use crate::common::DamageList;
use crate::common::Equip;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemVector;
use crate::common::EquippedObject;
use crate::common::FormationRequestResult;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::HardpointType;
use crate::common::Hierarchy;
use crate::common::IdMaker;
use crate::common::IdString;
use crate::common::LightEquip;
use crate::common::Loadout;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::ReadOnlySpaceObject;
use crate::common::ReputationVibe;
use crate::common::ScannerEquip;
use crate::common::Ship;
use crate::common::Solar;
use crate::common::StringId;
use crate::common::SubObjectIds;
use crate::common::SubObjectIdsEquipmentIdMaker;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::common::VisitState;
use crate::common::ai::BehaviorManager;
use crate::common::ai::FormationEvent;
use crate::server::CommMessage;
use crate::server::Controllers;
use crate::server::DestroyType;
use crate::server::DockHostResponse;
use crate::server::InvincibilityReason;
use crate::server::NewShipInfo;
use crate::server::NewSolarInfo;
use crate::server::RequestSpaceScriptPacket;
use crate::server::ServerModule;
use crate::server::SpaceScriptKind;
use crate::server::StarSystem;
use crate::server::space::DockMessage;
use crate::server::space::EquipmentRequest;
use crate::server::space::Invulnerability;
use crate::server::space::LootKind;
use crate::server::space::LootLaunch;
use crate::server::space::PhantomListener;
use crate::server::space::ServerObject;
use crate::server::space::ServerShip;
use crate::server::space::ServerSolar;
use crate::server::space::ServerSpace;
use crate::server::space::ShipRequest;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Default)]
pub struct CommSpeaker {
    pub voice: u32,
    pub costume: Option<Costume>,
    pub name: StringId,
}

pub struct SpaceObjects;

impl SpaceObjects {
    const MAXIMUM_SOLAR_NICKNAME_LENGTH: i32 = 63;
    const MAXIMUM_FOUND_OBJECTS: i32 = 1024;
    pub const EVERYWHERE: f32 = -1.0;
    pub fn create(ship: &mut ObjectId, ship_info: &Rc<SpaceObjectsShipInfo>) {
        let id_maker = IdMaker::get_instance();

        let Some(system) = ServerSpace::find_star_system(ship_info.system.get()) else {
            return;
        };

        let archetype = Archetype::get_ship(ship_info.archetype_id.get());
        let loadout = if ship_info.loadout.get() != 0 {
            Loadout::get(ship_info.loadout.get())
        } else {
            None
        };
        let Some(archetype) = archetype else {
            return;
        };
        if ship_info.loadout.get() != 0 && loadout.is_none() {
            return;
        }

        let create = NewShipInfo::new();
        create.flagged_client.set(ship_info.flagged_client);
        *create.info.base.costume.borrow_mut() = ship_info.costume.borrow().clone();
        create.info.base.voice_id.set(ship_info.voice_id.get());
        create.info.base.vibe.set(ship_info.vibe.get());
        create.info.rank.set(ship_info.rank.get());
        create
            .info
            .base
            .archetype_id
            .set(ship_info.archetype_id.get());
        create.info.base.position.set(ship_info.position.get());
        create
            .info
            .base
            .orientation
            .set(Quaternion::from_matrix(ship_info.orientation.get()));
        create.info.velocity.set(ship_info.velocity.get());
        create
            .info
            .angular_velocity
            .set(ship_info.angular_velocity.get());
        create.info.base.loadout.set(ship_info.loadout.get());
        create.info.base.base_2.set(ship_info.base_2.get());
        create.info.owner_player.set(ClientId::none());
        create.info.base.hit_points.set(ship_info.hit_points.get());
        archetype.get_undamaged_collision_group_list(
            &mut create.info.base.collision_groups.borrow_mut(),
        );

        let equipment_ids = SubObjectIdsEquipmentIdMaker::new();
        if let Some(loadout) = &loadout {
            equipment_ids.copy_from(&loadout.maker);
        }
        let cargo = ship_info.cargo.borrow().clone();
        Self::add_cargo_to_loadout(
            &archetype,
            &equipment_ids,
            &cargo,
            &create.info.base.equipment,
        );
        create.equipment_id_maker.copy_from(&equipment_ids);

        if !Controllers::is_controller(ship_info.controller.get()) {
            return;
        }

        create.info.base.id.set(id_maker.allocate_object_id());
        system.create_ship(&create);
        if !create.info.base.id.get().is_valid() {
            return;
        }
        *ship = create.info.base.id.get();
    }
    pub fn create_solar(solar: &mut ObjectId, solar_info: &Rc<SpaceObjectsSolarInfo>) -> bool {
        let Some(system) = ServerSpace::find_star_system(solar_info.system.get())
            .filter(|_| !solar_info.nickname.borrow().is_empty())
        else {
            return false;
        };

        let Some(archetype) = Archetype::get_solar(solar_info.archetype_id.get()) else {
            return false;
        };

        let nickname = solar_info.nickname.borrow().clone();
        let units: Vec<u16> = nickname.encode_utf16().collect();
        let nickname = if units.len() > Self::MAXIMUM_SOLAR_NICKNAME_LENGTH as usize {
            String::from_utf16_lossy(&units[..Self::MAXIMUM_SOLAR_NICKNAME_LENGTH as usize])
        } else {
            nickname
        };
        *solar = ObjectId::from_nickname(Some(&nickname));

        let create = NewSolarInfo::new();
        let mut create_nickname = create.nickname.get();
        create_nickname.id = solar.value;
        create.nickname.set(create_nickname);
        create.info.base.id.set(*solar);
        create
            .info
            .base
            .archetype_id
            .set(solar_info.archetype_id.get());
        create.info.base.hit_points.set(solar_info.hit_points.get());
        create.info.base.base_2.set(solar_info.base_2.get());
        *create.info.base.costume.borrow_mut() = solar_info.costume.borrow().clone();
        create.info.base.voice_id.set(solar_info.voice_id.get());
        create.info.base.vibe.set(solar_info.vibe.get());
        create.info.base.position.set(solar_info.position.get());
        create
            .info
            .base
            .orientation
            .set(Quaternion::from_matrix(solar_info.orientation.get()));
        create.info.base.loadout.set(solar_info.loadout.get());
        archetype.get_undamaged_collision_group_list(
            &mut create.info.base.collision_groups.borrow_mut(),
        );
        create.visit.set(solar_info.visit.get());
        create.flagged_client.set(solar_info.flagged_client);
        create.info.dynamic.set(true);
        system.create_solar(&create);
        true
    }
    pub fn create_loot(loot: &mut ObjectId, loot_info: &Rc<SpaceObjectsLootInfo>) -> bool {
        let Some(system) = ServerSpace::find_star_system(loot_info.system.get()) else {
            return false;
        };

        let launch = LootLaunch::new();
        let Some(contents) = Archetype::get_equipment(loot_info.archetype_id.get())
            .filter(|contents| contents.get_loot_appearance().is_some())
        else {
            return false;
        };
        launch.set_contents(contents);

        *loot = IdMaker::get_instance().allocate_object_id();
        launch.id.set(*loot);
        launch
            .contents_hit_points
            .set(launch.contents().archetype_root_base().hit_points.get());
        launch.units.set(loot_info.count.get());
        launch.set_crate(
            launch
                .contents()
                .get_loot_appearance()
                .expect("The contents have a loot appearance."),
        );
        launch.hit_points.set(
            launch.crate_().archetype_root_base().hit_points.get()
                * loot_info.hit_points_fraction.get(),
        );
        launch.infocard.set(loot_info.infocard.get());
        launch.velocity.set(loot_info.velocity.get());
        launch.position.set(loot_info.position.get());
        launch.orientation.set(loot_info.orientation.get());
        launch
            .angular_velocity
            .set(loot_info.angular_velocity.get());
        launch.can_ai_tractor.set(loot_info.can_ai_tractor.get());
        launch.temporary.set(loot_info.is_mission_loot.get());
        launch.flagged_client.set(loot_info.flagged_client.get());

        system.create_loot(loot_info.owner.get(), LootKind::Content, &[launch], 1);
        true
    }
    pub fn destroy(object: ObjectId, r#type: DestroyType) {
        if !object.is_valid() {
            return;
        }

        let mut found = None;
        let mut system = None;
        if !ServerSpace::find_live_object(object, &mut found, &mut system) {
            return;
        }
        let found = found.expect("The object was found.");

        if system.is_none() {
            ServerSpace::destroy_homeless_object(&found);
            return;
        }

        found.object_destroyed(r#type, ObjectId::none());
    }
    pub fn set_invincible(
        object: ObjectId,
        invincible: bool,
        vulnerable_to_players: bool,
        max_hit_points_loss: f32,
    ) {
        if invincible {
            Self::set_invulnerability(object, true, !vulnerable_to_players, max_hit_points_loss);
            return;
        }
        Self::set_invulnerability(object, false, false, 1.0);
    }
    pub fn set_invulnerability(
        object: ObjectId,
        invincible: bool,
        player_proof: bool,
        max_hit_points_loss: f32,
    ) {
        if object == ObjectId::none() {
            return;
        }

        let mut found = None;
        let mut system = None;
        if !ServerSpace::find_live_object(object, &mut found, &mut system) || system.is_none() {
            return;
        }

        let invulnerability = Invulnerability {
            id: InvincibilityReason::GameContent,
            invulnerable: invincible,
            player_proof,
            max_hit_points_loss,
        };
        found
            .expect("The object was found.")
            .set_invulnerability(invulnerability);
    }
    pub fn exists_and_alive(object: ObjectId) -> bool {
        object.is_valid() && ServerSpace::get_live_object(object).is_some()
    }
    pub fn drain_shields(object: ObjectId) {
        if !object.is_valid() {
            return;
        }

        let Some(found) = Self::live_object(object) else {
            return;
        };
        if StarSystem::as_equipped_object(Some(&found)).is_none() {
            return;
        }

        let equipped_object = StarSystem::server_equipped_object_of(found.clone())
            .expect("The object is an equipped object.");
        let damage = DamageList::new();
        damage.cause.set(DamageCause::DrainShields);
        equipped_object.destroy_shields(&damage);
        equipped_object.apply_damage_list(&damage);
    }
    pub fn get_location_orientation(
        object: ObjectId,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) -> bool {
        *position = Vector::new(0.0, 0.0, 0.0);
        if !object.is_valid() {
            return false;
        }

        let Some(found) = ServerSpace::get_live_object(object) else {
            return false;
        };
        *position = found.get_position();
        *orientation = found.get_orientation();
        true
    }
    pub fn get_location(object: ObjectId, position: &mut Vector) -> bool {
        let mut orientation = Matrix3::default();
        Self::get_location_orientation(object, position, &mut orientation)
    }
    pub fn get_motion(
        object: ObjectId,
        velocity: &mut Vector,
        angular_velocity: &mut Vector,
    ) -> bool {
        if !object.is_valid() {
            return false;
        }

        let Some(found) = ServerSpace::get_live_object(object) else {
            return false;
        };
        *velocity = found.get_velocity();
        *angular_velocity = found.get_angular_velocity();
        true
    }
    pub fn get_reputation(object: ObjectId, vibe: &mut i32) -> bool {
        if !object.is_valid() {
            return false;
        }

        let Some(found) = Self::live_object(object) else {
            return false;
        };

        let Some(equipped_object) = StarSystem::as_equipped_object(Some(&found)) else {
            return false;
        };
        *vibe = equipped_object.equipped_object_base().vibe.get();
        true
    }
    pub fn get_solar_reputation(solar: ObjectId, vibe: &mut i32) -> bool {
        let reputation = solar.value as i32;
        if !ReputationVibe::verify(reputation) {
            return false;
        }
        *vibe = reputation;
        true
    }
    pub fn get_solar_parent(solar: ObjectId, parent: &mut ObjectId) -> bool {
        *parent = ObjectId::none();
        if solar == ObjectId::none() {
            return false;
        }

        let Some(found) = ServerSpace::get_live_object(solar) else {
            return false;
        };

        let Some(common_solar) = ReadOnlySpaceObject::get_common_object(found.as_ref())
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Solar>().ok())
        else {
            return false;
        };

        let nickname = common_solar.get_parent_nickname();
        if nickname.is_empty() {
            return false;
        }

        let Some(parent_object) = ServerSpace::get_live_object(ObjectId::new(nickname.id)) else {
            return false;
        };
        *parent = parent_object.get_id();
        true
    }
    pub fn get_type(object: ObjectId, r#type: &mut ObjectType) -> bool {
        *r#type = ObjectType::None;
        if !object.is_valid() {
            return false;
        }

        let Some(found) = Self::live_object(object) else {
            return false;
        };

        let simple = ReadOnlySpaceObject::get_common_object(found.as_ref())
            .and_then(|common| StarSystem::as_simple_object(&common));
        if let Some(simple) = simple {
            *r#type = simple.get_object_type();
        }
        true
    }
    pub fn get_system(object: ObjectId, system: &mut SystemId) {
        *system = SystemId::none();
        if !object.is_valid() {
            return;
        }

        let mut found = None;
        let mut star_system = None;
        if !ServerSpace::find_live_object(object, &mut found, &mut star_system) {
            return;
        }
        *system = match star_system {
            Some(star_system) => star_system.get_id(),
            None => SystemId::none(),
        };
    }
    pub fn get_hardpoint_orientation(
        object: ObjectId,
        name: Option<&str>,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) -> bool {
        let found = if object.is_valid() {
            ServerSpace::get_live_object(object)
        } else {
            None
        };
        found.is_some_and(|found| {
            Hierarchy::hardpoint_position_orientation(
                found.get_instance().as_ref(),
                name,
                position,
                orientation,
            )
        })
    }
    pub fn get_hardpoint(object: ObjectId, name: Option<&str>, position: &mut Vector) -> bool {
        let found = if object.is_valid() {
            ServerSpace::get_live_object(object)
        } else {
            None
        };
        found.is_some_and(|found| {
            Hierarchy::hardpoint_position(found.get_instance().as_ref(), name, position)
        })
    }
    pub fn get_radius(object: ObjectId, radius: &mut f32, center: &mut Vector) -> bool {
        *radius = 0.0;
        *center = Vector::new(0.0, 0.0, 0.0);
        if !object.is_valid() {
            return false;
        }

        let Some(found) = ServerSpace::get_live_object(object) else {
            return false;
        };
        found.get_physical_radius(radius, center);
        true
    }
    pub fn get_burn_radius(object: ObjectId, radius: &mut f32, center: &mut Vector) {
        *radius = 0.0;
        *center = Vector::new(0.0, 0.0, 0.0);
        if !object.is_valid() {
            return;
        }

        let Some(found) = ServerSpace::get_live_object(object) else {
            return;
        };
        *center = found.get_position();
        found.get_atmosphere_range(radius);
    }
    pub fn get_target(object: ObjectId, target: &mut ObjectId) {
        *target = ObjectId::none();
        if !object.is_valid() {
            return;
        }

        let Some(found) = Self::live_object(object) else {
            return;
        };

        let Some(ship) = ReadOnlySpaceObject::get_common_object(found.as_ref())
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Ship>().ok())
        else {
            return;
        };

        let ship_target = ship.get_target();
        *target = match ship_target {
            Some(ship_target) => ship_target.get_id(),
            None => ObjectId::none(),
        };
    }
    pub fn get_voice_id(object: ObjectId, voice: &mut u32) {
        if object == ObjectId::none() {
            return;
        }

        let mut found = None;
        let mut system = None;
        if !ServerSpace::find_object(object, &mut found, &mut system) || system.is_none() {
            return;
        }

        let Some(live) = Self::live_object(object) else {
            return;
        };

        let Some(equipped_object) = StarSystem::as_equipped_object(Some(&live)) else {
            return;
        };
        *voice = equipped_object.equipped_object_base().voice_id.get();
    }
    pub fn send_comm(
        sender: ObjectId,
        receiver: ObjectId,
        speaker: CommSpeaker,
        lines: &[u32],
        r#type: StringId,
        delay: f32,
        global: bool,
    ) -> bool {
        if lines.is_empty() {
            return false;
        }

        let mut system = None;
        if receiver.is_valid() {
            system = ServerSpace::find_object_system(receiver);
        }
        if system.is_none() && sender.is_valid() {
            system = ServerSpace::find_object_system(sender);
        }
        let Some(system) = system else {
            return false;
        };

        let mut voice_id = speaker.voice;
        let mut comm = speaker.costume.clone();
        let mut costume_name = speaker.name;
        if sender.is_valid() {
            let from = Self::live_object(sender);
            let equipped_object = StarSystem::as_equipped_object(from.as_ref());
            if let Some(equipped_object) = equipped_object {
                if voice_id == 0 {
                    voice_id = equipped_object.equipped_object_base().voice_id.get();
                }
                if speaker.costume.is_none() {
                    comm = Some(
                        equipped_object
                            .equipped_object_base()
                            .comm_costume
                            .borrow()
                            .clone(),
                    );
                }
                costume_name = StringId::None;
            }
        }

        let Some(costume) = comm else {
            return false;
        };

        let comm = CommMessage {
            sender,
            receiver,
            voice: voice_id,
            costume,
            name: costume_name,
            lines,
            line_count: lines.len() as i32,
            r#type,
            radio_silence: delay,
        };
        system.send_comm(&comm, global);
        true
    }
    pub fn jettison_equipment(object: ObjectId, id: u16, count: i32) {
        let Some(found) = ServerSpace::find_game_object(object) else {
            return;
        };
        found.jettison_cargo(id, count as u32, ClientId::none());
    }
    pub fn activate_equipment(
        object: ObjectId,
        equipment_info: &Rc<dyn SpaceObjectsEquipmentInfo>,
    ) {
        if !object.is_valid() {
            return;
        }

        let Some(found) = ServerSpace::find_game_object(object) else {
            return;
        };

        match equipment_info
            .space_objects_equipment_info_base()
            .r#type
            .get()
        {
            EquipmentRequest::EquipmentScan => {
                let scan = (equipment_info.clone() as Rc<dyn Any>)
                    .downcast::<SpaceObjectsEquipmentScanInfo>()
                    .expect("The request is a scan.");
                if scan.target.get() != ObjectId::none() {
                    let Some(target) = ServerSpace::get_live_object(scan.target.get()) else {
                        return;
                    };
                    found.scan_cargo(&target, &scan.cargo);
                }
            }
            EquipmentRequest::EquipmentCloak => {
                let Some(equipped_object) = StarSystem::as_equipped_object(Some(&found)) else {
                    return;
                };

                let Some(equipment) = equipped_object
                    .equipped_object_base()
                    .equip_manager
                    .find_first(EquipType::CloakingDevice)
                else {
                    return;
                };
                found.toggle_item(
                    equipment.get_id(),
                    equipment_info
                        .space_objects_equipment_info_base()
                        .activate
                        .get(),
                    ClientId::none(),
                );
            }
            EquipmentRequest::EquipmentLights => {
                let Some(equipped_object) = StarSystem::as_equipped_object(Some(&found)) else {
                    return;
                };

                let mut walk = equipped_object
                    .equipped_object_base()
                    .equip_manager
                    .equipment(EquipType::Light, false);
                while walk.move_next() {
                    let equipment = walk.current();
                    let light = (equipment.clone() as Rc<dyn Any>)
                        .downcast::<LightEquip>()
                        .expect("The equipment is a light.");
                    if light.light_archetype().docking_light.get() {
                        found.toggle_item(
                            equipment.get_id(),
                            equipment_info
                                .space_objects_equipment_info_base()
                                .activate
                                .get(),
                            ClientId::none(),
                        );
                    }
                }
            }
        }
    }
    pub fn get_cargo_space_occupied(object: ObjectId, volume: &mut u32) {
        *volume = 0;
        if !object.is_valid() {
            return;
        }

        let Some(found) = Self::live_object(object) else {
            return;
        };

        let Some(ship) = ReadOnlySpaceObject::get_common_object(found.as_ref())
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Ship>().ok())
        else {
            return;
        };
        *volume = FloatConversion::float_to_int(
            ship.ship_archetype().hold_size.get() - ship.get_cargo_hold_remaining(),
        ) as u32;
    }
    pub fn get_scanner_range(object: ObjectId, cargo_scan: &mut i32) -> bool {
        if !object.is_valid() {
            return false;
        }

        let Some(found) = Self::live_object(object) else {
            return false;
        };

        let Some(ship) = ReadOnlySpaceObject::get_common_object(found.as_ref())
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Ship>().ok())
        else {
            return false;
        };

        let scanner = ship
            .equipped_object_base()
            .equip_manager
            .find_first(EquipType::Scanner)
            .map(|scanner| {
                (scanner as Rc<dyn Any>)
                    .downcast::<ScannerEquip>()
                    .expect("The equipment is a scanner.")
            });
        let Some(scanner) = scanner else {
            return false;
        };
        if scanner.is_destroyed() {
            return false;
        }

        *cargo_scan = FloatConversion::float_to_int(scanner.get_cargo_scan_range());
        true
    }
    pub fn get_docking_target(object: ObjectId, target: &mut BaseId) {
        *target = BaseId::none();
        if !object.is_valid() {
            return;
        }

        let Some(found) = Self::live_object(object) else {
            return;
        };

        let equipped_object = StarSystem::as_equipped_object(Some(&found));
        if let Some(equipped_object) = equipped_object {
            *target = equipped_object.equipped_object_base().dock_target.get();
            if !target.is_valid() {
                *target = equipped_object.equipped_object_base().base_2.get();
            }
        }
    }
    pub fn get_terminal_info(
        object: ObjectId,
        index: i32,
        terminal: &Rc<SpaceObjectsTerminalInfo>,
    ) -> bool {
        if !object.is_valid() {
            return false;
        }

        let found = Self::live_object(object);
        let Some(equipped_object) = StarSystem::as_equipped_object(found.as_ref()) else {
            return false;
        };

        let archetype = equipped_object.equipped_archetype();
        let dock_info = archetype
            .archetype_equipped_object_base()
            .dock_info
            .borrow()
            .clone();
        if index as u32 >= dock_info.len() as u32 {
            return false;
        }

        let dock = dock_info[index as usize].clone();
        *terminal.hardpoint.borrow_mut() = dock.hardpoint.borrow().value.clone();
        terminal.r#type.set(dock.r#type.get());
        true
    }
    pub fn get_archetype_id(good: GoodId, archetype_id: &mut ArchetypeId) {
        *archetype_id = GoodList::get_archetype_id(good);
    }
    pub fn get_jump_target(
        object: ObjectId,
        system: &mut SystemId,
        object_id: &mut ObjectId,
    ) -> bool {
        if !object.is_valid() {
            return false;
        }

        let Some(found) = Self::live_object(object) else {
            return false;
        };

        let Some(solar) = ReadOnlySpaceObject::get_common_object(found.as_ref())
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Solar>().ok())
            .filter(|solar| solar.is_system_gate())
        else {
            return false;
        };
        *system = solar.jump_system.get();
        *object_id = solar.jump_destination_object.get();
        true
    }
    pub fn activate_dock_point(object: ObjectId, active: bool, dock_point: i32) -> bool {
        Self::activate(object, active, dock_point as u32)
    }
    pub fn activate_lane_ring(ring: ObjectId, active: bool, ship: ObjectId) {
        Self::activate(ring, active, ship.value);
    }
    fn activate(object: ObjectId, active: bool, dock_point_or_ship: u32) -> bool {
        if !object.is_valid() {
            return false;
        }

        let mut found = None;
        let mut system = None;
        if !ServerSpace::find_live_object(object, &mut found, &mut system) {
            return false;
        }
        let found = found.expect("The object was found.");

        let mut r#type = ObjectType::None;
        found.query_object_type(&mut r#type);
        if !active && r#type == ObjectType::AirlockGate {
            return true;
        }
        found
            .required_system()
            .activate(Some(&found), active, dock_point_or_ship)
    }
    pub fn request_space_script(
        object: ObjectId,
        position: Vector,
        kind: SpaceScriptKind,
        client: ClientId,
        script: &str,
    ) {
        if !object.is_valid() {
            return;
        }

        let packet = RequestSpaceScriptPacket::new();
        packet.object.set(object);
        packet.position.set(position);
        if kind != SpaceScriptKind::None {
            packet.kind.set(kind);
        }
        let units: Vec<u16> = script.encode_utf16().collect();
        let script = if units.len() > RequestSpaceScriptPacket::MAX_SCRIPT_LENGTH as usize {
            String::from_utf16_lossy(&units[..RequestSpaceScriptPacket::MAX_SCRIPT_LENGTH as usize])
        } else {
            script.to_string()
        };
        *packet.script.borrow_mut() = crate::network::PacketBase::ansi_text(&script);
        ServerModule::current()
            .client()
            .send_request_space_script(client, &packet);
    }
    pub fn get_empty_position(
        system: SystemId,
        transform: Transform,
        radius: f32,
        range: f32,
        r#type: SpaceObjectsPositionSelectionType,
        position: &mut Vector,
    ) -> bool {
        if radius < 0.0 || range < 0.0 {
            return false;
        }

        let mut distance = radius;
        let mut found;
        loop {
            let mut ids = vec![ObjectId::default(); Self::MAXIMUM_FOUND_OBJECTS as usize];
            let mut count: u32 = 0;
            let star_system = ServerSpace::find_star_system(system);
            if let Some(star_system) = &star_system {
                count = star_system.find_objects(
                    &mut ids,
                    Self::MAXIMUM_FOUND_OBJECTS as u32,
                    transform.translation,
                    distance,
                    ObjectTypeSet::all(),
                );
            }
            if count == 0 {
                let star_system = ServerSpace::find_star_system(system);
                if let Some(star_system) = &star_system {
                    count = star_system.find_objects(
                        &mut ids,
                        Self::MAXIMUM_FOUND_OBJECTS as u32,
                        transform.translation,
                        Self::EVERYWHERE,
                        ObjectTypeSet::create(&[ObjectType::Planet]),
                    );
                }
            }

            found = false;
            let mut tries = 0;
            while tries < 10 && !found {
                tries += 1;
                let offset = match r#type {
                    SpaceObjectsPositionSelectionType::CircleXY => {
                        let angle =
                            GameRandom::next_single() as f64 * (2.0 * MathConstants::PI as f64);
                        Vector::new(
                            (angle.cos() * distance as f64) as f32,
                            (angle.sin() * distance as f64) as f32,
                            0.0,
                        )
                    }
                    SpaceObjectsPositionSelectionType::CircleYZ => {
                        let angle =
                            GameRandom::next_single() as f64 * (2.0 * MathConstants::PI as f64);
                        Vector::new(
                            0.0,
                            (angle.cos() * distance as f64) as f32,
                            (angle.sin() * distance as f64) as f32,
                        )
                    }
                    SpaceObjectsPositionSelectionType::CircleXZ => {
                        let angle =
                            GameRandom::next_single() as f64 * (2.0 * MathConstants::PI as f64);
                        Vector::new(
                            (angle.cos() * distance as f64) as f32,
                            0.0,
                            (angle.sin() * distance as f64) as f32,
                        )
                    }
                    SpaceObjectsPositionSelectionType::Box => {
                        let z = GameRandom::next_single() as f64;
                        let y = GameRandom::next_single() as f64;
                        let x = GameRandom::next_single() as f64;
                        Vector::new(
                            (distance as f64 * x) as f32,
                            (distance as f64 * y) as f32,
                            (distance as f64 * z) as f32,
                        )
                    }
                };

                *position = transform * offset;
                found = true;

                for object_index in 0..count {
                    let mut object_type = ObjectType::None;
                    let mut object_radius = 0.0f32;
                    let mut center = Vector::default();
                    Self::get_type(ids[object_index as usize], &mut object_type);
                    if object_type == ObjectType::Planet {
                        Self::get_burn_radius(
                            ids[object_index as usize],
                            &mut object_radius,
                            &mut center,
                        );
                    } else {
                        Self::get_radius(
                            ids[object_index as usize],
                            &mut object_radius,
                            &mut center,
                        );
                    }

                    if (*position - center).magnitude() - object_radius - range <= 0.0 {
                        found = false;
                        break;
                    }
                }
            }

            distance += distance;
            if !(!found && distance > 0.0) {
                break;
            }
        }

        found
    }
    pub fn is_position_empty(system: SystemId, position: Vector, radius: f32, empty: &mut bool) {
        *empty = true;
        let Some(star_system) = ServerSpace::find_star_system(system) else {
            return;
        };

        let mut ids = vec![ObjectId::default(); Self::MAXIMUM_FOUND_OBJECTS as usize];
        if star_system.find_objects(
            &mut ids,
            Self::MAXIMUM_FOUND_OBJECTS as u32,
            position,
            radius,
            ObjectTypeSet::all(),
        ) != 0
        {
            *empty = false;
            return;
        }

        let count = star_system.find_objects(
            &mut ids,
            Self::MAXIMUM_FOUND_OBJECTS as u32,
            position,
            Self::EVERYWHERE,
            ObjectTypeSet::create(&[ObjectType::Planet]),
        );
        for object_index in 0..count {
            let mut object_radius = 0.0f32;
            let mut center = Vector::default();
            Self::get_burn_radius(ids[object_index as usize], &mut object_radius, &mut center);
            if (position - center).magnitude() - object_radius <= 0.0 {
                *empty = false;
                break;
            }
        }
    }
    pub fn jump_in(ship: ObjectId, gate: ObjectId) {
        if !ship.is_valid() {
            return;
        }

        let mut object = None;
        let mut system = None;
        if !ServerSpace::find_live_object(ship, &mut object, &mut system) {
            return;
        }
        let object = object.expect("The object was found.");

        let mut gate_object = None;
        let mut gate_system = None;
        if !ServerSpace::find_live_object(gate, &mut gate_object, &mut gate_system) {
            return;
        }
        let Some(gate_object) = gate_object.filter(|gate_object| {
            ReadOnlySpaceObject::get_common_object(gate_object.as_ref())
                .is_some_and(|common| (common as Rc<dyn Any>).is::<Solar>())
        }) else {
            return;
        };

        let same_system = match (&gate_system, &system) {
            (Some(gate_system), Some(system)) => Rc::ptr_eq(gate_system, system),
            (None, None) => true,
            _ => false,
        };
        let parameters = PhysicsSystemCreateParameters::new();
        if let Some(system) = &system {
            if !same_system {
                system.remove_ship(&object, Some(&parameters));
            }
        } else {
            ServerSpace::take_homeless_object(&object, &parameters);
        }

        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        (gate_object.clone() as Rc<dyn Any>)
            .downcast::<ServerSolar>()
            .expect("The gate is a solar.")
            .get_arrival_point(&mut position, &mut orientation);

        if !same_system {
            gate_object
                .required_system()
                .add_ship(&object, &parameters, position, orientation);
        }
        gate_object
            .required_system()
            .jump_in(&object, Some(&gate_object), position, orientation);
    }
    pub fn relocate(object: ObjectId, system: SystemId, position: Vector, orientation: Matrix3) {
        if !object.is_valid() {
            return;
        }

        let mut found = None;
        let mut from = None;
        if !ServerSpace::find_live_object(object, &mut found, &mut from) {
            return;
        }
        let found = found.expect("The object was found.");

        let destination = if system.is_valid() {
            ServerSpace::find_star_system(system)
        } else {
            None
        };
        let same_system = match (&destination, &from) {
            (Some(destination), Some(from)) => Rc::ptr_eq(destination, from),
            (None, None) => true,
            _ => false,
        };

        let parameters = PhysicsSystemCreateParameters::new();
        if let Some(from) = &from {
            if !same_system {
                from.remove_ship(&found, Some(&parameters));
            }
        } else {
            ServerSpace::take_homeless_object(&found, &parameters);
        }

        if let Some(destination) = &destination {
            if !same_system {
                destination.add_ship(&found, &parameters, position, orientation);
                let ship = ReadOnlySpaceObject::get_common_object(found.as_ref())
                    .and_then(|common| (common as Rc<dyn Any>).downcast::<Ship>().ok());
                if let Some(ship) = ship {
                    ship.equipped_object_base()
                        .control_exclusion
                        .set(ControlExclusion::none());
                }
            } else {
                found
                    .common_simple_object()
                    .beam_object(position, orientation, false);
            }
        } else {
            ServerSpace::add_homeless_object(found, &parameters);
        }
    }
    pub fn launch(ship: ObjectId, from: ObjectId, dock: i32) {
        if !ship.is_valid() {
            return;
        }

        let mut object = None;
        let mut system = None;
        if !ServerSpace::find_live_object(ship, &mut object, &mut system) {
            return;
        }
        let object = object.expect("The object was found.");

        let mut base = None;
        let mut base_system = None;
        if !ServerSpace::find_live_object(from, &mut base, &mut base_system) {
            return;
        }
        let base = base.expect("The object was found.");

        let same_system = match (&base_system, &system) {
            (Some(base_system), Some(system)) => Rc::ptr_eq(base_system, system),
            (None, None) => true,
            _ => false,
        };
        if !same_system {
            let parameters = PhysicsSystemCreateParameters::new();
            if let Some(system) = &system {
                system.remove_ship(&object, Some(&parameters));
            } else {
                ServerSpace::take_homeless_object(&object, &parameters);
            }

            let orientation = Matrix3::identity();
            base.required_system().add_ship(
                &object,
                &parameters,
                Vector::new(0.0, 0.0, 0.0),
                orientation,
            );
        }

        let ship_object: Rc<dyn ServerObject> = (object.clone() as Rc<dyn Any>)
            .downcast::<ServerShip>()
            .expect("The object is a ship.");
        base.required_system().launch(
            &ship_object,
            &StarSystem::server_equipped_object_of(base.clone())
                .expect("The base is an equipped object."),
            dock,
        );
    }
    pub fn dock_request(ship: ObjectId, target: ObjectId) {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return;
        };
        object.request_event(ShipRequest::Dock, target, ObjectId::none(), true, None);
    }
    pub fn dock(ship: ObjectId, target: ObjectId, dock: i32, response: DockHostResponse) {
        if !ship.is_valid() {
            return;
        }

        let object = Self::live_object(ship);
        if let Some(object) = &object {
            let ship_object = (object.clone() as Rc<dyn Any>)
                .downcast::<ServerShip>()
                .ok();
            if let Some(ship_object) =
                ship_object.filter(|ship_object| ship_object.request_pending.get())
            {
                ship_object.dock_response(ShipRequest::Dock, response, dock);
            }

            let lights = SpaceObjectsEquipmentInfoBase::new_rc();
            lights.r#type.set(EquipmentRequest::EquipmentLights);
            lights.activate.set(
                response == DockHostResponse::ProceedDock
                    || response == DockHostResponse::DockInUse,
            );
            Self::activate_equipment(ship, &(lights as Rc<dyn SpaceObjectsEquipmentInfo>));

            if response == DockHostResponse::DockInUse {
                return;
            }

            let common_ship = ReadOnlySpaceObject::get_common_object(object.as_ref())
                .and_then(|common| (common as Rc<dyn Any>).downcast::<Ship>().ok());
            if let Some(common_ship) = common_ship {
                let followers = common_ship.followers.borrow().clone();
                for watcher in &followers {
                    let follower = watcher.get();
                    let behavior = follower
                        .as_ref()
                        .and_then(|follower| BehaviorManager::get_or_create(Some(follower)));
                    if let Some(behavior) = behavior
                        && let Some(host) = ServerSpace::get_live_object(target)
                    {
                        let message = DockMessage::new();
                        message.ship.set(ship);
                        let mut target_type = message.target_type.get();
                        host.query_object_type(&mut target_type);
                        message.target_type.set(target_type);
                        message.docking.set(dock != -1);

                        let formation = FormationEvent::new();
                        formation.dock_host_type.set(message.target_type.get());
                        formation.leader.set(message.ship.get());
                        formation.docking.set(message.docking.get());

                        behavior.receive(&(formation as Rc<dyn crate::common::BehaviorEvent>));
                    }
                }
            }
        }

        if response == DockHostResponse::DockInUse {
            return;
        }

        let Some(dock_host) = Self::live_object(target)
            .and_then(|object| StarSystem::server_equipped_object_of(object))
        else {
            return;
        };

        if dock >= 0 {
            dock_host.add_docking(dock, ship);
        } else {
            dock_host.remove_docking(dock, ship);
        }
    }
    pub fn formation_response(ship: ObjectId, response: FormationRequestResult) {
        if !ship.is_valid() {
            return;
        }

        let Some(object) = Self::live_object(ship)
            .and_then(|object| (object as Rc<dyn Any>).downcast::<ServerShip>().ok())
        else {
            return;
        };
        object.formation_response(response);
    }
    pub fn lane_response(ship: ObjectId, response: DockHostResponse) {
        if !ship.is_valid() {
            return;
        }

        let Some(object) = Self::live_object(ship)
            .and_then(|object| (object as Rc<dyn Any>).downcast::<ServerShip>().ok())
        else {
            return;
        };
        object.dock_response(ShipRequest::Lane, response, 0);
    }
    pub fn get_relative_health(object: ObjectId, health: &mut f32) {
        *health = 0.0;
        if object == ObjectId::none() {
            return;
        }

        let Some(found) = ServerSpace::get_live_object(object) else {
            return;
        };
        found.get_status(health);
    }
    pub fn set_relative_health(object: ObjectId, health: f32) {
        if health < 0.0 || health > 1.0 || object == ObjectId::none() {
            return;
        }

        let Some(found) = Self::live_object(object) else {
            return;
        };
        found.set_relative_health(health);
    }
    pub fn get_health(object: ObjectId, hit_points: &mut f32, max_hit_points: &mut f32) {
        *max_hit_points = 0.0;
        *hit_points = 0.0;
        if !object.is_valid() {
            return;
        }

        let Some(found) = ServerSpace::get_live_object(object) else {
            return;
        };
        found.get_status_max_hit_points(hit_points, max_hit_points);
    }
    pub fn get_tradelane_next_and_previous(
        ring: ObjectId,
        next: &mut ObjectId,
        previous: &mut ObjectId,
    ) -> bool {
        if !ring.is_valid() {
            return false;
        }

        let Some(found) = Self::live_object(ring) else {
            return false;
        };

        let Some(solar) = ReadOnlySpaceObject::get_common_object(found.as_ref())
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Solar>().ok())
        else {
            return false;
        };
        *next = solar.next_ring.get();
        *previous = solar.previous_ring.get();
        true
    }
    pub fn light_fuse(object: ObjectId, fuse: Option<&str>, delay: f32) {
        if object == ObjectId::none() {
            return;
        }

        let live = Self::live_object(object);
        if StarSystem::as_equipped_object(live.as_ref()).is_none() {
            return;
        }
        let found = StarSystem::server_equipped_object_of(live.expect("The object is live."))
            .expect("The object is an equipped object.");
        found.light_fuse(
            ObjectId::none(),
            IdString::new_name(fuse),
            SubObjectIds::NONE,
            delay,
            -1.0,
        );
    }
    pub fn live_object(id: ObjectId) -> Option<Rc<dyn ServerObject>> {
        ServerSpace::get_live_object(id).map(|object| {
            StarSystem::server_object_of(object).expect("The object is a server object.")
        })
    }
    pub fn find_phantom(handle: Option<&Rc<PhantomListener>>) -> i32 {
        let Some(handle) = handle else {
            return -1;
        };
        match ServerModule::current()
            .phantoms
            .borrow()
            .iter()
            .position(|listener| Rc::ptr_eq(listener, handle))
        {
            Some(index) => index as i32,
            None => -1,
        }
    }
    pub fn add_cargo_to_loadout(
        ship: &Rc<ArchetypeShip>,
        maker: &Rc<SubObjectIdsEquipmentIdMaker>,
        cargo: &[Rc<SpaceObjectsCargoDescription>],
        equipment: &Rc<EquipmentItemVector>,
    ) {
        let legal = ship.get_legal_hardpoints(HardpointType::CargoPod);
        if let Some(hardpoints) = legal.filter(|legal| !legal.is_empty()) {
            let hardpoint_count = hardpoints.len() as i32;
            let mut goods = 0;

            for entry in cargo {
                let good = GoodList::find_by_id(entry.good.get());
                let item = good
                    .as_ref()
                    .and_then(|good| Archetype::get_equipment(good.archetype_id.get()));
                let (Some(good), Some(item)) = (good, item) else {
                    return;
                };
                let archetype_id = good.archetype_id.get();

                let Some(pod) = item.get_pod_appearance() else {
                    Log::warning(&format!(
                        "Equipment({}) has no pod_appearance.  Transport loadout aborted.",
                        item.archetype_root_base().nickname.get().get_string()
                    ));
                    return;
                };

                let count = entry.count.get();
                let per_pod = FloatConversion::float_to_int(count as f32 / hardpoint_count as f32);
                let mut remaining = count;

                for hardpoint in &hardpoints {
                    let mount = EquipmentItem::new();
                    equipment.equip.borrow_mut().push(mount.clone());
                    mount.id.set(maker.create_equipment_id());
                    mount.archetype_id.set(pod.get_id());
                    mount.set_count(1);
                    mount.status.set(1.0);
                    mount.set_hardpoint(hardpoint);
                    mount.equipped.set(true);

                    let contents = EquipmentItem::new();
                    equipment.equip.borrow_mut().push(contents.clone());
                    contents.id.set(maker.create_equipment_id());
                    contents.archetype_id.set(archetype_id);
                    contents.status.set(1.0);
                    contents.set_hardpoint(hardpoint);
                    contents.equipped.set(false);
                    contents.set_count(per_pod);

                    remaining = remaining.wrapping_sub(per_pod as u32);
                }

                let last = equipment
                    .equip
                    .borrow()
                    .last()
                    .cloned()
                    .expect("The equipment has items.");
                last.set_count((remaining as i32).wrapping_add(per_pod));

                goods += 1;
                if goods > 1 {
                    return;
                }
            }
        } else {
            for entry in cargo {
                let item = EquipmentItem::new();
                equipment.equip.borrow_mut().push(item.clone());
                item.id.set(maker.create_equipment_id());
                item.archetype_id
                    .set(GoodList::get_archetype_id(entry.good.get()));
                item.set_count(entry.count.get() as i32);
                item.status.set(1.0);
                item.make_internal();
                item.equipped.set(false);
            }
        }
    }
}

#[derive(Default)]
pub struct SpaceObjectsCargoDescription {
    pub this: Weak<Self>,
    pub good: Cell<GoodId>,
    pub count: Cell<u32>,
}

impl SpaceObjectsCargoDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            good: Cell::new(Default::default()),
            count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct SpaceObjectsEquipmentInfoBase {
    pub this: Weak<Self>,
    pub r#type: Cell<EquipmentRequest>,
    pub activate: Cell<bool>,
}

impl SpaceObjectsEquipmentInfoBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            r#type: Cell::new(Default::default()),
            activate: Cell::new(Default::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait SpaceObjectsEquipmentInfo: Any {
    fn space_objects_equipment_info_base(&self) -> &SpaceObjectsEquipmentInfoBase;
    fn space_objects_equipment_info_rc(&self) -> Rc<dyn SpaceObjectsEquipmentInfo>;
}

impl SpaceObjectsEquipmentInfo for SpaceObjectsEquipmentInfoBase {
    fn space_objects_equipment_info_base(&self) -> &SpaceObjectsEquipmentInfoBase {
        self
    }
    fn space_objects_equipment_info_rc(&self) -> Rc<dyn SpaceObjectsEquipmentInfo> {
        self.rc()
    }
}

pub struct SpaceObjectsEquipmentScanInfo {
    pub this: Weak<Self>,
    pub base: SpaceObjectsEquipmentInfoBase,
    pub target: Cell<ObjectId>,
    pub cargo: Rc<EquipmentItemVector>,
}

impl SpaceObjectsEquipmentScanInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SpaceObjectsEquipmentInfoBase::new(),
            target: Cell::new(ObjectId::none()),
            cargo: EquipmentItemVector::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.cargo.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
}

impl SpaceObjectsEquipmentInfo for SpaceObjectsEquipmentScanInfo {
    fn space_objects_equipment_info_base(&self) -> &SpaceObjectsEquipmentInfoBase {
        &self.base
    }
    fn space_objects_equipment_info_rc(&self) -> Rc<dyn SpaceObjectsEquipmentInfo> {
        self.rc()
    }
}

#[derive(Default)]
pub struct SpaceObjectsLootInfo {
    pub this: Weak<Self>,
    pub system: Cell<SystemId>,
    pub archetype_id: Cell<ArchetypeId>,
    pub infocard: Cell<StringId>,
    pub owner: Cell<ObjectId>,
    pub velocity: Cell<Vector>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub angular_velocity: Cell<Vector>,
    pub count: Cell<u32>,
    pub hit_points_fraction: Cell<f32>,
    pub can_ai_tractor: Cell<bool>,
    pub is_mission_loot: Cell<bool>,
    pub flagged_client: Cell<ClientId>,
}

impl SpaceObjectsLootInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Cell::new(Default::default()),
            archetype_id: Cell::new(Default::default()),
            infocard: Cell::new(Default::default()),
            owner: Cell::new(Default::default()),
            velocity: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            orientation: Cell::new(Matrix3::identity()),
            angular_velocity: Cell::new(Default::default()),
            count: Cell::new(Default::default()),
            hit_points_fraction: Cell::new(Default::default()),
            can_ai_tractor: Cell::new(true),
            is_mission_loot: Cell::new(Default::default()),
            flagged_client: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<SpaceObjectsLootInfo>) {
        self.system.set(other.system.get());
        self.archetype_id.set(other.archetype_id.get());
        self.infocard.set(other.infocard.get());
        self.owner.set(other.owner.get());
        self.velocity.set(other.velocity.get());
        self.position.set(other.position.get());
        self.orientation.set(other.orientation.get());
        self.angular_velocity.set(other.angular_velocity.get());
        self.count.set(other.count.get());
        self.hit_points_fraction
            .set(other.hit_points_fraction.get());
        self.can_ai_tractor.set(other.can_ai_tractor.get());
        self.is_mission_loot.set(other.is_mission_loot.get());
        self.flagged_client.set(other.flagged_client.get());
    }
}

#[derive(Default)]
pub struct SpaceObjectsTerminalInfo {
    pub this: Weak<Self>,
    pub hardpoint: RefCell<String>,
    pub r#type: Cell<TerminalType>,
}

impl SpaceObjectsTerminalInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            hardpoint: RefCell::new("".to_string()),
            r#type: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SpaceObjectsPositionSelectionType {
    #[default]
    CircleXY = 0,
    CircleYZ = 1,
    CircleXZ = 2,
    Box = 3,
}

#[derive(Default)]
pub struct SpaceObjectsShipInfo {
    pub this: Weak<Self>,
    pub controller: Cell<u32>,
    pub system: Cell<SystemId>,
    pub archetype_id: Cell<ArchetypeId>,
    pub position: Cell<Vector>,
    pub angular_velocity: Cell<Vector>,
    pub velocity: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub loadout: Cell<u32>,
    pub cargo: RefCell<Vec<Rc<SpaceObjectsCargoDescription>>>,
    pub costume: RefCell<Costume>,
    pub vibe: Cell<i32>,
    pub voice_id: Cell<u32>,
    pub base_2: Cell<BaseId>,
    pub hit_points: Cell<i32>,
    pub flagged_client: ClientId,
    pub rank: Cell<u32>,
}

impl SpaceObjectsShipInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            controller: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
            archetype_id: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            angular_velocity: Cell::new(Default::default()),
            velocity: Cell::new(Default::default()),
            orientation: Cell::new(Matrix3::identity()),
            loadout: Cell::new(Default::default()),
            cargo: RefCell::new(Vec::new()),
            costume: RefCell::new(Costume::new()),
            vibe: Cell::new(-1),
            voice_id: Cell::new(Default::default()),
            base_2: Cell::new(Default::default()),
            hit_points: Cell::new(-1),
            flagged_client: Default::default(),
            rank: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct SpaceObjectsSolarInfo {
    pub this: Weak<Self>,
    pub archetype_id: Cell<ArchetypeId>,
    pub system: Cell<SystemId>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub loadout: Cell<u32>,
    pub costume: RefCell<Costume>,
    pub vibe: Cell<i32>,
    pub voice_id: Cell<u32>,
    pub base_2: Cell<BaseId>,
    pub visit: Cell<VisitState>,
    pub hit_points: Cell<i32>,
    pub nickname: RefCell<String>,
    pub flagged_client: ClientId,
}

impl SpaceObjectsSolarInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype_id: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            orientation: Cell::new(Matrix3::identity()),
            loadout: Cell::new(Default::default()),
            costume: RefCell::new(Costume::new()),
            vibe: Cell::new(-1),
            voice_id: Cell::new(Default::default()),
            base_2: Cell::new(Default::default()),
            visit: Cell::new(VisitState::Seen),
            hit_points: Cell::new(-1),
            nickname: RefCell::new(String::new()),
            flagged_client: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
