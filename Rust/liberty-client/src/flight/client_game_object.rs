use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::PerformanceOptions;
use crate::PerformanceOptionsEnumOptionType;
use crate::bases::ClientObjectsTrait;
use crate::common::ArchetypeClientMunition;
use crate::common::ArchetypeClientRoot;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::DisplayManager;
use crate::common::EffectArchetype;
use crate::common::InstanceLods;
use crate::common::LodRanges;
use crate::common::SoundSource;
use crate::common::SoundSource3DBase;
use crate::common::TextBlock;
use crate::flight::ClientAsteroidDynamicAsteroid;
use crate::flight::ClientAsteroidMediumAsteroid;
use crate::flight::ClientBeam;
use crate::flight::ClientCounterMeasure;
use crate::flight::ClientEquippedObject;
use crate::flight::ClientGuided;
use crate::flight::ClientLoot;
use crate::flight::ClientMine;
use crate::flight::ClientShip;
use crate::flight::ClientSimple;
use crate::flight::ClientSolar;
use crate::flight::CollisionContact;
use crate::flight::CreateEffectFactory;
use crate::flight::CurrentSystem;
use crate::flight::Debris;
use crate::flight::Effect;
use crate::flight::EffectInstance;
use crate::flight::EffectList;
use crate::flight::EffectSystem;
use crate::flight::EffectType;
use crate::flight::EffectTypes;
use crate::flight::EngineAppearance;
use crate::flight::ExplosionAction;
use crate::flight::ExplosionResources;
use crate::flight::LodLevel;
use crate::flight::NebulaeNebula;
use crate::flight::ObjectKind;
use crate::flight::ObjectList;
use crate::flight::ObjectLod;
use crate::flight::ObjectSound;
use crate::flight::ParticleEffect;
use crate::flight::ParticleEffectBase;
use crate::flight::Space;
use crate::flight::Standing;
use crate::flight::as_particle_effect;
use crate::screens::NeuroNet;
use crate::screens::Player;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::ActionDatabase;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeExplosion;
use liberty_game::common::ArchetypeMunition;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::ClientId;
use liberty_game::common::Collision;
use liberty_game::common::DamageList;
use liberty_game::common::DockCancelReason;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::GameObjectBase;
use liberty_game::common::GameObjectClass;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::IRequestCallback;
use liberty_game::common::LinkedSpaceObject;
use liberty_game::common::LinkedSpaceObjectBase;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::SpaceObject;
use liberty_game::common::StrafeDirection;
use liberty_game::common::SystemId;
use liberty_game::server::DestroyType;
use liberty_game::server::ObjectCollisionInfo;
use liberty_game::server::space::ShipRequest;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialBase;
use liberty_rendering::materials::appearance::AppearanceMaterial;
use liberty_rendering::materials::appearance::AppearanceValue;
use liberty_rendering::meshes::LodMode;
use liberty_rendering::meshes::RenderOptions;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientGameObjectBase {
    pub base: LinkedSpaceObjectBase,
    pub next: RefCell<Option<Rc<dyn ClientGameObject>>>,
    pub previous: RefCell<Option<Rc<dyn ClientGameObject>>>,
    pub listed_id: Cell<ObjectId>,
    pub list: RefCell<Option<Rc<ObjectList>>>,
    pub kind: ObjectKind,
    pub actions: Rc<ActionDatabase>,
    pub effects: Rc<EffectList>,
    pub zone_timer: Cell<f32>,
    pub zone: RefCell<Option<Rc<NebulaeNebula>>>,
    pub zone_immersion: Cell<f32>,
    pub explosion: RefCell<Option<Rc<ArchetypeExplosion>>>,
    pub vanished: Cell<bool>,
    pub fused: Cell<bool>,
    pub text_laid_out: Cell<bool>,
    pub text: Rc<TextBlock>,
    pub text_screen_width: Cell<i32>,
    pub hit_sounds: RefCell<Vec<Rc<ObjectSound>>>,
    pub hit_effects: RefCell<Vec<Option<Rc<dyn Effect>>>>,
    pub standing: Cell<Standing>,
    pub calls_until_attitude_lookup: Cell<i32>,
    pub scanned: Cell<bool>,
}

