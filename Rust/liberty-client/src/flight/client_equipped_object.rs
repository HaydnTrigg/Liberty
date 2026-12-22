use crate::ClientMain;
use crate::flight::ActivateMode;
use crate::flight::ClientAttachedEffect;
use crate::flight::ClientCloakingDevice;
use crate::flight::ClientCounterMeasureDropper;
use crate::flight::ClientEngine;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientFuse;
use crate::flight::ClientFuseDatabase;
use crate::flight::ClientGameObject;
use crate::flight::ClientGun;
use crate::flight::ClientInternalEffect;
use crate::flight::ClientLauncher;
use crate::flight::ClientLauncherBase;
use crate::flight::ClientRepairDroid;
use crate::flight::ClientRunningLight;
use crate::flight::ClientShield;
use crate::flight::ClientSimple;
use crate::flight::ClientSimpleBase;
use crate::flight::ClientThruster;
use crate::flight::ClientTractor;
use crate::flight::ClientTradeLaneEquip;
use crate::flight::CollisionContact;
use crate::flight::Debris;
use crate::flight::DebrisType;
use crate::flight::EngineAppearance;
use crate::flight::ExplosionAction;
use crate::flight::InstanceAppearance;
use crate::flight::LodLevel;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectLod;
use crate::flight::ShipKeyCommand;
use crate::flight::Space;
use crate::flight::client_game_object::ClientObjectCast;
use crate::flight::notification_as;
use crate::interface::UserCommand;
use crate::screens::Player;
use indexmap::IndexMap;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeFuseIgnitionList;
use liberty_game::common::ArchetypeMunitionSeekerType;
use liberty_game::common::AttachedEquipBase;
use liberty_game::common::CargoEquip;
use liberty_game::common::ClientId;
use liberty_game::common::CollisionGroupTraverser;
use liberty_game::common::DamageCause;
use liberty_game::common::DamageEntrySubObjectFate;
use liberty_game::common::DamageList;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::Fuse;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::GunEquip;
use liberty_game::common::INotify;
use liberty_game::common::IdString;
use liberty_game::common::LauncherEquip;
use liberty_game::common::LauncherEquipBase;
use liberty_game::common::Loot;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ShieldEquip;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::SpaceObject;
use liberty_game::common::StrafeDirection;
use liberty_game::common::SubObjectIds;
use liberty_game::common::TractorEquip;
use liberty_game::common::TractorFailureCode;
use liberty_game::common::notifications::CollisionGroupDetachedNotification;
use liberty_game::common::notifications::CollisionGroupVanishedNotification;
use liberty_game::common::notifications::EquipDebrisNotification;
use liberty_game::common::notifications::EquipDetachedNotification;
use liberty_game::common::notifications::Notification;
use liberty_game::server::ActivateEquipmentRequest;
use liberty_game::server::FireWeaponRequest;
use liberty_game::server::SetTargetRequest;
use liberty_game::server::TractorRequest;
use liberty_game::server::UseItemRequest;
use liberty_platform::Log;
use liberty_rendering::materials::MaterialBase;
use liberty_rendering::materials::appearance::AppearanceMaterial;
use liberty_rendering::materials::appearance::AppearanceValue;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct ClientEquippedObjectBase {
    pub base: ClientSimpleBase,
    pub client_equipment: RefCell<Vec<Rc<dyn ClientEquip>>>,
    pub fuses: RefCell<Vec<Rc<ClientFuse>>>,
    pub gun_targets: RefCell<IndexMap<u16, ClientEquippedObjectGunTarget>>,
    pub cloak_appearance_applied: Cell<bool>,
}

impl ClientEquippedObjectBase {
    pub const MAX_VOLLEY: u32 = 10;
    pub fn new(kind: ObjectKind) -> Self {
        Self {
            base: ClientSimpleBase::new(kind),
            client_equipment: RefCell::new(Vec::new()),
            fuses: RefCell::new(Vec::new()),
            gun_targets: RefCell::new(IndexMap::new()),
            cloak_appearance_applied: Cell::new(false),
        }
    }
    pub fn get_common_object_client_equipped_object(
        equipped_object: Option<&Rc<dyn ClientEquippedObject>>,
    ) -> Option<Rc<dyn EquippedObject>> {
        EquippedObjectBase::cast_game_object(
            equipped_object?
                .linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        )
    }
    pub fn load_fuses(ignitions: &Rc<ArchetypeFuseIgnitionList>, load: bool) {
        let ignitions = ignitions.base.borrow().clone();
        for ignition in ignitions {
            if let Some(fuse) = ClientFuseDatabase::find(ignition.fuse.get()) {
                if load {
                    fuse.load();
                } else {
                    fuse.un_load();
                }
            }
        }
    }
    pub fn is_local(client: ClientId) -> bool {
        client == ClientId::local() || client == Space::get_client_id()
    }
}

