use crate::bases::ClientObjectsTrait;
use crate::common::ArchetypeClientProjectile;
use crate::common::EffectArchetype;
use crate::flight::ClientGameObject;
use crate::flight::ClientSimple;
use crate::flight::ClientSimpleBase;
use crate::flight::CollisionContact;
use crate::flight::CreateEffectFactory;
use crate::flight::CurrentSystem;
use crate::flight::EffectInstance;
use crate::flight::ObjectKind;
use crate::flight::Space;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::GameMode;
use liberty_game::common::UpdateLevel;
use std::cell::Cell;
use std::rc::Rc;

pub struct ClientProjectileBase {
    pub base: ClientSimpleBase,
    pub constant_effect_delay: Cell<f32>,
    pub constant_effect: Rc<EffectInstance>,
}

impl ClientProjectileBase {
    pub fn new(kind: ObjectKind) -> Self {
        Self {
            base: ClientSimpleBase::new(kind),
            constant_effect_delay: Cell::new(-1.0),
            constant_effect: EffectInstance::new(),
        }
    }
}

pub trait ClientProjectile: ClientSimple {
    fn client_projectile_base(&self) -> &ClientProjectileBase;
    fn client_projectile_rc(&self) -> Rc<dyn ClientProjectile>;
    fn start_constant_effect(&self, client_projectile: &Rc<dyn ArchetypeClientProjectile>) {
        let transform = self.get_constant_effect_transform();
        let index = self.get_instance();
        let constant_effect = client_projectile
            .archetype_client_projectile_base()
            .constant_effect
            .get();
        if !constant_effect.is_empty() {
            CreateEffectFactory::basic().create_archetype_owner_engine_instance(
                EffectArchetype::find(constant_effect.id).as_ref(),
                Some(&self.space_object_rc()),
                index.as_ref(),
                transform,
                Some(&self.client_projectile_base().constant_effect),
            );
        }
    }
    fn get_constant_effect_transform(&self) -> Transform {
        client_projectile_get_constant_effect_transform(self)
    }
    fn update_common_object(&self, delta_time: f32) {
        if self.owner_player() == Space::get_client_id() {
            self.required_common_object()
                .update(delta_time, UpdateLevel::Full);
        } else if !GameMode::is_single_player() {
            self.required_common_object()
                .update(delta_time, UpdateLevel::Dumb);
        }
    }
    fn find_zone_once(&self) {
        let base = self.client_game_object_base();
        if base.zone_timer.get() == 0.0 {
            let (zone, immersion) = CurrentSystem::find_nebula(self.get_position(), None);
            base.zone_immersion.set(immersion);
            *base.zone.borrow_mut() = zone;
            base.zone_timer.set(1.0);
        }
    }
}

pub fn client_projectile_hit_by_object<This: ClientProjectile + ?Sized>(
    _this: &This,
    _contact: &Rc<CollisionContact>,
    _sub_object: u16,
    _other: &Rc<dyn ClientGameObject>,
) {
}

pub fn client_projectile_destruct_default<This: ClientProjectile + ?Sized>(this: &This) {
    let base = this.client_projectile_base();
    base.constant_effect.release();

    base.constant_effect.delete();
    crate::flight::client_game_object_destruct_default(this);
}

pub fn client_projectile_on_created<This: ClientProjectile + ?Sized>(this: &This) {
    crate::flight::client_game_object_on_created(this);

    let client_projectile = this
        .required_common_object()
        .get_archetype()
        .require_client_object::<dyn ArchetypeClientProjectile>();
    let archetype = client_projectile.archetype_client_projectile_base();
    if !archetype.constant_effect.get().is_empty() {
        if archetype.constant_effect_delay.get() == 0.0 {
            this.start_constant_effect(&client_projectile);
        } else {
            this.client_projectile_base()
                .constant_effect_delay
                .set(archetype.constant_effect_delay.get());
        }
    }
}

pub fn client_projectile_update<This: ClientProjectile + ?Sized>(this: &This, delta: f32) {
    if this.is_vanished() {
        return;
    }

    crate::flight::client_game_object_update(this, delta);
    let constant_effect_delay = &this.client_projectile_base().constant_effect_delay;
    if constant_effect_delay.get() >= 0.0 {
        constant_effect_delay.set(constant_effect_delay.get() - delta);
        if constant_effect_delay.get() <= 0.0 {
            constant_effect_delay.set(-1.0);
            this.start_constant_effect(
                &this
                    .required_common_object()
                    .get_archetype()
                    .require_client_object(),
            );
        }
    }
}

pub fn client_projectile_explode<This: ClientProjectile + ?Sized>(
    this: &This,
    position: Option<Vector>,
) {
    this.client_game_object_base()
        .effects
        .remove(&this.client_projectile_base().constant_effect);
    crate::flight::client_game_object_explode(this, position);
}

pub fn client_projectile_get_constant_effect_transform<This: ClientProjectile + ?Sized>(
    _this: &This,
) -> Transform {
    Transform::identity()
}