impl ClientGameObjectBase {
    pub const ATTITUDE_LOOKUP_INTERVAL: i32 = 8;
    pub const HIT_EFFECT_SLOTS: i32 = 3;
    pub fn new(kind: ObjectKind) -> Self {
        Self {
            base: LinkedSpaceObjectBase::new(),
            next: RefCell::new(None),
            previous: RefCell::new(None),
            listed_id: Cell::new(Default::default()),
            list: RefCell::new(None),
            kind,
            actions: ActionDatabase::new(),
            effects: EffectList::new(),
            zone_timer: Cell::new(0.0),
            zone: RefCell::new(None),
            zone_immersion: Cell::new(0.0),
            explosion: RefCell::new(None),
            vanished: Cell::new(false),
            fused: Cell::new(false),
            text_laid_out: Cell::new(false),
            text: TextBlock::new(),
            text_screen_width: Cell::new(0),
            hit_sounds: RefCell::new(Vec::new()),
            hit_effects: RefCell::new(vec![None; Self::HIT_EFFECT_SLOTS as usize]),
            standing: Cell::new(Default::default()),
            calls_until_attitude_lookup: Cell::new(-1),
            scanned: Cell::new(false),
        }
    }
    pub fn direction_transform(
        object_frame: Transform,
        direction: Vector,
        position: Vector,
    ) -> Transform {
        let mut transform = Transform::new(object_frame.orientation, Vector::default());
        let mut orientation = OrientationMatrices::look_at(transform, direction);
        let z_axis = orientation.get_k();
        orientation.set_k(orientation.get_j());
        orientation.set_j(-z_axis);
        transform.orientation = orientation;
        transform.translation = position;
        transform
    }
}