pub trait ClientEquippedObject: ClientSimple + INotify {
    fn client_equipped_object_base(&self) -> &ClientEquippedObjectBase;
    fn client_equipped_object_rc(&self) -> Rc<dyn ClientEquippedObject>;
    fn release_equipment(&self) {
        let base = self.client_equipped_object_base();
        let client_equipment = base.client_equipment.borrow().clone();
        for client_equip in client_equipment {
            client_equip.delete();
        }
        base.client_equipment.borrow_mut().clear();
    }
    fn get_client_equip(&self, sub_object: u16) -> Option<Rc<dyn ClientEquip>> {
        let equipment = self
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_id(sub_object)?;
        let client_equipment = self.client_equipped_object_base().client_equipment.borrow();
        client_equipment
            .iter()
            .find(|client_equip| {
                client_equip
                    .client_equip_base()
                    .equipment
                    .borrow()
                    .as_ref()
                    .is_some_and(|other| Rc::ptr_eq(other, &equipment))
            })
            .cloned()
    }
    fn create_client_equip(&self, id: u32) {
        let equipment = self
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .require_by_id(id as u16);
        let owner = self.client_game_object_rc();
        let client_equip: Option<Rc<dyn ClientEquip>> = match equipment.get_type() {
            EquipType::Engine => Some(ClientEngine::new(&equipment, &owner)),
            EquipType::Light => Some(ClientRunningLight::new(&equipment, &owner)),
            EquipType::Gun => Some(ClientGun::new(&equipment, &owner)),
            EquipType::MineDropper => {
                let dropper = ClientLauncherBase::new_rc(&equipment, &owner);
                dropper
                    .base
                    .destroyed_message
                    .set(ClientEquipBase::mine_dropper_destroyed());
                Some(dropper)
            }
            EquipType::CountermeasureDropper => {
                Some(ClientCounterMeasureDropper::new(&equipment, &owner))
            }
            EquipType::Tractor => Some(ClientTractor::new(&equipment, &owner)),
            EquipType::Thruster => Some(ClientThruster::new(&equipment, &owner)),
            EquipType::Shield => Some(ClientShield::new(&equipment, &owner)),
            EquipType::ShieldGenerator => {
                let generator = ClientEquipBase::new_rc(equipment, owner);
                generator
                    .destroyed_message
                    .set(ClientEquipBase::shield_destroyed());
                Some(generator)
            }
            EquipType::AttachedFx => Some(ClientAttachedEffect::new(&equipment, &owner)),
            EquipType::InternalFx => Some(ClientInternalEffect::new(&equipment, &owner)),
            EquipType::TradeLaneEquip => Some(ClientTradeLaneEquip::new(&equipment, &owner)),
            EquipType::CloakingDevice => Some(ClientCloakingDevice::new(&equipment, &owner)),
            EquipType::RepairDroid => Some(ClientRepairDroid::new(&equipment, &owner)),
            _ => None,
        };
        let Some(client_equip) = client_equip else {
            return;
        };
        self.client_equipped_object_base()
            .client_equipment
            .borrow_mut()
            .push(client_equip);
    }
    fn make_debris(
        &self,
        part: Option<&Rc<dyn GameObject>>,
        debris_type: IdString,
        explosion: Option<IdString>,
    ) {
        let broken = part.expect("There is no object to make debris of.");
        let r#type = DebrisType::find(debris_type.id).unwrap_or_else(|| {
            Log::warning(&format!(
                "ID(0x{:X}) Exploding: Couldn't find debris_type[{}] with archetype[{}], using default.",
                self.get_id().value,
                debris_type.get_string(),
                broken.get_archetype().archetype_root_base().nickname.get().get_string()
            ));
            DebrisType::get_default()
        });

        let debris = Debris::create(Some(broken), &r#type);
        let instance = broken.engine_object_base().instance.borrow().clone();
        self.client_game_object_base()
            .effects
            .transfer(instance.as_ref(), Some(&debris));

        if let Some(name) = explosion.filter(|name| !name.is_empty()) {
            if let Some(explosion_archetype) = Archetype::get_explosion(name) {
                debris
                    .client_game_object_base()
                    .actions
                    .add(Some(&ExplosionAction::create(
                        &explosion_archetype,
                        &debris,
                        self.get_position(),
                    )));
            } else {
                Log::warning(&format!(
                    "Couldn't find separation_explosion[{}], skipping.",
                    name.get_string()
                ));
            }
        }
    }
    fn light_fuse(
        &self,
        inflictor: ObjectId,
        fuse: IdString,
        sub_object: u16,
        fuse_time: f32,
        lifetime: f32,
    ) -> bool {
        client_equipped_object_light_fuse(self, inflictor, fuse, sub_object, fuse_time, lifetime)
    }
    fn unlight_fuse(&self, fuse: IdString, sub_object: u16, fuse_time: f32) {
        client_equipped_object_unlight_fuse(self, fuse, sub_object, fuse_time)
    }
    fn is_fuse_burning(&self) -> bool {
        client_equipped_object_is_fuse_burning(self)
    }
    fn key_command(&self, command: &Rc<ShipKeyCommand>) -> bool {
        client_equipped_object_key_command(self, command)
    }
    fn apply_remote_gun_target(&self, gun: u16) {
        let entry = self
            .client_equipped_object_base()
            .gun_targets
            .borrow()
            .get(&gun)
            .copied();
        let Some(entry) = entry.filter(|entry| entry.target != ObjectId::none()) else {
            return;
        };
        let Some(target_object) = ObjectDatabase::find_by_id(entry.target, ObjectKind::Any) else {
            return;
        };

        if gun == SubObjectIds::NONE {
            let mut current = None;
            let mut current_sub_object = SubObjectIds::NONE;
            self.get_target(&mut current);
            self.get_subtarget(&mut current_sub_object);
            if current.is_some_and(|current| current.get_id() == target_object.get_id())
                && current_sub_object == entry.sub_object
            {
                return;
            }
        } else {
            let Some(equipment) = self
                .common_equipped_object()
                .equipped_object_base()
                .equip_manager
                .find_by_id(gun)
            else {
                return;
            };
            let Some(gun_equipment) = GunEquip::cast_equip_3(Some(&equipment)) else {
                return;
            };
            let mut current = None;
            let mut current_sub_object = SubObjectIds::NONE;
            gun_equipment.get_target(&mut current, &mut current_sub_object);
            if current.is_some_and(|current| current.get_id() == target_object.get_id())
                && current_sub_object == entry.sub_object
            {
                return;
            }
        }
        self.set_gun_target(
            gun,
            Some(&target_object.space_object_rc()),
            entry.sub_object,
            ClientId::none(),
        );
    }
    fn common_equipped_object(&self) -> Rc<dyn EquippedObject> {
        EquippedObjectBase::cast_game_object(
            self.linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        )
        .expect("The client object is linked to no equipped object.")
    }
}

