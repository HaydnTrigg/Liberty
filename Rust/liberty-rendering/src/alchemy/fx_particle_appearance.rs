use std::cmp::Ordering;
use std::rc::Rc;

use liberty_engine::mathematics::{
    FastMath, MathConstants, Matrix3, Quaternion, Transform, Vector,
};

use super::{
    AlchemyRenderer, EffectParticle, FxAppearance, FxEffectRef, FxMath, FxNode, FxNodeProperties,
    FxParticleAppearanceProperties, FxParticleKind, FxParticleMotion, FxPooledAppearance, FxSphere,
    FxTransformSelector,
};

pub(crate) struct FxParticleAppearance {
    pub pooled: FxPooledAppearance<EffectParticle>,
}

impl FxParticleAppearance {
    pub fn new() -> FxParticleAppearance {
        FxParticleAppearance {
            pooled: FxPooledAppearance::new(),
        }
    }

    pub fn create_properties() -> Rc<dyn FxNodeProperties> {
        Rc::new(FxParticleAppearanceProperties::new())
    }

    fn particle_properties(node: &FxNode) -> &FxParticleAppearanceProperties {
        node.properties_as::<FxParticleAppearanceProperties>()
    }

    pub fn emit_particle(
        &self,
        node: &FxNode,
        motion: &FxParticleMotion,
        particle_age: f32,
        particle_life_span: f32,
    ) {
        let renderer = node.renderer();
        if !self.pooled.make_room(&renderer) {
            return;
        }
        let life_name = Self::particle_properties(node).life_name.borrow().clone();
        let runtime = renderer.runtime();
        let Some(life_name) = life_name.filter(|name| !name.is_empty()) else {
            return;
        };
        let id = runtime.node_library().name_hash(Some(&life_name));
        let Some(effect) = runtime.effect_library().create(Some(&node.self_rc()), id) else {
            return;
        };
        let particle = self.pooled.add_particle(
            node,
            &renderer,
            motion,
            particle_age,
            particle_life_span,
            false,
        );
        {
            let mut pool = EffectParticle::pool(&renderer).borrow_mut();
            let entry = &mut pool.particle_mut(particle).data;
            entry.rotation = Quaternion::identity();
            entry.set_life_effect(Some(effect.clone()));
            entry.death_effect = None;
        }
        self.place_particle(node, particle, 0.0);
        if node.parameter.get() != 0.0 {
            effect.set_parameter(node.parameter.get());
        }
        if node.intensity.get() != 1.0 {
            effect.set_lod(node.intensity.get());
        }
    }

    pub fn erase_particle(&self, node: &FxNode, particle: i32) -> Option<i32> {
        let renderer = node.renderer();
        let following = self.pooled.unlink_particle(&renderer, particle);
        let (life_effect, death_effect) = {
            let pool = EffectParticle::pool(&renderer).borrow();
            let entry = &pool.particle(particle).data;
            (entry.life_effect(), entry.death_effect.clone())
        };
        life_effect.remove_nodes();
        if let Some(death_effect) = &death_effect {
            death_effect.remove_nodes();
        }
        if let Some(death_effect) = &death_effect {
            death_effect.dispose();
        }
        life_effect.dispose();
        let mut pool = EffectParticle::pool(&renderer).borrow_mut();
        {
            let entry = &mut pool.particle_mut(particle).data;
            entry.death_effect = None;
            entry.set_life_effect(None);
        }
        pool.free(particle);
        following
    }