pub trait ClientGameObject: LinkedSpaceObject {
    fn client_game_object_base(&self) -> &ClientGameObjectBase;
    fn client_game_object_rc(&self) -> Rc<dyn ClientGameObject>;
    fn required_client_archetype(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.required_common_object()
            .get_archetype()
            .require_client_object()
    }
    fn owner_player(&self) -> ClientId {
        match SimpleObjectBase::cast(
            self.linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        ) {
            Some(simple) => simple.get_owner_player(),
            None => Space::get_client_id(),
        }
    }
    fn is_fused(&self) -> bool {
        client_game_object_is_fused(self)
    }
    fn is_vanished(&self) -> bool {
        client_game_object_is_vanished(self)
    }
    fn find_common_object(&self, id: ObjectId) -> bool;
    fn get_zone(&self, immersion: &mut f32) -> Option<Rc<NebulaeNebula>> {
        client_game_object_get_zone(self, immersion)
    }
    fn reset_zone(&self) {
        client_game_object_reset_zone(self)
    }
    fn make_common_object(&self, archetype: &Rc<dyn ArchetypeRoot>) {
        client_game_object_make_common_object(self, archetype)
    }
    fn create_common_object(
        &self,
        object_class: GameObjectClass,
        archetype: &Rc<dyn ArchetypeRoot>,
    ) {
        ICommonObjectLink::set_common_object(self, Some(GameObjectBase::alloc(object_class)));
        let handler = self
            .linked_space_object_base()
            .link
            .common_object()
            .map(|object| object as Rc<dyn IInstanceHandler>);
        archetype.create_instance(handler.as_ref());
        let instance = self
            .required_common_object()
            .engine_object_base()
            .instance
            .borrow()
            .clone();
        if let Some(instance) = instance {
            instance.update_joints();
        }
    }
    fn on_created(&self) {
        client_game_object_on_created(self)
    }
    fn set_owner_player(&self, client: ClientId) {
        self.required_common_object()
            .as_simple_object()
            .expect("Specified cast is not valid.")
            .set_owner_player(client);
    }
    fn get_radius(&self, center: &mut Vector) -> f32 {
        client_game_object_get_radius(self, center)
    }
    fn get_lod(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        forced: Option<&Rc<ObjectLod>>,
    ) -> Rc<ObjectLod> {
        client_game_object_get_lod(self, camera, forced)
    }
    fn pre_draw(&self) {
        client_game_object_pre_draw(self)
    }
    fn draw(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        lod: &Rc<ObjectLod>,
        appearance: Option<&Rc<dyn MaterialBase>>,
    ) -> Rc<ObjectLod> {
        client_game_object_draw(self, camera, lod, appearance)
    }
    fn set_lights(&self, camera: Option<&Rc<dyn IRenderCamera>>) {
        client_game_object_set_lights(self, camera)
    }
    fn set_vanished(&self, vanish: bool) {
        client_game_object_set_vanished(self, vanish)
    }
    fn update(&self, delta: f32) {
        client_game_object_update(self, delta)
    }
    fn collide(
        &self,
        contact: &Rc<CollisionContact>,
        other: &Rc<dyn ClientGameObject>,
        other_sub_object: u16,
    ) {
        client_game_object_collide(self, contact, other, other_sub_object)
    }
    fn hit_by_object(
        &self,
        contact: &Rc<CollisionContact>,
        sub_object: u16,
        other: &Rc<dyn ClientGameObject>,
    ) {
        client_game_object_hit_by_object(self, contact, sub_object, other)
    }
    fn hit_by_munition(
        &self,
        contact: &Rc<CollisionContact>,
        sub_object: u16,
        munition: &Rc<dyn ClientGameObject>,
    ) {
        client_game_object_hit_by_munition(self, contact, sub_object, munition)
    }
    fn set_remote_gun_target(&self, gun: u16, target: ObjectId, target_sub_object: u16) {
        client_game_object_set_remote_gun_target(self, gun, target, target_sub_object)
    }
    fn hit_object(&self, other: &Rc<dyn ClientGameObject>, other_sub_object: u16) {
        client_game_object_hit_object(self, other, other_sub_object)
    }
    fn add_hit_effect(
        &self,
        attacker: ObjectId,
        archetype: Option<&Rc<EffectArchetype>>,
        position: Vector,
        normal: Vector,
    ) {
        if same_client_object(
            Some(&self.client_game_object_rc()),
            Space::get_player().as_ref(),
        ) && !ClientConfig::is_option_on(ConfigOption::SurfaceHitEffects)
        {
            return;
        }
        let Some(archetype) = archetype else {
            return;
        };

        if archetype.visual_effect.borrow().is_some() {
            let effect: Rc<dyn ParticleEffect> = ParticleEffectBase::new_rc(EffectType::None);
            if !effect.start_effect(Some(archetype)) {
                effect.release();
            } else {
                let mut slot = 0;
                let mut least_run_time = 100.0f32;
                for candidate in 0..ClientGameObjectBase::HIT_EFFECT_SLOTS as usize {
                    let hit = self.client_game_object_base().hit_effects.borrow()[candidate]
                        .clone()
                        .map(|hit| as_particle_effect(&hit).expect("Specified cast is not valid."));
                    let Some(hit) = hit.filter(|hit| !hit.effect_base().stopped.get()) else {
                        slot = candidate;
                        break;
                    };
                    let run_time_left = hit.particle_effect_base().run_time_left.get();
                    if run_time_left < least_run_time {
                        least_run_time = run_time_left;
                        slot = candidate;
                    }
                }
                let replaced = self.client_game_object_base().hit_effects.borrow()[slot].clone();
                if let Some(replaced) = replaced {
                    as_particle_effect(&replaced)
                        .expect("Specified cast is not valid.")
                        .release_alchemy();
                    replaced.stop();
                    replaced.release();
                }
                self.client_game_object_base().hit_effects.borrow_mut()[slot] =
                    Some(effect.clone());

                let world = self.required_common_object().get_transform();
                let local_position = world.inverse_rotate_translate(position);
                let local_normal = Matrix3::transpose_multiply(world.orientation, normal);
                let transform = ClientGameObjectBase::direction_transform(
                    self.required_common_object().get_transform(),
                    local_normal,
                    local_position,
                );
                effect.attach(
                    Some(&self.space_object_rc()),
                    self.get_instance().as_ref(),
                    transform,
                );
            }
        }
        let sound_effect = archetype.sound_effect.borrow().clone();
        if let Some(sound_effect) = sound_effect {
            self.play_hit_sound(attacker, &sound_effect, position);
        }
    }
    fn add_impact_effect(
        &self,
        archetype: Option<&Rc<EffectArchetype>>,
        position: Vector,
        normal: Vector,
        velocity: Vector,
        instance: Option<&Rc<EffectInstance>>,
    ) {
        if same_client_object(
            Some(&self.client_game_object_rc()),
            Space::get_player().as_ref(),
        ) && !ClientConfig::is_option_on(ConfigOption::SplashHitEffects)
        {
            return;
        }
        let Some(archetype) =
            archetype.filter(|archetype| EffectTypes::is_enabled(archetype.effect_type.get()))
        else {
            return;
        };

        let world = self.required_common_object().get_transform();
        let local_position = world.inverse_rotate_translate(position);
        let local_normal = Matrix3::transpose_multiply(world.orientation, normal);
        let local_velocity = Matrix3::transpose_multiply(world.orientation, velocity);
        let direction = Vector::reflection(local_normal, -local_velocity);
        let transform = ClientGameObjectBase::direction_transform(
            self.required_common_object().get_transform(),
            direction,
            local_position,
        );
        CreateEffectFactory::basic().create_archetype_owner_engine_instance(
            Some(archetype),
            Some(&self.space_object_rc()),
            self.get_instance().as_ref(),
            transform,
            instance,
        );
    }
    fn play_hit_sound(
        &self,
        attacker: ObjectId,
        sound: &Rc<dyn ArchetypeClientSoundArchetype>,
        position: Vector,
    ) {
        client_game_object_play_hit_sound(self, attacker, sound, position)
    }
    fn apply_damage(&self, damage: &Rc<DamageList>) {
        client_game_object_apply_damage(self, damage)
    }
    fn destroy(&self, r#type: DestroyType) {
        client_game_object_destroy(self, r#type)
    }
    fn explode(&self, position: Option<Vector>) {
        client_game_object_explode(self, position)
    }
    fn update_zone(&self, delta: f32) {
        client_game_object_update_zone(self, delta)
    }
    fn get_standing(&self) -> Standing {
        let base = self.client_game_object_base();
        let calls = base.calls_until_attitude_lookup.get();
        if calls <= 0 {
            base.calls_until_attitude_lookup.set(if calls < 0 {
                1
            } else {
                ClientGameObjectBase::ATTITUDE_LOOKUP_INTERVAL
            });
            let player = Space::get_player();
            base.standing.set(if player.is_some() {
                NeuroNet::get_standing(player.as_ref(), Some(&self.client_game_object_rc()))
            } else {
                Standing::Neutral
            });
        } else {
            base.calls_until_attitude_lookup.set(calls - 1);
        }
        base.standing.get()
    }
    fn text_valid(&self) -> bool {
        let base = self.client_game_object_base();
        base.text_screen_width.get() == DisplayManager::screen_width() && base.text_laid_out.get()
    }
    fn set_text_valid(&self, valid: bool) {
        let base = self.client_game_object_base();
        base.text_laid_out.set(valid);
        if base.text_laid_out.get() {
            base.text_screen_width.set(DisplayManager::screen_width());
        }
    }
}

pub fn client_game_object_wrapper_of<'a, This: ClientGameObject + ?Sized>(
    _this: &This,
    common: &'a Rc<dyn GameObject>,
) -> &'a RefCell<Option<Weak<dyn LinkedSpaceObject>>> {
    &common.game_object_base().client_wrapper
}