pub fn client_equipped_object_destruct_default<This: ClientEquippedObject + ?Sized>(this: &This) {
    this.release_equipment();

    let common_object = this.common_equipped_object();
    ClientEquippedObjectBase::load_fuses(
        &common_object
            .equipped_archetype()
            .archetype_equipped_object_base()
            .fuse_ignitions,
        false,
    );

    let traverser = CollisionGroupTraverser::new();
    let groups = common_object
        .equipped_object_base()
        .collision_group_manager
        .clone();
    while let Some(group) = groups.traverse(&traverser) {
        ClientEquippedObjectBase::load_fuses(&group.fuse_ignitions(), false);
    }

    let fuses = this.client_equipped_object_base().fuses.borrow().clone();
    for fuse in fuses {
        fuse.delete();
    }
    crate::flight::client_game_object_destruct_default(this);
}

pub fn client_equipped_object_get_lod<This: ClientEquippedObject + ?Sized>(
    this: &This,
    camera: &Rc<dyn IRenderCamera>,
    forced: Option<&Rc<ObjectLod>>,
) -> Rc<ObjectLod> {
    if this
        .common_equipped_object()
        .equipped_object_base()
        .cloak_percentage
        .get()
        >= 1.0
    {
        return ObjectLod::new_visibility_level(Visibility::NotVisible, LodLevel::NotDrawn);
    }
    crate::flight::client_game_object_get_lod(this, camera, forced)
}

pub fn client_equipped_object_pre_draw<This: ClientEquippedObject + ?Sized>(this: &This) {
    crate::flight::client_game_object_pre_draw(this);
}

pub fn client_equipped_object_draw<This: ClientEquippedObject + ?Sized>(
    this: &This,
    camera: &Rc<dyn IRenderCamera>,
    lod: &Rc<ObjectLod>,
    appearance: Option<&Rc<dyn MaterialBase>>,
) -> Rc<ObjectLod> {
    let cloak = this
        .common_equipped_object()
        .equipped_object_base()
        .cloak_percentage
        .get();
    let base = this.client_equipped_object_base();
    let mut appearance = appearance.cloned();
    if cloak > 0.0 {
        let opacity = (1.0 - f64::from(cloak)) as f32;
        base.cloak_appearance_applied.set(true);
        EngineAppearance::set_value(
            this.get_instance().as_ref(),
            &AppearanceValue::new(opacity.to_bits() as usize, None),
        );
        if let Some(common_object) = EquippedObjectBase::cast_game_object(
            this.linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        ) && common_object
            .game_object_base()
            .archetype
            .borrow()
            .is_some()
            && !common_object
                .equipped_archetype()
                .archetype_equipped_object_base()
                .nomad
                .get()
        {
            EngineAppearance::get_material(AppearanceMaterial::Cloak, &mut appearance);
        }
    } else if base.cloak_appearance_applied.get() {
        base.cloak_appearance_applied.set(false);
        let index = this.get_instance();
        if index.is_some() {
            InstanceAppearance::restore(index.as_ref());
        }
    }
    crate::flight::client_game_object_draw(this, camera, lod, appearance.as_ref())
}

