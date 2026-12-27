use crate::common::ArchetypeExplosion;
use crate::common::ArchetypeRoot;
use crate::common::BehaviorEvent;
use crate::common::ClientId;
use crate::common::Collision;
use crate::common::DamageCause;
use crate::common::DamageEntry;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::DockCancelReason;
use crate::common::EquippedObjectBase;
use crate::common::GameMode;
use crate::common::GameObject;
use crate::common::IRequestCallback;
use crate::common::LinkedSpaceObject;
use crate::common::LinkedSpaceObjectBase;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::ReadOnlySpaceObject;
use crate::common::RemoteMotion;
use crate::common::RemoteTiming;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::SpaceObject;
use crate::common::SpaceObjectDatabase;
use crate::common::StrafeDirection;
use crate::common::SubObjectIds;
use crate::common::SystemId;
use crate::common::ai::ObjectGoneEvent;
use crate::server::DestroyType;
use crate::server::ObjectCollisionInfo;
use crate::server::StarSystem;
use crate::server::space::DamageHit;
use crate::server::space::ExplosionDamageEvent;
use crate::server::space::Invulnerability;
use crate::server::space::MunitionImpact;
use crate::server::space::ObjectCollision;
use crate::server::space::ObjectList;
use crate::server::space::ShipRequest;
use glam::{Quat, Vec3};
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct ServerObjectBase {
    pub base: LinkedSpaceObjectBase,
    pub list: RefCell<Option<Rc<ObjectList>>>,
    pub flagged_for: RefCell<Vec<ClientId>>,
    pub last_damage_time: Cell<f64>,
    pub star_system: RefCell<Option<Rc<StarSystem>>>,
    pub invulnerabilities: RefCell<Vec<Invulnerability>>,
    pub invulnerable: Cell<bool>,
    pub player_proof: Cell<bool>,
    pub max_hit_points_loss: Cell<f32>,
    pub dead: Cell<bool>,
    pub applying_damage: Cell<bool>,
    pub pending_damage: Rc<DamageList>,
}

impl ServerObjectBase {
    pub fn new() -> Self {
        let pending_damage = DamageList::new();
        pending_damage.cause.set(DamageCause::Admin);
        Self {
            base: LinkedSpaceObjectBase::new(),
            list: RefCell::new(None),
            flagged_for: RefCell::new(Vec::new()),
            last_damage_time: Cell::new(0.0),
            star_system: RefCell::new(None),
            invulnerabilities: RefCell::new(Vec::new()),
            invulnerable: Cell::new(false),
            player_proof: Cell::new(false),
            max_hit_points_loss: Cell::new(1.0),
            dead: Cell::new(false),
            applying_damage: Cell::new(false),
            pending_damage,
        }
    }
    pub fn explosion_thirds(
        explosion: &Rc<ArchetypeExplosion>,
        position: Vec3,
        center: Vec3,
        radius: f32,
    ) -> i32 {
        let range_squared = explosion.radius.get() * explosion.radius.get();
        let mut distance_squared = (position - center).length_squared() - radius * radius;
        if distance_squared < 0.0 {
            distance_squared = 0.0;
        }

        if distance_squared < range_squared * (1.0 / 9.0) {
            return 3;
        }
        if distance_squared < range_squared * (4.0 / 9.0) {
            return 2;
        }
        if distance_squared < range_squared {
            return 1;
        }
        0
    }
    pub fn is_damaging_explosion(explosion: Option<&Rc<ArchetypeExplosion>>) -> bool {
        match explosion {
            Some(explosion) => {
                f64::from(explosion.radius.get()) > 0.0001
                    && (f64::from(explosion.impulse.get()) > 0.0001
                        || f64::from(explosion.hull_damage.get()) > 0.0001
                        || f64::from(explosion.energy_damage.get()) > 0.0001)
            }
            None => false,
        }
    }
}