pub fn client_game_object_get_id<This: ClientGameObject + ?Sized>(this: &This) -> ObjectId {
    match SimpleObjectBase::cast(
        this.linked_space_object_base()
            .link
            .common_object()
            .as_ref(),
    ) {
        Some(simple) => simple.get_id(),
        None => ObjectId::none(),
    }
}

pub fn client_game_object_is_fused<This: ClientGameObject + ?Sized>(this: &This) -> bool {
    this.client_game_object_base().fused.get()
}

pub fn client_game_object_is_vanished<This: ClientGameObject + ?Sized>(this: &This) -> bool {
    this.client_game_object_base().vanished.get()
}

pub fn client_game_object_get_zone<This: ClientGameObject + ?Sized>(
    this: &This,
    immersion: &mut f32,
) -> Option<Rc<NebulaeNebula>> {
    let base = this.client_game_object_base();
    *immersion = base.zone_immersion.get();
    base.zone.borrow().clone()
}

pub fn client_game_object_reset_zone<This: ClientGameObject + ?Sized>(this: &This) {
    let base = this.client_game_object_base();
    *base.zone.borrow_mut() = None;
    base.zone_immersion.set(0.0);
    base.zone_timer.set(10.0);
}

pub fn client_game_object_destruct_default<This: ClientGameObject + ?Sized>(this: &This) {
    let base = this.client_game_object_base();
    base.text.clear();

    let hit_sounds = base.hit_sounds.borrow().clone();
    for sound in hit_sounds {
        sound.source.stop();
        sound.source.release();
    }

    for slot in 0..ClientGameObjectBase::HIT_EFFECT_SLOTS as usize {
        let hit_effect = base.hit_effects.borrow()[slot].clone();
        if let Some(hit_effect) = hit_effect {
            hit_effect.stop();
            hit_effect.release();
            base.hit_effects.borrow_mut()[slot] = None;
        }
    }

    base.effects.clear(EffectType::None);
    base.actions.free();
    let explosion = base.explosion.borrow().clone();
    if explosion.is_some() {
        ExplosionResources::release(explosion.as_ref());
    }
    let common_object = this.linked_space_object_base().link.common_object();
    if let Some(common_object) = common_object {
        common_object.release();
    }

    base.text.delete();
    base.effects.delete();
    base.actions.delete();
    liberty_game::common::linked_space_object_destruct_default(this);
}

pub fn client_game_object_make_common_object<This: ClientGameObject + ?Sized>(
    this: &This,
    archetype: &Rc<dyn ArchetypeRoot>,
) {
    this.create_common_object(GameObjectClass::Object, archetype);
}

pub fn client_game_object_on_created<This: ClientGameObject + ?Sized>(this: &This) {
    let archetype = this.required_common_object().get_archetype();
    let explosion_archetype = archetype.archetype_root_base().explosion_archetype.get();
    if !explosion_archetype.is_empty() {
        let explosion = Archetype::get_explosion(explosion_archetype);
        *this.client_game_object_base().explosion.borrow_mut() = explosion.clone();
        if explosion.is_some() {
            ExplosionResources::add_reference(explosion.as_ref());
        } else {
            Log::warning(&format!(
                "Archtype({}) explosion_arch({}) not found.",
                archetype.archetype_root_base().nickname.get().get_string(),
                explosion_archetype.get_string()
            ));
        }
    }

    let mut r#type = ObjectType::None;
    this.query_object_type(&mut r#type);
    if r#type.is_ship() || r#type.is_solar() || r#type == ObjectType::Loot {
        let simple = this.client_game_object_rc().require_client_simple();
        if simple.client_simple_base().listed.get() {
            NeuroNet::watch(Some(&simple));
        }
    }
}

pub fn client_game_object_get_radius<This: ClientGameObject + ?Sized>(
    this: &This,
    center: &mut Vector,
) -> f32 {
    this.required_common_object()
        .hierarchy_radius_center(center)
}