pub fn client_equipped_object_apply_damage<This: ClientEquippedObject + ?Sized>(
    this: &This,
    damage: &Rc<DamageList>,
) {
    let common_object = this.common_equipped_object();
    let equip_manager = common_object.equipped_object_base().equip_manager.clone();
    if !GameMode::is_single_player() {
        let entries = damage.damage_entries.borrow().clone();
        for entry in entries {
            if entry.sub_object_id == SubObjectIds::ROOT {
                common_object.set_hit_points(entry.health);
            } else if entry.sub_object_id == SubObjectIds::POWER {
                common_object.equipped_object_base().power.set(entry.health);
            } else if SubObjectIds::is_equipment_id(entry.sub_object_id) {
                if let Some(equipment) = equip_manager.find_by_id(entry.sub_object_id) {
                    if damage.cause.get() == DamageCause::ShieldBattery {
                        equipment
                            .downcast::<ShieldEquip>()
                            .expect("Specified cast is not valid.")
                            .shield_battery_boost(entry.health);
                    } else if equipment.get_type() == EquipType::Cargo
                        && equipment
                            .downcast::<CargoEquip>()
                            .expect("Specified cast is not valid.")
                            .get_count()
                            > 1
                        && entry.health == 0.0
                    {
                        equipment
                            .downcast::<CargoEquip>()
                            .expect("Specified cast is not valid.")
                            .remove_from_stack(1);
                    } else {
                        equipment.set_hit_points(entry.health);
                    }
                }
            } else {
                common_object.set_sub_object_hit_points(entry.sub_object_id, entry.health);
            }
        }
    }

    common_object.destroy_sub_objects(damage, true);
    equip_manager.clean_up();
}

pub fn client_equipped_object_explode<This: ClientEquippedObject + ?Sized>(
    this: &This,
    position: Option<Vector>,
) {
    let common_object = this.common_equipped_object();

    for equipment in common_object
        .equipped_object_base()
        .equip_manager
        .equipment(EquipType::All, false)
    {
        if let Some(attached) = AttachedEquipBase::cast_equip(Some(&equipment))
            && equipment.get_type() != EquipType::Shield
        {
            attached.set_fate(DamageEntrySubObjectFate::Debris);
        }
        equipment.destroy();
    }

    let groups = CollisionGroupTraverser::new();
    let manager = common_object
        .equipped_object_base()
        .collision_group_manager
        .clone();
    while let Some(group) = manager.traverse(&groups) {
        if !group.is_destroyed() {
            group.kill(DamageEntrySubObjectFate::Destroyed);
        }
    }
    manager.destroy_dead_groups();

    crate::flight::client_game_object_explode(this, position);
}

pub fn client_equipped_object_on_created<This: ClientEquippedObject + ?Sized>(this: &This) {
    this.release_equipment();

    let common_object = this.common_equipped_object();

    for equipment in common_object
        .equipped_object_base()
        .equip_manager
        .equipment(EquipType::All, false)
    {
        this.create_client_equip(u32::from(equipment.get_id()));
    }

    let archetype = common_object.equipped_archetype();
    let ignitions = archetype
        .archetype_equipped_object_base()
        .fuse_ignitions
        .base
        .borrow()
        .clone();
    for ignition in ignitions {
        if common_object.get_hit_points() <= ignition.hit_points.get() {
            this.light_fuse(
                ObjectId::none(),
                ignition.fuse.get(),
                SubObjectIds::ROOT,
                ignition.start_time.get(),
                -1.0,
            );
        }
        if let Some(fuse) = ClientFuseDatabase::find(ignition.fuse.get()) {
            fuse.load();
        }
    }

    let groups = CollisionGroupTraverser::new();
    let manager = common_object
        .equipped_object_base()
        .collision_group_manager
        .clone();
    while let Some(group) = manager.traverse(&groups) {
        let ignitions = group.fuse_ignitions().base.borrow().clone();
        for ignition in ignitions {
            if group.get_hit_points() <= ignition.hit_points.get() {
                this.light_fuse(
                    ObjectId::none(),
                    ignition.fuse.get(),
                    group.get_id(),
                    ignition.start_time.get(),
                    -1.0,
                );
            }
            if let Some(fuse) = ClientFuseDatabase::find(ignition.fuse.get()) {
                fuse.load();
            }
        }
    }

    crate::flight::client_game_object_on_created(this);
}