impl Default for ServerObjectBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait ServerObject: LinkedSpaceObject {
    fn server_object_base(&self) -> &ServerObjectBase;
    fn server_object_rc(&self) -> Rc<dyn ServerObject>;
    fn create_common_object(&self, archetype: &Rc<dyn ArchetypeRoot>);
    fn link_common_object(&self, id: ObjectId);
    fn is_applying_damage(&self) -> bool {
        server_object_is_applying_damage(self)
    }
    fn is_player_proof(&self) -> bool {
        server_object_is_player_proof(self)
    }
    fn is_invulnerable(&self) -> bool {
        server_object_is_invulnerable(self)
    }
    fn get_max_hit_points_loss(&self) -> f32 {
        server_object_get_max_hit_points_loss(self)
    }
    fn common_simple_object(&self) -> Rc<dyn SimpleObject> {
        SimpleObjectBase::cast(
            self.linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        )
        .expect("The server object is linked to no simple object.")
    }
    fn get_system(&self) -> Option<Rc<StarSystem>> {
        self.server_object_base().star_system.borrow().clone()
    }
    fn required_system(&self) -> Rc<StarSystem> {
        self.get_system()
            .expect("The server object is in no star system.")
    }
    fn object_destroyed(&self, r#type: DestroyType, killer: ObjectId) -> bool {
        server_object_object_destroyed(self, r#type, killer)
    }
    fn kill(&self) {
        server_object_kill(self)
    }
    fn is_dead(&self) -> bool {
        server_object_is_dead(self)
    }
    fn connect(
        &self,
        system: Option<Rc<StarSystem>>,
        parameters: Option<&Rc<PhysicsSystemCreateParameters>>,
    ) {
        server_object_connect(self, system, parameters)
    }
    fn disconnect(&self, parameters: Option<&Rc<PhysicsSystemCreateParameters>>) {
        server_object_disconnect(self, parameters)
    }
    fn notify_behavior(&self, id: ObjectId) {
        server_object_notify_behavior(self, id)
    }
    fn update(&self, delta: f32) -> bool {
        server_object_update(self, delta)
    }
    fn process_collision(&self, collision: &Rc<ObjectCollision>) {
        server_object_process_collision(self, collision)
    }
    fn process_damage_hit(&self, hit: DamageHit, damage: &Rc<DamageList>) {
        server_object_process_damage_hit(self, hit, damage)
    }
    fn process_munition_impact(&self, impact: &Rc<MunitionImpact>, damage: &Rc<DamageList>) {
        server_object_process_munition_impact(self, impact, damage)
    }
    fn process_explosion_damage(
        &self,
        explosion: &Rc<ExplosionDamageEvent>,
        damage: &Rc<DamageList>,
    ) {
        server_object_process_explosion_damage(self, explosion, damage)
    }
    fn damage_hull(&self, damage: f32, damage_list: &Rc<DamageList>) -> bool {
        server_object_damage_hull(self, damage, damage_list)
    }
    fn limit_damage(&self, damage: &Rc<DamageList>, relative_health: f32) {
        server_object_limit_damage(self, damage, relative_health)
    }
    fn apply_damage_list(&self, damage: &Rc<DamageList>) {
        server_object_apply_damage_list(self, damage)
    }
    fn apply_damage_entry(&self, entry: DamageEntry) {
        server_object_apply_damage_entry(self, entry)
    }
    fn set_applying_damage(&self, enable: bool) {
        server_object_set_applying_damage(self, enable)
    }
    fn ignores_damage(&self, damage: &Rc<DamageList>) -> bool {
        server_object_ignores_damage(self, damage)
    }
    fn set_invulnerability(&self, invulnerability: Invulnerability) {
        server_object_set_invulnerability(self, invulnerability)
    }
    fn get_object_type(&self) -> ObjectType {
        server_object_get_object_type(self)
    }
    fn set_relative_health(&self, health: f32) {
        server_object_set_relative_health(self, health)
    }
    fn set_flag(&self, client: ClientId, flagged: bool) {
        let base = self.server_object_base();
        if !flagged {
            let mut flagged_for = base.flagged_for.borrow_mut();
            if let Some(index) = flagged_for.iter().position(|entry| *entry == client) {
                flagged_for.remove(index);
            }
        } else if !base.flagged_for.borrow().contains(&client) {
            base.flagged_for.borrow_mut().push(client);
        }
    }
    fn has_flag(&self, client: ClientId) -> bool {
        self.server_object_base()
            .flagged_for
            .borrow()
            .contains(&client)
    }
}

pub fn link_owner<T: LinkedSpaceObject>(object: Rc<T>) -> Rc<T> {
    let owner: Rc<dyn LinkedSpaceObject> = object.clone();
    object
        .linked_space_object_base()
        .link
        .set_owner(Rc::downgrade(&owner));
    object
}

pub fn server_object_wrapper_of<'a, This: ServerObject + ?Sized>(
    _this: &This,
    common: &'a Rc<dyn GameObject>,
) -> &'a std::cell::RefCell<Option<std::rc::Weak<dyn LinkedSpaceObject>>> {
    &common.game_object_base().server_wrapper
}