pub fn client_game_object_get_lod<This: ClientGameObject + ?Sized>(
    this: &This,
    camera: &Rc<dyn IRenderCamera>,
    forced: Option<&Rc<ObjectLod>>,
) -> Rc<ObjectLod> {
    if let Some(forced) = forced
        && forced.visibility.get() != Visibility::Undetermined
    {
        return ObjectLod::duplicate(forced);
    }

    let mut center = Vector::default();
    let radius = this.get_radius(&mut center);
    let view = camera.inverse_transform().rotate_translate(center);

    let lod =
        ObjectLod::new_visibility_level(camera.object_visibility(view, radius), LodLevel::NotDrawn);
    if lod.visibility.get() < Visibility::PartiallyVisible {
        return lod;
    }

    let distance_squared = view.magnitude_squared();
    lod.level.set(LodLevel::Near);
    let client_archetype = this.required_client_archetype();
    let distance_render = client_archetype
        .archetype_client_root_base()
        .distance_render
        .get();
    if distance_render > 0.0 {
        if distance_squared < distance_render * distance_render {
            return lod;
        }
        lod.level.set(LodLevel::BeyondRenderDistance);
    }
    let lod_range = client_archetype
        .archetype_client_root_base()
        .lod_range
        .get();
    if lod_range > 0.0 && distance_squared > lod_range * lod_range {
        lod.level.set(LodLevel::BeyondLodRange);
    }
    lod
}

pub fn client_game_object_pre_draw<This: ClientGameObject + ?Sized>(_this: &This) {}

pub fn client_game_object_draw<This: ClientGameObject + ?Sized>(
    this: &This,
    camera: &Rc<dyn IRenderCamera>,
    lod: &Rc<ObjectLod>,
    appearance: Option<&Rc<dyn MaterialBase>>,
) -> Rc<ObjectLod> {
    this.pre_draw();
    let lod = this.get_lod(camera, Some(lod));
    if lod.visibility.get() < Visibility::PartiallyVisible
        || lod.level.get() >= LodLevel::BeyondLodRange
    {
        return lod;
    }

    if lod.level.get() < LodLevel::BeyondRenderDistance {
        this.client_game_object_base().effects.purge();
    }
    this.set_lights(Some(camera));

    let lod_mode = if !same_client_object(
        Some(&this.client_game_object_rc()),
        Space::get_player().as_ref(),
    ) {
        LodMode::Relative
    } else if LodRanges::scale() <= 0.75 {
        InstanceLods::force(this.get_instance().as_ref(), 1, None);
        LodMode::Current
    } else {
        LodMode::MostDetailed
    };
    let options = RenderOptions {
        lod: lod_mode,
        skip_culling: lod.visibility.get() == Visibility::FullyVisible
            && lod.level.get() <= LodLevel::Near,
        ..Default::default()
    };

    let index = this.get_instance();
    let environment_map = this
        .required_client_archetype()
        .archetype_client_root_base()
        .envmap_material
        .borrow()
        .value();
    let mut appearance = appearance.cloned();
    if PerformanceOptions::get_enum_option(PerformanceOptionsEnumOptionType::UseEnvironmentMaps)
        > 0.0
        && lod.level.get() < LodLevel::BeyondRenderDistance
        && appearance.is_none()
        && !environment_map.is_empty()
        && EngineAppearance::get_material(AppearanceMaterial::EnvironmentMap, &mut appearance)
    {
        EngineAppearance::set_value(
            index.as_ref(),
            &AppearanceValue::new(0, Some(environment_map)),
        );
    }

    let drawn = RenderHost::renderer().render_instance(
        &**camera,
        index.as_ref(),
        1.0,
        options,
        None,
        appearance.as_ref(),
    );
    if drawn >= Visibility::PartiallyVisible {
        RenderHost::batcher().flush(true);
    }

    ObjectLod::new_visibility_level(drawn, LodLevel::NotDrawn)
}