pub fn client_equipped_object_update<This: ClientEquippedObject + ?Sized>(this: &This, delta: f32) {
    crate::flight::client_game_object_update(this, delta);

    let base = this.client_equipped_object_base();
    let mut equipment_index = 0;
    while equipment_index < base.client_equipment.borrow().len() {
        let client_equip = base.client_equipment.borrow()[equipment_index].clone();
        if client_equip.update(delta) {
            equipment_index += 1;
        } else {
            client_equip.delete();
            base.client_equipment.borrow_mut().remove(equipment_index);
        }
    }

    let fuses = base.fuses.borrow().clone();
    for fuse in fuses {
        fuse.burn(delta);
    }
}

pub fn client_equipped_object_hit_by_object<This: ClientEquippedObject + ?Sized>(
    this: &This,
    contact: &Rc<CollisionContact>,
    sub_object: u16,
    other: &Rc<dyn ClientGameObject>,
) {
    if SubObjectIds::is_shield_id(sub_object)
        && let Some(shield) = this.get_client_equip(sub_object)
        && shield.required_equipment().get_type() == EquipType::Shield
    {
        shield
            .downcast::<ClientShield>()
            .expect("Specified cast is not valid.")
            .hit(contact, other);
        return;
    }
    crate::flight::client_game_object_hit_by_object(this, contact, sub_object, other);
}

pub fn client_equipped_object_hit_by_munition<This: ClientEquippedObject + ?Sized>(
    this: &This,
    contact: &Rc<CollisionContact>,
    sub_object: u16,
    munition: &Rc<dyn ClientGameObject>,
) {
    if SubObjectIds::is_shield_id(sub_object)
        && let Some(shield) = this.get_client_equip(sub_object)
        && shield.required_equipment().get_type() == EquipType::Shield
    {
        shield
            .downcast::<ClientShield>()
            .expect("Specified cast is not valid.")
            .hit_by_munition(contact, munition);
        return;
    }
    crate::flight::client_game_object_hit_by_munition(this, contact, sub_object, munition);
}

pub fn client_equipped_object_light_fuse<This: ClientEquippedObject + ?Sized>(
    this: &This,
    inflictor: ObjectId,
    fuse: IdString,
    sub_object: u16,
    fuse_time: f32,
    lifetime: f32,
) -> bool {
    let base = this.client_equipped_object_base();
    let burning = base
        .fuses
        .borrow()
        .iter()
        .find(|burning| burning.get_name().id == fuse.id)
        .cloned();
    if let Some(burning) = burning {
        burning.ignite_at(inflictor, sub_object, fuse_time);
        return true;
    }

    let Some(prototype) = ClientFuseDatabase::find(fuse) else {
        Log::warning(&format!(
            "Fuse({}) not found in FuseDatabase. Aborting.",
            fuse.get_string()
        ));
        return false;
    };

    let lit = ClientFuse::duplicate(&prototype);
    base.fuses.borrow_mut().push(lit.clone());
    lit.set_owner(this.client_equipped_object_rc());
    lit.randomize_actions();
    if lifetime != -1.0 {
        lit.override_lifetime(lifetime);
    }
    lit.ignite_at(inflictor, sub_object, fuse_time);
    true
}

pub fn client_equipped_object_unlight_fuse<This: ClientEquippedObject + ?Sized>(
    this: &This,
    fuse: IdString,
    sub_object: u16,
    fuse_time: f32,
) {
    let burning = this
        .client_equipped_object_base()
        .fuses
        .borrow()
        .iter()
        .find(|burning| burning.get_name().id == fuse.id)
        .cloned();
    if let Some(burning) = burning {
        burning.un_burn(sub_object, fuse_time);
    }
}

pub fn client_equipped_object_is_fuse_burning<This: ClientEquippedObject + ?Sized>(
    this: &This,
) -> bool {
    this.client_equipped_object_base()
        .fuses
        .borrow()
        .iter()
        .any(|fuse| fuse.is_death_fuse() && !fuse.is_spent())
}

pub fn client_equipped_object_key_command<This: ClientEquippedObject + ?Sized>(
    this: &This,
    command: &Rc<ShipKeyCommand>,
) -> bool {
    let mut fired = false;
    match command.event.get() {
        UserCommand::UseItem => {
            this.fire_weapons(&[], 0, Some(command.position.get()), Player::client_id());
            fired = true;
        }
        UserCommand::ActivateItem => {
            let manager = this
                .common_equipped_object()
                .equipped_object_base()
                .equip_manager
                .clone();
            let Some(equipment) = manager
                .find_by_id(command.equipment.get())
                .filter(|equipment| !equipment.is_destroyed())
            else {
                return fired;
            };

            match command.mode.get() {
                ActivateMode::Off => {
                    this.toggle_item(equipment.get_id(), false, Player::client_id())
                }
                ActivateMode::On => this.toggle_item(equipment.get_id(), true, Player::client_id()),
                ActivateMode::Toggle => this.toggle_item(
                    equipment.get_id(),
                    !equipment.is_active(),
                    Player::client_id(),
                ),
                ActivateMode::Alone => {
                    for other in manager.equipment(equipment.get_type(), false) {
                        if !Rc::ptr_eq(&other, &equipment) {
                            if other.is_active() {
                                this.toggle_item(other.get_id(), false, Player::client_id());
                            }
                        } else if !other.is_active() {
                            this.toggle_item(other.get_id(), true, Player::client_id());
                        }
                    }
                }
                ActivateMode::AllAlike => {
                    let active = equipment.is_active();
                    for other in manager.equipment(equipment.get_type(), false) {
                        if other.is_active() != active {
                            this.toggle_item(other.get_id(), active, Player::client_id());
                        }
                    }
                }
            }
        }
        _ => {}
    }
    fired
}

