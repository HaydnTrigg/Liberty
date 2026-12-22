use std::rc::Rc;

use liberty_engine::mathematics::{Transform, Vector};

use super::{
    FxAppearance, FxMeshAppearanceProperties, FxNode, FxNodeProperties, FxParticleKind,
    FxParticleMotion, FxPooledAppearance, FxSphere, MeshParticle,
};

pub(crate) struct FxMeshAppearance {
    pub pooled: FxPooledAppearance<MeshParticle>,
}

impl FxMeshAppearance {
    pub fn new() -> FxMeshAppearance {
        FxMeshAppearance {
            pooled: FxPooledAppearance::new(),
        }
    }

    pub fn create_properties() -> Rc<dyn FxNodeProperties> {
        Rc::new(FxMeshAppearanceProperties::new())
    }

    fn mesh_properties(node: &FxNode) -> &FxMeshAppearanceProperties {
        node.properties_as::<FxMeshAppearanceProperties>()
    }

    fn particle_transform(node: &FxNode, position: Vector, age_fraction: f32) -> Transform {
        node.world.get()
            * Transform::from_translation(position)
            * Self::mesh_properties(node)
                .particle_transform
                .sample(node.parameter.get(), age_fraction)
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
        let Some(factory) = renderer.runtime().mesh_factory() else {
            return;
        };
        let properties = Self::mesh_properties(node);
        let name = properties.mesh_name.borrow().clone();
        let Some(mesh) = factory.create(
            name.as_deref(),
            node.world.get().rotate_translate(motion.position),
        ) else {
            return;
        };
        if properties.use_particle_transform.get() {
            mesh.set_transform(Self::particle_transform(
                node,
                motion.position,
                particle_age / particle_life_span,
            ));
        }
        let particle = self.pooled.add_particle(
            node,
            &renderer,
            motion,
            particle_age,
            particle_life_span,
            false,
        );
        MeshParticle::pool(&renderer)
            .borrow_mut()
            .particle_mut(particle)
            .data
            .mesh = Some(mesh);
    }

    pub fn erase_particle(&self, node: &FxNode, particle: i32) -> Option<i32> {
        let renderer = node.renderer();
        let following = self.pooled.erase_particle(&renderer, particle);
        let mesh = MeshParticle::pool(&renderer)
            .borrow_mut()
            .particle_mut(particle)
            .data
            .mesh
            .take();
        if let Some(mesh) = mesh {
            mesh.destroy();
        }
        following
    }

    pub fn get_bounding_sphere(&self, node: &FxNode) -> Option<FxSphere> {
        let renderer = node.renderer();
        self.pooled.bound_particles(node, &renderer, |_| 0.0, false)
    }

    pub fn update_transform(&self, node: &FxNode, parent_transform: &Transform) {
        node.update_transform_base(parent_transform);
        let renderer = node.renderer();
        let use_particle_transform = Self::mesh_properties(node).use_particle_transform.get();
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let (mesh, position, age_fraction) = {
                let pool = MeshParticle::pool(&renderer).borrow();
                let particle = pool.particle(slot);
                (
                    particle.data.mesh.clone(),
                    particle.motion.position,
                    particle.age / particle.life_span,
                )
            };
            if let Some(mesh) = mesh {
                if use_particle_transform {
                    mesh.set_transform(Self::particle_transform(node, position, age_fraction));
                } else {
                    let mut transform = mesh.transform();
                    transform.translation = node.world.get().rotate_translate(position);
                    mesh.set_transform(transform);
                }
            }
            next = MeshParticle::pool(&renderer).borrow().particle(slot).next;
        }
    }

    pub fn update(&self, node: &FxNode, appearance: &FxAppearance, seconds: f32) {
        appearance.start_update(node, seconds, self.pooled.particles.head().is_some());
        appearance.apply_fields::<MeshParticle>(node, self.pooled.particles.head(), None);
        let renderer = node.renderer();
        let mut particle = self.pooled.particles.head();
        while let Some(slot) = particle {
            let (expired, mesh) = {
                let mut pool = MeshParticle::pool(&renderer).borrow_mut();
                let entry = pool.particle_mut(slot);
                entry.age += seconds;
                if entry.age > entry.life_span {
                    (true, None)
                } else {
                    entry.motion.position += entry.motion.velocity * seconds;
                    (false, entry.data.mesh.clone())
                }
            };
            if expired {
                particle = node.erase_particle(slot);
            } else {
                if let Some(mesh) = mesh {
                    mesh.update(seconds);
                }
                particle = MeshParticle::pool(&renderer).borrow().particle(slot).next;
            }
        }
    }

    pub fn draw(&self, node: &FxNode) {
        let renderer = node.renderer();
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let mesh = MeshParticle::pool(&renderer)
                .borrow()
                .particle(slot)
                .data
                .mesh
                .clone();
            if let Some(mesh) = mesh {
                mesh.render(&*renderer.camera());
            }
            next = MeshParticle::pool(&renderer).borrow().particle(slot).next;
        }
    }
}