pub fn client_game_object_set_lights<This: ClientGameObject + ?Sized>(
    this: &This,
    camera: Option<&Rc<dyn IRenderCamera>>,
) {
    let mut center = Vector::default();
    let radius = this.get_radius(&mut center);
    let mut r#type = ObjectType::None;
    this.query_object_type(&mut r#type);
    let mut all_light_kinds = !matches!(
        r#type,
        ObjectType::Moon | ObjectType::Planet | ObjectType::Sun | ObjectType::JumpHole
    );
    if EffectSystem::get_generic_effect_performance() < 0.999 {
        all_light_kinds = false;
    }
    let base = this.client_game_object_base();
    let zone = base.zone.borrow().clone();
    CurrentSystem::light_object(
        this.get_position(),
        radius,
        camera,
        zone.as_ref(),
        base.zone_immersion.get(),
        all_light_kinds,
    );
}

pub fn client_game_object_set_vanished<This: ClientGameObject + ?Sized>(this: &This, vanish: bool) {
    this.client_game_object_base().vanished.set(vanish);
    if ICommonObjectLink::get_common_object(this).is_some() {
        this.required_common_object().enable_collisions(false);
    }
}

pub fn client_game_object_update<This: ClientGameObject + ?Sized>(this: &This, delta: f32) {
    this.client_game_object_base().actions.update(delta);
    this.update_zone(delta);
}

pub fn client_game_object_collide<This: ClientGameObject + ?Sized>(
    this: &This,
    contact: &Rc<CollisionContact>,
    other: &Rc<dyn ClientGameObject>,
    other_sub_object: u16,
) {
    other.hit_by_object(contact, other_sub_object, &this.client_game_object_rc());
    this.hit_object(other, other_sub_object);
}

pub fn client_game_object_hit_by_object<This: ClientGameObject + ?Sized>(
    this: &This,
    contact: &Rc<CollisionContact>,
    _sub_object: u16,
    other: &Rc<dyn ClientGameObject>,
) {
    let damage = Collision::compute_damage(
        contact.impulse.get().magnitude(),
        this.get_mass(),
        other.get_mass(),
    );
    let effect = this.required_client_archetype().get_hit_effect(damage);
    this.add_hit_effect(
        other.get_id(),
        effect.as_ref(),
        contact.position.get(),
        contact.normal.get(),
    );
}

pub fn client_game_object_hit_by_munition<This: ClientGameObject + ?Sized>(
    this: &This,
    contact: &Rc<CollisionContact>,
    _sub_object: u16,
    munition: &Rc<dyn ClientGameObject>,
) {
    let projectile = munition
        .required_common_object()
        .as_projectile()
        .expect("Specified cast is not valid.");
    let archetype: Rc<dyn ArchetypeRoot> = projectile.projectile_archetype();
    let munition_archetype = (archetype.clone() as Rc<dyn Any>)
        .downcast::<ArchetypeMunition>()
        .expect("Specified cast is not valid.");
    let effect = this
        .required_client_archetype()
        .get_hit_effect(munition_archetype.hull_damage.get());
    let owner = munition
        .required_common_object()
        .as_munition()
        .expect("Specified cast is not valid.")
        .get_owner();
    this.add_hit_effect(
        owner,
        effect.as_ref(),
        contact.position.get(),
        contact.normal.get(),
    );

    let client_archetype = archetype.require_client_object::<ArchetypeClientMunition>();
    this.add_impact_effect(
        client_archetype.get_hit_effect_default().as_ref(),
        contact.position.get(),
        contact.normal.get(),
        munition.required_common_object().get_velocity(),
        None,
    );
}

pub fn client_game_object_set_remote_gun_target<This: ClientGameObject + ?Sized>(
    _this: &This,
    _gun: u16,
    _target: ObjectId,
    _target_sub_object: u16,
) {
}

pub fn client_game_object_hit_object<This: ClientGameObject + ?Sized>(
    this: &This,
    other: &Rc<dyn ClientGameObject>,
    other_sub_object: u16,
) {
    if other.get_id() == ObjectId::none()
        || (!GameMode::is_single_player() && other.owner_player() != Player::client_id())
    {
        return;
    }

    let velocity = this.get_velocity() - other.get_velocity();
    let damage = Collision::compute_damage(velocity.magnitude(), other.get_mass(), this.get_mass());

    let hit = ObjectCollisionInfo {
        attacker: this.get_id(),
        target: other.get_id(),
        target_sub_object: other_sub_object,
        damage,
    };
    ClientMain::server().object_collision(hit, Player::client_id());
}

pub fn client_game_object_play_hit_sound<This: ClientGameObject + ?Sized>(
    this: &This,
    attacker: ObjectId,
    sound: &Rc<dyn ArchetypeClientSoundArchetype>,
    position: Vector,
) {
    let Some(lod_sound) = sound.get_lod_sound() else {
        return;
    };

    let hit_sounds = this.client_game_object_base().hit_sounds.borrow().clone();
    let mut source: Option<Rc<dyn SoundSource>> = None;
    for entry in &hit_sounds {
        if entry.attacker.get() == attacker
            && entry
                .source
                .required_sound_archetype()
                .archetype_client_sound_archetype_base()
                .nickname
                .get()
                .id
                == lod_sound
                    .archetype_client_sound_archetype_base()
                    .nickname
                    .get()
                    .id
        {
            source = Some(entry.source.clone());
            break;
        }
    }
    if source.is_none() {
        for entry in &hit_sounds {
            if !entry.source.is_on() {
                source = Some(entry.source.clone());
                entry.attacker.set(attacker);
                break;
            }
        }
    }
    let source = source.unwrap_or_else(|| {
        let source: Rc<dyn SoundSource> = SoundSource3DBase::new_rc();
        source.attach(this.get_instance().as_ref(), Transform::identity());
        this.client_game_object_base()
            .hit_sounds
            .borrow_mut()
            .push(ObjectSound::new(attacker, source.clone()));
        source
    });

    source.set_position(position);
    source.set_pitch(sound.get_pitch());
    if source.is_on() {
        source.set_offset(0);
    } else {
        source.play_from(Some(sound), 0);
    }
}

pub fn client_game_object_apply_damage<This: ClientGameObject + ?Sized>(
    _this: &This,
    _damage: &Rc<DamageList>,
) {
}

pub fn client_game_object_destroy<This: ClientGameObject + ?Sized>(
    this: &This,
    r#type: DestroyType,
) {
    match r#type {
        DestroyType::Fuse => {
            this.client_game_object_base().fused.set(true);
            this.explode(None);
        }
        DestroyType::Vanish => {
            this.set_vanished(true);
        }
        _ => {
            Log::error("Invalid DestroyType!");
        }
    }
}