    pub fn set_parameter(&self, node: &FxNode, value: f32) {
        node.parameter.set(value);
        let renderer = node.renderer();
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let (life_effect, death_effect) = Self::effects(&renderer, slot);
            life_effect.set_parameter(value);
            if let Some(death_effect) = death_effect {
                death_effect.set_parameter(value);
            }
            next = EffectParticle::pool(&renderer).borrow().particle(slot).next;
        }
    }

    pub fn set_intensity(&self, node: &FxNode, value: f32) {
        node.intensity.set(value);
        let renderer = node.renderer();
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let (life_effect, death_effect) = Self::effects(&renderer, slot);
            life_effect.set_lod(value);
            if let Some(death_effect) = death_effect {
                death_effect.set_lod(value);
            }
            next = EffectParticle::pool(&renderer).borrow().particle(slot).next;
        }
    }

    fn effects(renderer: &AlchemyRenderer, slot: i32) -> (FxEffectRef, Option<FxEffectRef>) {
        let pool = EffectParticle::pool(renderer).borrow();
        let entry = &pool.particle(slot).data;
        (entry.life_effect(), entry.death_effect.clone())
    }

    pub fn get_bounding_sphere(&self, node: &FxNode) -> Option<FxSphere> {
        let renderer = node.renderer();
        let mut sphere = FxSphere::default();
        let mut count = 0;
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let (life_effect, death_effect) = Self::effects(&renderer, slot);
            for effect in [Some(life_effect), death_effect] {
                let Some(effect) = effect else {
                    continue;
                };
                let Some(bounds) = effect.get_bounds() else {
                    continue;
                };
                if count == 0 {
                    sphere = bounds;
                } else {
                    FxMath::grow_sphere(&mut sphere, &bounds);
                }
                count += 1;
            }
            next = EffectParticle::pool(&renderer).borrow().particle(slot).next;
        }
        if count != 0 { Some(sphere) } else { None }
    }

    pub fn update_transform(&self, node: &FxNode, parent_transform: &Transform) {
        let death_name = Self::particle_properties(node).death_name.borrow().clone();
        if let Some(death_name) = death_name.filter(|name| !name.is_empty()) {
            let renderer = node.renderer();
            let runtime = renderer.runtime();
            let mut next = self.pooled.particles.head();
            while let Some(slot) = next {
                let (has_death_effect, alive, position) = {
                    let pool = EffectParticle::pool(&renderer).borrow();
                    let particle = pool.particle(slot);
                    (
                        particle.data.death_effect.is_some(),
                        particle.age.partial_cmp(&particle.life_span) != Some(Ordering::Greater),
                        particle.motion.position,
                    )
                };
                if !has_death_effect && !alive {
                    let id = runtime.node_library().name_hash(Some(&death_name));
                    let (created, death_effect) = runtime
                        .effect_library()
                        .create_effect(Some(&node.self_rc()), id);
                    EffectParticle::pool(&renderer)
                        .borrow_mut()
                        .particle_mut(slot)
                        .data
                        .death_effect = death_effect.clone();
                    if created && let Some(death_effect) = death_effect {
                        death_effect.set_transform(
                            FxTransformSelector::Local,
                            &Transform::from_translation(position),
                        );
                        if node.parameter.get() != 0.0 {
                            death_effect.set_parameter(node.parameter.get());
                        }
                        if node.intensity.get() != 1.0 {
                            death_effect.set_lod(node.intensity.get());
                        }
                    }
                }
                next = EffectParticle::pool(&renderer).borrow().particle(slot).next;
            }
        }
        node.update_transform_base(parent_transform);
    }

    fn place_particle(&self, node: &FxNode, particle: i32, seconds: f32) {
        let renderer = node.renderer();
        let properties = Self::particle_properties(node);
        let (velocity, position, rotation) = {
            let mut pool = EffectParticle::pool(&renderer).borrow_mut();
            let entry = pool.particle_mut(particle);
            entry.motion.position += entry.motion.velocity * seconds;
            (
                entry.motion.velocity,
                entry.motion.position,
                entry.data.rotation,
            )
        };
        let mut local = Transform::from_translation(position);
        if properties.use_dynamic_rotation.get() {
            let inverse = FastMath::inverse_square_root(
                velocity.y * velocity.y + velocity.x * velocity.x + velocity.z * velocity.z,
            );
            let direction = Vector::new(
                velocity.x * inverse,
                velocity.y * inverse,
                velocity.z * inverse,
            );
            let speed = FastMath::length(velocity);
            let mut target;
            if direction.y.abs() < 0.99 {
                target = Quaternion::from_axis_angle(
                    Vector::new(direction.z, 0.0, -direction.x),
                    f64::from(direction.y).acos() as f32,
                );
            } else {
                let turn = Quaternion::from_axis_angle(
                    Vector::new(0.0, -direction.z, direction.y),
                    f64::from(direction.x).acos() as f32,
                );
                let quarter = Quaternion::from_axis_angle(
                    Vector::new(0.0, 0.0, 1.0),
                    -90.0 * MathConstants::DEGREES_TO_RADIANS,
                );
                target = turn * quarter;
            }
            if properties.smooth_rotation.get() {
                let mut step;
                if speed < 0.5 {
                    target = Quaternion::identity();
                    step = seconds + 0.01;
                } else {
                    step = speed * seconds;
                }
                if step > 1.0 {
                    step = 1.0;
                }
                let rotation = Quaternion::slerp(rotation, target, step);
                EffectParticle::pool(&renderer)
                    .borrow_mut()
                    .particle_mut(particle)
                    .data
                    .rotation = rotation;
                local.orientation = Matrix3::from_quaternion(rotation);
            } else {
                local.orientation = Matrix3::from_quaternion(target);
            }
        }
        let life_effect = EffectParticle::pool(&renderer)
            .borrow()
            .particle(particle)
            .data
            .life_effect();
        life_effect.set_transform(FxTransformSelector::Local, &local);
    }

    pub fn update(&self, node: &FxNode, appearance: &FxAppearance, seconds: f32) {
        appearance.start_update(node, seconds, self.pooled.particles.head().is_some());
        appearance.apply_fields::<EffectParticle>(
            node,
            self.pooled.particles.head(),
            Some(&|particle| particle.age < particle.life_span),
        );
        let renderer = node.renderer();
        let mut particle = self.pooled.particles.head();
        while let Some(slot) = particle {
            let (alive, life_effect, death_effect) = {
                let pool = EffectParticle::pool(&renderer).borrow();
                let entry = pool.particle(slot);
                (
                    entry.age <= entry.life_span,
                    entry.data.life_effect(),
                    entry.data.death_effect.clone(),
                )
            };
            if alive {
                let expired = {
                    let mut pool = EffectParticle::pool(&renderer).borrow_mut();
                    let entry = pool.particle_mut(slot);
                    entry.age += seconds;
                    entry.age > entry.life_span
                };
                if expired {
                    if life_effect.has_nodes() {
                        life_effect.remove_emitters();
                    }
                } else {
                    self.place_particle(node, slot, seconds);
                }
            } else if !life_effect.has_nodes()
                && death_effect
                    .as_ref()
                    .is_none_or(|death_effect| !death_effect.has_nodes())
            {
                particle = node.erase_particle(slot);
                continue;
            }
            particle = EffectParticle::pool(&renderer).borrow().particle(slot).next;
        }
    }
}