pub fn client_equipped_object_notify<This: ClientEquippedObject + ?Sized>(
    this: &This,
    notification: &Rc<dyn Notification>,
) {
    let effects = &this.client_game_object_base().effects;
    if let Some(debris) = notification_as::<EquipDebrisNotification>(notification) {
        let attached = debris.equip();
        let part = attached.retrieve_debris_object();
        let archetype = attached.attached_equipment_archetype();
        let archetype = archetype.archetype_attached_equipment_base();
        this.make_debris(
            part.as_ref(),
            archetype.debris_type.get(),
            if this.is_fused() {
                None
            } else {
                Some(archetype.separation_explosion.get())
            },
        );
    } else if let Some(detached) = notification_as::<EquipDetachedNotification>(notification) {
        effects.transfer(detached.equip().get_root_instance().as_ref(), None);
    } else if let Some(detached) =
        notification_as::<CollisionGroupDetachedNotification>(notification)
    {
        let group = detached.group();
        let part = group.take_debris_object();
        this.make_debris(
            part.as_ref(),
            group.debris_type_name(),
            if this.is_fused() {
                None
            } else {
                Some(group.explosion_type_name())
            },
        );
    } else if let Some(vanished) =
        notification_as::<CollisionGroupVanishedNotification>(notification)
    {
        effects.transfer(vanished.group().get_root_instance().as_ref(), None);
    }
}

pub fn client_equipped_object_is_dying<This: ClientEquippedObject + ?Sized>(this: &This) -> bool {
    this.is_fuse_burning()
}

pub fn client_equipped_object_fire_weapons<This: ClientEquippedObject + ?Sized>(
    this: &This,
    guns: &[u16],
    count: u32,
    target: Option<Vector>,
    client: ClientId,
) {
    let mut fired: Vec<Option<Rc<dyn ClientLauncher>>> = Vec::new();

    if ClientEquippedObjectBase::is_local(client) {
        let packet = FireWeaponRequest::new();
        packet.object.set(this.get_id());
        if let Some(aim) = target {
            packet.target.set(aim);
        }

        let mut fire = |launcher: Rc<dyn ClientLauncher>,
                        launcher_equipment: Rc<dyn LauncherEquip>,
                        id: u16| {
            let success;
            if let Some(aim_point) = target
                && !launcher_equipment
                    .required_projectile()
                    .archetype_projectile_base()
                    .force_gun_orientation
                    .get()
            {
                success = launcher.fire(aim_point);
                if success {
                    packet.hardpoint_ids.borrow_mut().push(id);
                }
            } else {
                success = launcher.fire_ahead();
            }

            if success && fired.len() < ClientEquippedObjectBase::MAX_VOLLEY as usize {
                fired.push(Some(launcher));
            }
        };

        if count > 0 {
            for &gun in &guns[..count as usize] {
                let launcher = client_launcher_of(this, gun);
                if let Some(launcher) = launcher
                    .filter(|launcher| launcher.client_equip_base().equipment.borrow().is_some())
                {
                    let launcher_equipment = launcher.required_launcher();
                    fire(launcher, launcher_equipment, gun);
                }
            }
        } else {
            let client_equipment = this
                .client_equipped_object_base()
                .client_equipment
                .borrow()
                .clone();
            for client_equip in client_equipment {
                let launcher_equipment = LauncherEquipBase::cast_equip_2(
                    client_equip.client_equip_base().equipment.borrow().as_ref(),
                );
                if let Some(launcher_equipment) =
                    launcher_equipment.filter(|launcher_equipment| launcher_equipment.is_active())
                {
                    let id = launcher_equipment.get_id();
                    fire(
                        client_equip
                            .as_client_launcher()
                            .expect("Specified cast is not valid."),
                        launcher_equipment,
                        id,
                    );
                }
            }
        }

        if !packet.hardpoint_ids.borrow().is_empty() {
            ClientMain::server().fire_weapon(Player::client_id(), &packet);
        }
    } else {
        let mut transformed = false;
        let point = target.expect("The server reported a shot without a target.");
        let mut position = point;
        for &gun in &guns[..count as usize] {
            let Some(launcher) = client_launcher_of(this, gun) else {
                continue;
            };
            let gun_equipment = launcher.client_equip_base().equipment.borrow().clone();
            let Some(gun_equipment) = gun_equipment else {
                continue;
            };

            if !GameMode::is_single_player() {
                launcher
                    .client_equip_base()
                    .owner
                    .require_client_equipped_object()
                    .apply_remote_gun_target(gun_equipment.get_id());
                if !transformed
                    && let Some(gun) = GunEquip::cast_equip_3(Some(&gun_equipment))
                    && gun.munition_archetype().seeker.get() == ArchetypeMunitionSeekerType::None
                {
                    let mut gun_target = None;
                    let mut gun_sub_target = 0;
                    gun.get_target(&mut gun_target, &mut gun_sub_target);
                    if let Some(gun_target) = gun_target {
                        let transform = gun_target.get_transform();
                        position = transform.rotate_translate(point);
                    }
                    transformed = true;
                }
            }
            launcher.fired(if transformed { position } else { point });

            if fired.len() < ClientEquippedObjectBase::MAX_VOLLEY as usize {
                fired.push(Some(launcher));
            }
        }
    }

    for fired_index in 0..fired.len() {
        let Some(launcher) = fired[fired_index].clone() else {
            continue;
        };

        let launcher_equipment = launcher.required_launcher();
        let mut projectiles = launcher_equipment.get_projectiles_per_fire() as i32;
        let mut launchers = 1;
        let mut position = launcher_equipment.get_barrel_world_position(0);
        let sound = launcher.one_shot_sound();
        for entry in &mut fired[fired_index + 1..] {
            let other = entry
                .clone()
                .filter(|other| sound.id == other.one_shot_sound().id);
            if let Some(other) = other {
                let other_launcher = other.required_launcher();
                projectiles += other_launcher.get_projectiles_per_fire() as i32;
                position += other_launcher.get_barrel_world_position(0);
                launchers += 1;
                *entry = None;
            }
        }
        position *= 1.0 / launchers as f32;
        launcher.play_one_shot(position, projectiles);
    }
}