pub fn client_game_object_explode<This: ClientGameObject + ?Sized>(
    this: &This,
    position: Option<Vector>,
) {
    let explosion = this.client_game_object_base().explosion.borrow().clone();
    let Some(explosion) = explosion else {
        this.set_vanished(true);
        return;
    };

    let base = this.client_game_object_base();
    base.effects.clear(EffectType::None);
    base.actions.add(Some(&ExplosionAction::create(
        &explosion,
        &this.client_game_object_rc(),
        position.unwrap_or_else(|| this.get_position()),
    )));
}

pub fn client_game_object_update_zone<This: ClientGameObject + ?Sized>(_this: &This, _delta: f32) {}

pub fn client_game_object_set_throttle<This: ClientGameObject + ?Sized>(
    _this: &This,
    _throttle: f32,
) {
}

pub fn client_game_object_set_axis_throttle<This: ClientGameObject + ?Sized>(
    _this: &This,
    _throttle: Vector,
) {
}

pub fn client_game_object_set_nudge_vector<This: ClientGameObject + ?Sized>(
    _this: &This,
    _nudge: Vector,
) {
}

pub fn client_game_object_set_strafe_direction<This: ClientGameObject + ?Sized>(
    _this: &This,
    _direction: StrafeDirection,
) {
}