pub fn server_object_is_applying_damage<This: ServerObject + ?Sized>(this: &This) -> bool {
    this.server_object_base().applying_damage.get()
}

pub fn server_object_is_player_proof<This: ServerObject + ?Sized>(this: &This) -> bool {
    this.server_object_base().player_proof.get()
}

pub fn server_object_is_invulnerable<This: ServerObject + ?Sized>(this: &This) -> bool {
    this.server_object_base().invulnerable.get()
}

pub fn server_object_get_max_hit_points_loss<This: ServerObject + ?Sized>(this: &This) -> f32 {
    this.server_object_base().max_hit_points_loss.get()
}

pub fn server_object_destruct_default<This: ServerObject + ?Sized>(this: &This) {
    this.common_simple_object().release();
    crate::common::linked_space_object_destruct_default(this);
}

pub fn server_object_object_destroyed<This: ServerObject + ?Sized>(
    this: &This,
    r#type: DestroyType,
    _killer: ObjectId,
) -> bool {
    this.common_simple_object().set_hit_points(0.0);
    this.required_system()
        .object_destroyed(&this.server_object_rc(), r#type);
    this.kill();
    true
}

pub fn server_object_kill<This: ServerObject + ?Sized>(this: &This) {
    this.server_object_base().dead.set(true);

    if !GameMode::is_single_player()
        || this.common_simple_object().get_owner_player() == ClientId::none()
    {
        let database = space_object_database(this.server_object_base());
        this.common_simple_object().disconnect(database.as_ref());
    }
}

pub fn server_object_is_dead<This: ServerObject + ?Sized>(this: &This) -> bool {
    this.server_object_base().dead.get()
}

pub fn server_object_connect<This: ServerObject + ?Sized>(
    this: &This,
    system: Option<Rc<StarSystem>>,
    parameters: Option<&Rc<PhysicsSystemCreateParameters>>,
) {
    *this.server_object_base().star_system.borrow_mut() = system.clone();
    if let Some(parameters) = parameters {
        this.common_simple_object().remake_physical(parameters, 0.0);
    }

    if !GameMode::is_single_player()
        && this.common_simple_object().get_owner_player() != ClientId::none()
    {
        let simple = this.common_simple_object();
        PhysicsSystem::begin_remote_control(
            &simple,
            RemoteMotion {
                position: simple.get_position(),
                orientation: Quat::from_mat3(&simple.get_orientation()),
                velocity: simple.get_velocity(),
                angular_velocity: Vec3::ZERO,
            },
            RemoteTiming::Latest,
        );
    }

    if !GameMode::is_single_player()
        || this.common_simple_object().get_owner_player() == ClientId::none()
    {
        this.common_simple_object()
            .connect(system.map(|system| system as Rc<dyn SpaceObjectDatabase>));
    }
}

pub fn server_object_disconnect<This: ServerObject + ?Sized>(
    this: &This,
    parameters: Option<&Rc<PhysicsSystemCreateParameters>>,
) {
    let object = this.common_simple_object();
    this.required_system().remove_object(object.get_id());

    if !GameMode::is_single_player()
        && this.common_simple_object().get_owner_player() != ClientId::none()
    {
        PhysicsSystem::end_remote_control(&this.common_simple_object());
    }

    if let Some(parameters) = parameters {
        let game_object: Rc<dyn GameObject> = object.clone();
        parameters.mass.set(object.get_mass());
        parameters.has_inertia.set(true);
        parameters
            .moment_of_inertia
            .set(object.get_moment_of_inertia());
        parameters
            .collision_state
            .set(PhysicsSystem::get_collision_state(&game_object));
        let mut linear_damping = parameters.linear_damping.get();
        let mut angular_damping = parameters.angular_damping.get();
        PhysicsSystem::get_damping(&game_object, &mut linear_damping, &mut angular_damping);
        parameters.linear_damping.set(linear_damping);
        parameters.angular_damping.set(angular_damping);

        parameters
            .collision_group
            .set(PhysicsSystem::get_collision_group(&game_object));
    }

    object.unmake_physical();

    if !GameMode::is_single_player()
        || this.common_simple_object().get_owner_player() == ClientId::none()
    {
        let database = space_object_database(this.server_object_base());
        this.common_simple_object().disconnect(database.as_ref());
    }

    *this.server_object_base().star_system.borrow_mut() = None;
}

pub fn server_object_notify_behavior<This: ServerObject + ?Sized>(this: &This, id: ObjectId) {
    let Some(equipped_object) = EquippedObjectBase::cast_game_object(
        this.linked_space_object_base()
            .link
            .common_object()
            .as_ref(),
    ) else {
        return;
    };

    if let Some(behavior) = equipped_object.get_behavior_interface() {
        let gone = ObjectGoneEvent::new();
        gone.gate.set(ObjectId::none());
        gone.gate_type.set(ObjectType::None);
        gone.ship.set(id);

        behavior.receive(&(gone as Rc<dyn BehaviorEvent>));
    }
}

pub fn server_object_update<This: ServerObject + ?Sized>(this: &This, _delta: f32) -> bool {
    !this.is_dead()
}

pub fn server_object_process_collision<This: ServerObject + ?Sized>(
    this: &This,
    collision: &Rc<ObjectCollision>,
) {
    if collision.other.get_id() == ObjectId::none()
        || collision.other.common_simple_object().get_owner_player() != ClientId::none()
    {
        return;
    }

    let velocity = this.get_velocity() - collision.other.get_velocity();
    let damage = Collision::compute_damage(
        velocity.length(),
        collision.other.get_mass(),
        this.get_mass(),
    );

    let collision_info = ObjectCollisionInfo {
        attacker: this.get_id(),
        target: collision.other.get_id(),
        target_sub_object: collision.other_sub_object.get(),
        damage,
    };
    this.required_system()
        .object_collision(collision_info, Some(&collision.other));
}

pub fn server_object_process_damage_hit<This: ServerObject + ?Sized>(
    this: &This,
    hit: DamageHit,
    damage: &Rc<DamageList>,
) {
    if hit.sub_object == SubObjectIds::ROOT || hit.sub_object == SubObjectIds::NONE {
        this.damage_hull(hit.damage, damage);
    }
}

pub fn server_object_process_munition_impact<This: ServerObject + ?Sized>(
    this: &This,
    impact: &Rc<MunitionImpact>,
    damage: &Rc<DamageList>,
) {
    if impact.sub_object.get() == SubObjectIds::ROOT
        || impact.sub_object.get() == SubObjectIds::NONE
    {
        this.damage_hull(impact.munition.hull_damage.get(), damage);
    }
}

pub fn server_object_process_explosion_damage<This: ServerObject + ?Sized>(
    this: &This,
    explosion: &Rc<ExplosionDamageEvent>,
    damage: &Rc<DamageList>,
) {
    let mut center = Vec3::default();
    let radius = this.common_simple_object().get_physical_radius(&mut center);
    let thirds = ServerObjectBase::explosion_thirds(
        &explosion.explosion,
        explosion.position.get(),
        center,
        radius,
    );
    if thirds == 0 {
        return;
    }

    let resistance = this
        .common_simple_object()
        .get_archetype()
        .archetype_root_base()
        .explosion_resistance
        .get();
    this.damage_hull(
        explosion.explosion.hull_damage.get() * resistance * (thirds as f32 / 3.0),
        damage,
    );
}

pub fn server_object_damage_hull<This: ServerObject + ?Sized>(
    this: &This,
    damage: f32,
    damage_list: &Rc<DamageList>,
) -> bool {
    if damage == 0.0 {
        return false;
    }

    let mut hit_points = damage_list.get_hit_points_left(SubObjectIds::ROOT);
    if hit_points < 0.0 {
        hit_points = this.common_simple_object().get_hit_points();
    }

    let mut new_hit_points = hit_points;
    if damage > 0.0 {
        new_hit_points = if hit_points - damage > 0.0 {
            hit_points - damage
        } else {
            0.0
        };
    } else if damage < 0.0 {
        new_hit_points = 0.0;
    }

    if this.ignores_damage(damage_list) {
        let max_hit_points = this.common_simple_object().get_max_hit_points();
        let min_relative = 1.0 - this.get_max_hit_points_loss();
        let scale = 1.0 / max_hit_points;
        if hit_points * scale < min_relative {
            new_hit_points = hit_points;
        } else if new_hit_points * scale < min_relative {
            new_hit_points = min_relative * max_hit_points;
        }
    }

    if new_hit_points == hit_points {
        return false;
    }

    damage_list.add_damage_entry(
        SubObjectIds::ROOT,
        new_hit_points,
        DamageEntrySubObjectFate::Alive,
    );
    if new_hit_points <= 0.0 {
        damage_list.destroyed.set(true);
        return true;
    }
    false
}

pub fn server_object_limit_damage<This: ServerObject + ?Sized>(
    this: &This,
    damage: &Rc<DamageList>,
    relative_health: f32,
) {
    if let Some(simple) = SimpleObjectBase::cast(
        this.linked_space_object_base()
            .link
            .common_object()
            .as_ref(),
    ) && simple.get_relative_health() < relative_health
    {
        damage.add_damage_entry(
            SubObjectIds::ROOT,
            simple.get_hit_points(),
            DamageEntrySubObjectFate::Alive,
        );
    }
}

pub fn server_object_apply_damage_list<This: ServerObject + ?Sized>(
    this: &This,
    damage: &Rc<DamageList>,
) {
    if this.is_applying_damage() {
        report_nested_damage(this);
    }

    this.set_applying_damage(true);

    if !damage.damage_entries.borrow().is_empty() {
        let entries = damage.damage_entries.borrow().clone();
        for entry in entries {
            if entry.sub_object_id == SubObjectIds::ROOT {
                this.apply_damage_entry(entry);
            }
        }
        this.required_system()
            .damage_applied(&this.server_object_rc(), damage);
    }

    if damage.is_destroyed() && !this.is_dead() && !this.ignores_damage(damage) {
        this.object_destroyed(DestroyType::Fuse, damage.inflictor_id.get());
    }

    this.set_applying_damage(false);
}

pub fn server_object_apply_damage_entry<This: ServerObject + ?Sized>(
    this: &This,
    entry: DamageEntry,
) {
    this.common_simple_object().set_hit_points(entry.health);
}

pub fn server_object_set_applying_damage<This: ServerObject + ?Sized>(this: &This, enable: bool) {
    let base = this.server_object_base();
    base.applying_damage.set(enable);
    if !enable && !base.pending_damage.damage_entries.borrow().is_empty() {
        let damage = DamageList::duplicate(&base.pending_damage);
        base.pending_damage.damage_entries.borrow_mut().clear();
        this.apply_damage_list(&damage);
    }
}

pub fn server_object_ignores_damage<This: ServerObject + ?Sized>(
    this: &This,
    damage: &Rc<DamageList>,
) -> bool {
    if damage.cause.get() >= DamageCause::NonCombat {
        return false;
    }
    if damage.is_inflictor_a_player() {
        this.is_player_proof()
    } else {
        this.is_invulnerable()
    }
}

pub fn server_object_set_invulnerability<This: ServerObject + ?Sized>(
    this: &This,
    invulnerability: Invulnerability,
) {
    let base = this.server_object_base();
    base.invulnerable.set(invulnerability.invulnerable);
    base.player_proof.set(invulnerability.player_proof);
    base.max_hit_points_loss
        .set(invulnerability.max_hit_points_loss);

    let mut add = true;
    for entry in base.invulnerabilities.borrow_mut().iter_mut() {
        if entry.id == invulnerability.id {
            *entry = invulnerability;
            add = false;
        } else {
            base.invulnerable
                .set(base.invulnerable.get() || entry.invulnerable);
            base.player_proof
                .set(base.player_proof.get() || entry.player_proof);
            let max_hit_points_loss = base.max_hit_points_loss.get();
            base.max_hit_points_loss
                .set(if entry.max_hit_points_loss < max_hit_points_loss {
                    entry.max_hit_points_loss
                } else {
                    max_hit_points_loss
                });
        }
    }

    if add {
        base.invulnerabilities.borrow_mut().push(invulnerability);
    }
}

pub fn server_object_get_object_type<This: ServerObject + ?Sized>(this: &This) -> ObjectType {
    this.common_simple_object().get_object_type()
}

pub fn server_object_set_relative_health<This: ServerObject + ?Sized>(this: &This, health: f32) {
    let base = this.server_object_base();
    base.pending_damage.add_damage_entry(
        SubObjectIds::ROOT,
        this.common_simple_object().get_max_hit_points() * health,
        DamageEntrySubObjectFate::Alive,
    );
    if health <= 0.0 {
        base.pending_damage.destroyed.set(true);
    }

    if !this.is_applying_damage() {
        let damage = DamageList::duplicate(&base.pending_damage);
        base.pending_damage.damage_entries.borrow_mut().clear();
        this.apply_damage_list(&damage);
    }
}

pub fn server_object_set_throttle<This: ServerObject + ?Sized>(_this: &This, _throttle: f32) {}

pub fn server_object_set_axis_throttle<This: ServerObject + ?Sized>(_this: &This, _throttle: Vec3) {
}

pub fn server_object_set_nudge_vector<This: ServerObject + ?Sized>(_this: &This, _nudge: Vec3) {}

pub fn server_object_set_strafe_direction<This: ServerObject + ?Sized>(
    _this: &This,
    _direction: StrafeDirection,
) {
}

pub fn server_object_set_formation_leader<This: ServerObject + ?Sized>(
    _this: &This,
    _leader: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn server_object_set_formation_offset<This: ServerObject + ?Sized>(
    _this: &This,
    _offset: Vec3,
) {
}

pub fn server_object_add_formation_follower<This: ServerObject + ?Sized>(
    _this: &This,
    _follower: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn server_object_emove_formation_follower<This: ServerObject + ?Sized>(
    _this: &This,
    _follower: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn server_object_get_formation_follower_count<This: ServerObject + ?Sized>(
    _this: &This,
) -> i32 {
    0
}

pub fn server_object_set_follow_leader<This: ServerObject + ?Sized>(
    _this: &This,
    _leader: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn server_object_set_follow_offset<This: ServerObject + ?Sized>(_this: &This, _offset: Vec3) {}

pub fn server_object_add_follow_follower<This: ServerObject + ?Sized>(
    _this: &This,
    _follower: &Rc<dyn SpaceObject>,
) {
}

pub fn server_object_emove_follow_follower<This: ServerObject + ?Sized>(
    _this: &This,
    _follower: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn server_object_fire_weapons<This: ServerObject + ?Sized>(
    _this: &This,
    _guns: &[u16],
    _count: u32,
    _target: Option<Vec3>,
    _client: ClientId,
) {
}

pub fn server_object_jettison_cargo<This: ServerObject + ?Sized>(
    _this: &This,
    _id: u16,
    _count: u32,
    _client: ClientId,
) {
}

pub fn server_object_tractor_objects<This: ServerObject + ?Sized>(
    _this: &This,
    _tractor: u16,
    _objects: &[Rc<dyn SpaceObject>],
    _client: ClientId,
) {
}

pub fn server_object_tractor_single<This: ServerObject + ?Sized>(
    _this: &This,
    _tractor: u16,
    _object: Option<&Rc<dyn SpaceObject>>,
    _client: ClientId,
) -> ObjectResult {
    ObjectResult::NotSupported
}

pub fn server_object_set_gun_target<This: ServerObject + ?Sized>(
    _this: &This,
    _gun: u16,
    _target: Option<&Rc<dyn SpaceObject>>,
    _sub_object_id: u16,
    _client: ClientId,
) {
}

pub fn server_object_set_target<This: ServerObject + ?Sized>(
    _this: &This,
    _target: Option<&Rc<dyn SpaceObject>>,
    _sub_object_id: u16,
    _client: ClientId,
) {
}

pub fn server_object_toggle_item<This: ServerObject + ?Sized>(
    _this: &This,
    _id: u16,
    _activate: bool,
    _client: ClientId,
) {
}

pub fn server_object_toggle_cruise<This: ServerObject + ?Sized>(
    _this: &This,
    _activate: bool,
    _disrupted: bool,
    _client: ClientId,
) {
}

pub fn server_object_toggle_thrusters<This: ServerObject + ?Sized>(
    _this: &This,
    _activate: bool,
    _client: ClientId,
) {
}

pub fn server_object_use_item<This: ServerObject + ?Sized>(
    _this: &This,
    _id: u16,
    _count: u32,
    _client: ClientId,
) -> ObjectResult {
    ObjectResult::NotSupported
}

pub fn server_object_equest_event<This: ServerObject + ?Sized>(
    _this: &This,
    _type: ShipRequest,
    _target: ObjectId,
    _next_ring: ObjectId,
    _no_timeout: bool,
    _callback: Option<Rc<dyn IRequestCallback>>,
) {
}

pub fn server_object_equest_cancel<This: ServerObject + ?Sized>(
    _this: &This,
    _type: ShipRequest,
    _target: ObjectId,
) {
}

pub fn server_object_go_tradelane<This: ServerObject + ?Sized>(
    _this: &This,
    _entrance: Option<&Rc<dyn ReadOnlySpaceObject>>,
    _exit: Option<&Rc<dyn ReadOnlySpaceObject>>,
    _instant: bool,
) -> ObjectResult {
    ObjectResult::NotSupported
}

pub fn server_object_stop_tradelane<This: ServerObject + ?Sized>(_this: &This) {}

pub fn server_object_equest_dock_cancel<This: ServerObject + ?Sized>(
    _this: &This,
    _reason: DockCancelReason,
) {
}

pub fn server_object_eport_launch_complete<This: ServerObject + ?Sized>(
    _this: &This,
    _from: ObjectId,
) {
}

pub fn server_object_eport_jump_in_complete<This: ServerObject + ?Sized>(
    _this: &This,
    _system_id: SystemId,
) {
}

fn space_object_database(base: &ServerObjectBase) -> Option<Rc<dyn SpaceObjectDatabase>> {
    base.star_system
        .borrow()
        .clone()
        .map(|system| system as Rc<dyn SpaceObjectDatabase>)
}

pub(crate) fn report_nested_damage<This: ServerObject + ?Sized>(this: &This) {
    Log::error(&format!(
        "ID(0x{:X}) Arch({}): Tried to apply damage of type {} within another damage callback.",
        this.get_id().value,
        this.common_simple_object()
            .get_archetype()
            .archetype_root_base()
            .nickname
            .get()
            .get_string(),
        DamageList::damage_cause_to_string().unwrap_or_default()
    ));
}

pub(crate) fn same_space_object(
    left: Option<&Rc<dyn SpaceObject>>,
    right: Option<&Rc<dyn SpaceObject>>,
) -> bool {
    match (left, right) {
        (None, None) => true,
        (Some(left), Some(right)) => std::ptr::addr_eq(Rc::as_ptr(left), Rc::as_ptr(right)),
        _ => false,
    }
}