pub fn client_equipped_object_tractor_single<This: ClientEquippedObject + ?Sized>(
    this: &This,
    tractor: u16,
    object: Option<&Rc<dyn SpaceObject>>,
    client: ClientId,
) -> ObjectResult {
    let local = ClientEquippedObjectBase::is_local(client);
    if GameMode::is_single_player() && !local {
        return ObjectResult::Failed;
    }
    let Some(object) = object else {
        return ObjectResult::Invalid;
    };

    let Some(equipment) = this
        .common_equipped_object()
        .equipped_object_base()
        .equip_manager
        .find_by_id(tractor)
    else {
        return ObjectResult::NotFound;
    };

    let mut result = ObjectResult::Failed;
    let failure = equipment
        .downcast::<TractorEquip>()
        .expect("Specified cast is not valid.")
        .add_target(Loot::cast_game_object(object.get_common_object().as_ref()).as_ref());
    if failure == TractorFailureCode::Ok {
        result = ObjectResult::Ok;
        if local {
            let packet = TractorRequest::new();
            packet.ship.set(this.get_id());
            packet.tractor.set(tractor);
            packet.objects.borrow_mut().push(object.get_id());
            ClientMain::server().tractor_objects(Player::client_id(), &packet);
        }
    }
    result
}

pub fn client_equipped_object_tractor_objects<This: ClientEquippedObject + ?Sized>(
    this: &This,
    tractor: u16,
    objects: &[Rc<dyn SpaceObject>],
    client: ClientId,
) {
    let local = ClientEquippedObjectBase::is_local(client);
    if GameMode::is_single_player() && !local {
        return;
    }

    let Some(equipment) = this
        .common_equipped_object()
        .equipped_object_base()
        .equip_manager
        .find_by_id(tractor)
    else {
        return;
    };

    let mut count = 0;
    for object in objects {
        let failure = equipment
            .downcast::<TractorEquip>()
            .expect("Specified cast is not valid.")
            .add_target(Loot::cast_game_object(object.get_common_object().as_ref()).as_ref());
        if failure == TractorFailureCode::Ok {
            count += 1;
        }
    }
    if count == 0 {
        return;
    }

    if local {
        let packet = TractorRequest::new();
        packet.ship.set(this.get_id());
        packet.tractor.set(tractor);
        for object in objects {
            packet.objects.borrow_mut().push(object.get_id());
        }
        ClientMain::server().tractor_objects(Player::client_id(), &packet);
    }
}