pub fn client_game_object_set_formation_leader<This: ClientGameObject + ?Sized>(
    _this: &This,
    _leader: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn client_game_object_set_formation_offset<This: ClientGameObject + ?Sized>(
    _this: &This,
    _offset: Vector,
) {
}

pub fn client_game_object_add_formation_follower<This: ClientGameObject + ?Sized>(
    _this: &This,
    _follower: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn client_game_object_remove_formation_follower<This: ClientGameObject + ?Sized>(
    _this: &This,
    _follower: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn client_game_object_get_formation_follower_count<This: ClientGameObject + ?Sized>(
    _this: &This,
) -> i32 {
    0
}

pub fn client_game_object_set_follow_leader<This: ClientGameObject + ?Sized>(
    _this: &This,
    _leader: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn client_game_object_set_follow_offset<This: ClientGameObject + ?Sized>(
    _this: &This,
    _offset: Vector,
) {
}

pub fn client_game_object_add_follow_follower<This: ClientGameObject + ?Sized>(
    _this: &This,
    _follower: &Rc<dyn SpaceObject>,
) {
}

pub fn client_game_object_remove_follow_follower<This: ClientGameObject + ?Sized>(
    _this: &This,
    _follower: Option<&Rc<dyn SpaceObject>>,
) {
}

pub fn client_game_object_fire_weapons<This: ClientGameObject + ?Sized>(
    _this: &This,
    _guns: &[u16],
    _count: u32,
    _target: Option<Vector>,
    _client: ClientId,
) {
}

pub fn client_game_object_jettison_cargo<This: ClientGameObject + ?Sized>(
    _this: &This,
    _id: u16,
    _count: u32,
    _client: ClientId,
) {
}

pub fn client_game_object_tractor_objects<This: ClientGameObject + ?Sized>(
    _this: &This,
    _tractor: u16,
    _objects: &[Rc<dyn SpaceObject>],
    _client: ClientId,
) {
}

pub fn client_game_object_tractor_single<This: ClientGameObject + ?Sized>(
    _this: &This,
    _tractor: u16,
    _object: Option<&Rc<dyn SpaceObject>>,
    _client: ClientId,
) -> ObjectResult {
    ObjectResult::NotSupported
}

pub fn client_game_object_set_gun_target<This: ClientGameObject + ?Sized>(
    _this: &This,
    _gun: u16,
    _target: Option<&Rc<dyn SpaceObject>>,
    _sub_object_id: u16,
    _client: ClientId,
) {
}

pub fn client_game_object_set_target<This: ClientGameObject + ?Sized>(
    _this: &This,
    _target: Option<&Rc<dyn SpaceObject>>,
    _sub_object_id: u16,
    _client: ClientId,
) {
}

pub fn client_game_object_toggle_item<This: ClientGameObject + ?Sized>(
    _this: &This,
    _id: u16,
    _activate: bool,
    _client: ClientId,
) {
}

pub fn client_game_object_toggle_cruise<This: ClientGameObject + ?Sized>(
    _this: &This,
    _activate: bool,
    _disrupted: bool,
    _client: ClientId,
) {
}

pub fn client_game_object_toggle_thrusters<This: ClientGameObject + ?Sized>(
    _this: &This,
    _activate: bool,
    _client: ClientId,
) {
}

pub fn client_game_object_use_item<This: ClientGameObject + ?Sized>(
    _this: &This,
    _id: u16,
    _count: u32,
    _client: ClientId,
) -> ObjectResult {
    ObjectResult::NotSupported
}

pub fn client_game_object_request_event<This: ClientGameObject + ?Sized>(
    _this: &This,
    _type: ShipRequest,
    _target: ObjectId,
    _next_ring: ObjectId,
    _no_timeout: bool,
    _callback: Option<Rc<dyn IRequestCallback>>,
) {
}

pub fn client_game_object_request_cancel<This: ClientGameObject + ?Sized>(
    _this: &This,
    _type: ShipRequest,
    _target: ObjectId,
) {
}

pub fn client_game_object_go_tradelane<This: ClientGameObject + ?Sized>(
    _this: &This,
    _entrance: Option<&Rc<dyn ReadOnlySpaceObject>>,
    _exit: Option<&Rc<dyn ReadOnlySpaceObject>>,
    _instant: bool,
) -> ObjectResult {
    ObjectResult::NotSupported
}

pub fn client_game_object_stop_tradelane<This: ClientGameObject + ?Sized>(_this: &This) {}

pub fn client_game_object_request_dock_cancel<This: ClientGameObject + ?Sized>(
    _this: &This,
    _reason: DockCancelReason,
) {
}

pub fn client_game_object_report_launch_complete<This: ClientGameObject + ?Sized>(
    _this: &This,
    _from: ObjectId,
) {
}

pub fn client_game_object_report_jump_in_complete<This: ClientGameObject + ?Sized>(
    _this: &This,
    _system_id: SystemId,
) {
}

pub trait ClientObjectCast {
    fn as_client<T: ClientGameObject>(&self) -> Option<Rc<T>>;
    fn as_client_game_object(&self) -> Option<Rc<dyn ClientGameObject>>;
    fn as_client_simple(&self) -> Option<Rc<dyn ClientSimple>>;
    fn as_client_equipped_object(&self) -> Option<Rc<dyn ClientEquippedObject>>;
    fn require_client<T: ClientGameObject>(&self) -> Rc<T> {
        self.as_client().expect("Specified cast is not valid.")
    }
    fn require_client_game_object(&self) -> Rc<dyn ClientGameObject> {
        self.as_client_game_object()
            .expect("Specified cast is not valid.")
    }
    fn require_client_simple(&self) -> Rc<dyn ClientSimple> {
        self.as_client_simple()
            .expect("Specified cast is not valid.")
    }
    fn require_client_equipped_object(&self) -> Rc<dyn ClientEquippedObject> {
        self.as_client_equipped_object()
            .expect("Specified cast is not valid.")
    }
}

macro_rules! first_client {
    ($object:expr, $($class:ty),* $(,)?) => {
        $(if let Some(object) = $object.as_client::<$class>() {
            return Some(object);
        })*
    };
}

impl<O: ReadOnlySpaceObject + ?Sized> ClientObjectCast for Rc<O> {
    fn as_client<T: ClientGameObject>(&self) -> Option<Rc<T>> {
        let object: Rc<dyn Any> = self.read_only_space_object_rc();
        object.downcast::<T>().ok()
    }
    fn as_client_game_object(&self) -> Option<Rc<dyn ClientGameObject>> {
        first_client!(
            self,
            ClientShip,
            ClientSolar,
            ClientBeam,
            ClientGuided,
            ClientLoot,
            ClientMine,
            ClientCounterMeasure,
            ClientAsteroidMediumAsteroid,
            ClientAsteroidDynamicAsteroid,
            Debris,
        );
        None
    }
    fn as_client_simple(&self) -> Option<Rc<dyn ClientSimple>> {
        first_client!(
            self,
            ClientShip,
            ClientSolar,
            ClientBeam,
            ClientGuided,
            ClientLoot,
            ClientMine,
            ClientCounterMeasure,
        );
        None
    }
    fn as_client_equipped_object(&self) -> Option<Rc<dyn ClientEquippedObject>> {
        first_client!(self, ClientShip, ClientSolar);
        None
    }
}

pub fn same_client_object<A: ReadOnlySpaceObject + ?Sized, B: ReadOnlySpaceObject + ?Sized>(
    first: Option<&Rc<A>>,
    second: Option<&Rc<B>>,
) -> bool {
    match (first, second) {
        (Some(first), Some(second)) => std::ptr::addr_eq(Rc::as_ptr(first), Rc::as_ptr(second)),
        (None, None) => true,
        _ => false,
    }
}
