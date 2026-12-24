use std::cell::Cell;
use std::marker::PhantomData;

use super::{
    AlchemyRenderer, FxAppearance, FxMath, FxNode, FxParticle, FxParticleChain, FxParticleKind,
    FxParticleMotion, FxSphere,
};

pub(crate) struct FxPooledAppearance<TParticle> {
    pub particles: FxParticleChain,
    particle_count: Cell<i32>,
    kind: PhantomData<TParticle>,
}

impl<TParticle: FxParticleKind> FxPooledAppearance<TParticle> {
    pub fn new() -> FxPooledAppearance<TParticle> {
        FxPooledAppearance {
            particles: FxParticleChain::new(),
            particle_count: Cell::new(0),
            kind: PhantomData,
        }
    }

    pub fn particle_count(&self) -> i32 {
        self.particle_count.get()
    }

    pub fn make_room(&self, renderer: &AlchemyRenderer) -> bool {
        let (oldest, owner) = {
            let pool = TParticle::pool(renderer).borrow();
            if pool.free_count() != 0 {
                return true;
            }
            match pool.oldest() {
                None => return false,
                Some(oldest) => (oldest, pool.particle(oldest).owner()),
            }
        };
        owner.erase_particle(oldest);
        true
    }

    pub fn new_particle(
        &self,
        node: &FxNode,
        renderer: &AlchemyRenderer,
        motion: &FxParticleMotion,
        particle_age: f32,
        particle_life_span: f32,
        at_front: bool,
    ) -> Option<i32> {
        if self.make_room(renderer) {
            Some(self.add_particle(
                node,
                renderer,
                motion,
                particle_age,
                particle_life_span,
                at_front,
            ))
        } else {
            None
        }
    }

    pub fn add_particle(
        &self,
        node: &FxNode,
        renderer: &AlchemyRenderer,
        motion: &FxParticleMotion,
        particle_age: f32,
        particle_life_span: f32,
        at_front: bool,
    ) -> i32 {
        let mut pool = TParticle::pool(renderer).borrow_mut();
        let particle = pool.allocate();
        {
            let entry = pool.particle_mut(particle);
            entry.set_owner(node.self_rc());
            entry.motion = *motion;
            entry.age = particle_age;
            entry.life_span = particle_life_span;
            entry.inverse_life_span = 1.0 / particle_life_span;
        }
        self.particle_count
            .set(self.particle_count.get().wrapping_add(1));
        if at_front {
            self.particles.push_front(&mut pool, particle);
        } else {
            self.particles.push_back(&mut pool, particle);
        }
        particle
    }

    pub fn unlink_particle(&self, renderer: &AlchemyRenderer, particle: i32) -> Option<i32> {
        let following = self
            .particles
            .unlink(&mut TParticle::pool(renderer).borrow_mut(), particle);
        self.particle_count
            .set(self.particle_count.get().wrapping_sub(1));
        following
    }

    pub fn erase_particle(&self, renderer: &AlchemyRenderer, particle: i32) -> Option<i32> {
        let following = self.unlink_particle(renderer, particle);
        TParticle::pool(renderer).borrow_mut().free(particle);
        following
    }

    pub fn advance_particles(&self, node: &FxNode, renderer: &AlchemyRenderer, seconds: f32) {
        let mut particle = self.particles.head();
        while let Some(slot) = particle {
            let expired = {
                let mut pool = TParticle::pool(renderer).borrow_mut();
                let entry = pool.particle_mut(slot);
                entry.age += seconds;
                if entry.age > entry.life_span {
                    true
                } else {
                    entry.motion.position += entry.motion.velocity * seconds;
                    particle = entry.next;
                    false
                }
            };
            if expired {
                particle = node.erase_particle(slot);
            }
        }
    }

    pub fn destroy(&self, node: &FxNode, appearance: &FxAppearance) {
        let mut particle = self.particles.head();
        while let Some(slot) = particle {
            particle = node.erase_particle(slot);
        }
        appearance.destroy_base();
    }

    pub fn bound_particles(
        &self,
        node: &FxNode,
        renderer: &AlchemyRenderer,
        radius: impl Fn(&FxParticle<TParticle>) -> f32,
        last_first: bool,
    ) -> Option<FxSphere> {
        let pool = TParticle::pool(renderer).borrow();
        let (Some(first), Some(last)) = (self.particles.head(), self.particles.tail()) else {
            return None;
        };
        let first_particle = pool.particle(first);
        let mut sphere = FxSphere::new(first_particle.motion.position, radius(first_particle));
        if !last_first {
            let mut particle = first_particle.next;
            while let Some(slot) = particle {
                let entry = pool.particle(slot);
                FxMath::grow_sphere(
                    &mut sphere,
                    &FxSphere::new(entry.motion.position, radius(entry)),
                );
                particle = entry.next;
            }
        } else if first != last {
            let last_particle = pool.particle(last);
            FxMath::grow_sphere(
                &mut sphere,
                &FxSphere::new(last_particle.motion.position, radius(last_particle)),
            );
            let mut particle = first_particle.next;
            while let Some(slot) = particle {
                if slot == last {
                    break;
                }
                let entry = pool.particle(slot);
                FxMath::grow_sphere(
                    &mut sphere,
                    &FxSphere::new(entry.motion.position, radius(entry)),
                );
                particle = entry.next;
            }
        }
        sphere.center = node.world.get().transform_point3(sphere.center);
        Some(sphere)
    }
}