pub fn client_equipped_object_set_gun_target<This: ClientEquippedObject + ?Sized>(
    this: &This,
    gun: u16,
    target: Option<&Rc<dyn SpaceObject>>,
    sub_object_id: u16,
    client: ClientId,
) {
    let local = ClientEquippedObjectBase::is_local(client);
    let mut set = false;
    if (!GameMode::is_single_player() || local)
        && let Some(equipment) = this
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_id(gun)
        && !equipment.is_destroyed()
        && let Some(gun_equipment) = GunEquip::cast_equip_3(Some(&equipment))
    {
        let simple =
            target.and_then(|target| SimpleObjectBase::cast(target.get_common_object().as_ref()));
        set = gun_equipment.set_target(simple.as_ref(), sub_object_id);
    }

    if set && local {
        let packet = SetTargetRequest::new();
        packet.ship.set(this.get_id());
        packet.slot.set(gun);
        packet
            .target
            .set(target.map_or(ObjectId::none(), |target| target.get_id()));
        packet.sub_object_id.set(sub_object_id);
        ClientMain::server().set_target(Player::client_id(), &packet);
    }
}

pub fn client_equipped_object_toggle_item<This: ClientEquippedObject + ?Sized>(
    this: &This,
    id: u16,
    activate: bool,
    client: ClientId,
) {
    let local = ClientEquippedObjectBase::is_local(client);
    if GameMode::is_single_player() && !local {
        return;
    }

    let Some(equipment) = this
        .common_equipped_object()
        .equipped_object_base()
        .equip_manager
        .find_by_id(id)
        .filter(|equipment| !equipment.is_destroyed())
    else {
        return;
    };
    if !activate && equipment.get_type() == EquipType::Engine {
        let ship = this
            .required_common_object()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.");
        if ship.get_strafe_direction() != StrafeDirection::None || ship.any_thrusters_on() {
            return;
        }
    }
    if equipment.is_active() == activate {
        return;
    }

    equipment.activate(activate);
    if local {
        let packet = ActivateEquipmentRequest::new();
        packet.ship.set(this.get_id());
        packet.id.set(id);
        packet.activate.set(activate);
        ClientMain::server().activate_equipment(Player::client_id(), &packet);
    }
}

pub fn client_equipped_object_use_item<This: ClientEquippedObject + ?Sized>(
    this: &This,
    id: u16,
    count: u32,
    client: ClientId,
) -> ObjectResult {
    if !ClientEquippedObjectBase::is_local(client) {
        return ObjectResult::Failed;
    }

    let common_object = this.common_equipped_object();
    let equip_manager = common_object.equipped_object_base().equip_manager.clone();
    let Some(cargo) = CargoEquip::cast(equip_manager.find_by_id(id).as_ref()) else {
        Log::warning("UseItem: the target item of the client's request was not found.");
        return ObjectResult::NotFound;
    };

    let used = if cargo.get_count() < count {
        cargo.get_count()
    } else {
        count
    };

    let mut r#use = false;
    match cargo.get_archetype().get_class_type() {
        ArchetypeClassType::RepairKit => {
            r#use = common_object.get_relative_health() < 1.0;
        }
        ArchetypeClassType::ShieldBattery => {
            for shield in equip_manager.equipment(EquipType::Shield, false) {
                if shield.get_relative_health() < 1.0 && shield.get_max_hit_points() > 0.0 {
                    r#use = true;
                    break;
                }
            }
        }
        _ => {}
    }

    if r#use {
        let packet = UseItemRequest {
            ship: this.get_id(),
            id,
            count: used as u16,
        };
        ClientMain::server().request_use_item(packet, Player::client_id());
    }
    ObjectResult::Ok
}

pub fn client_equipped_object_scan_cargo<This: ClientEquippedObject + ?Sized>(
    this: &This,
    scanner: &Rc<dyn SpaceObject>,
    cargo: &Rc<EquipmentItemVector>,
) -> ObjectResult {
    let result = liberty_game::common::linked_space_object_scan_cargo(this, scanner, cargo);
    if Space::is_player_ship(this.get_id()) {
        ClientMain::server().scan_cargo(this.get_id(), scanner.get_id(), Player::client_id());
    }
    result
}

pub fn client_equipped_object_set_remote_gun_target<This: ClientEquippedObject + ?Sized>(
    this: &This,
    gun: u16,
    target: ObjectId,
    target_sub_object: u16,
) {
    this.client_equipped_object_base()
        .gun_targets
        .borrow_mut()
        .insert(
            gun,
            ClientEquippedObjectGunTarget {
                target,
                sub_object: target_sub_object,
            },
        );
}

fn client_launcher_of<This: ClientEquippedObject + ?Sized>(
    this: &This,
    gun: u16,
) -> Option<Rc<dyn ClientLauncher>> {
    this.get_client_equip(gun).map(|client_equip| {
        client_equip
            .as_client_launcher()
            .expect("Specified cast is not valid.")
    })
}

#[derive(Clone, Copy, Default)]
pub struct ClientEquippedObjectGunTarget {
    pub target: ObjectId,
    pub sub_object: u16,
}

impl ClientEquippedObjectGunTarget {
    pub fn new() -> Self {
        Self {
            target: ObjectId::none(),
            sub_object: SubObjectIds::NONE,
        }
    }
}
