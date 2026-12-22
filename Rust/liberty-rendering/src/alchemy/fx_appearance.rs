use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::mathematics::Transform;
use liberty_graphics::textures::TextureFrame;

use crate::PipelineExtensions;

use super::{
    FLBeamAppearance, FLDustAppearance, FxBasicAppearance, FxBatchQueue, FxBlendPair,
    FxMeshAppearance, FxNode, FxNodeKind, FxNodeProperties, FxNodeRef, FxOrientedAppearance,
    FxParticle, FxParticleAppearance, FxParticleKind, FxParticleMotion, FxPerpAppearance,
    FxRectAppearance, FxSphere, FxTexturedProperties,
};

type ParticleFilter<'a, TParticle> = &'a dyn Fn(&FxParticle<TParticle>) -> bool;

pub(crate) enum FxAppearanceKind {
    Basic(FxBasicAppearance),
    Particle(FxParticleAppearance),
    Rect(FxRectAppearance),
    Perp(FxPerpAppearance),
    Mesh(FxMeshAppearance),
    Oriented(FxOrientedAppearance),
    FLDust(FLDustAppearance),
    FLBeam(FLBeamAppearance),
}

pub(crate) struct FxAppearance {
    pub fields: RefCell<Vec<FxNodeRef>>,
    emitters: Cell<i32>,
    pub batch_next: RefCell<Option<FxNodeRef>>,
    kind: FxAppearanceKind,
}

impl FxAppearance {
    pub const CLASS_ID: i32 = 100;

    pub fn new(kind: FxAppearanceKind) -> FxAppearance {
        FxAppearance {
            fields: RefCell::new(Vec::new()),
            emitters: Cell::new(0),
            batch_next: RefCell::new(None),
            kind,
        }
    }

    pub fn type_name(&self) -> &'static str {
        match &self.kind {
            FxAppearanceKind::Basic(_) => "Liberty.Rendering.Alchemy.FxBasicAppearance",
            FxAppearanceKind::Particle(_) => "Liberty.Rendering.Alchemy.FxParticleAppearance",
            FxAppearanceKind::Rect(_) => "Liberty.Rendering.Alchemy.FxRectAppearance",
            FxAppearanceKind::Perp(_) => "Liberty.Rendering.Alchemy.FxPerpAppearance",
            FxAppearanceKind::Mesh(_) => "Liberty.Rendering.Alchemy.FxMeshAppearance",
            FxAppearanceKind::Oriented(_) => "Liberty.Rendering.Alchemy.FxOrientedAppearance",
            FxAppearanceKind::FLDust(_) => "Liberty.Rendering.Alchemy.FLDustAppearance",
            FxAppearanceKind::FLBeam(_) => "Liberty.Rendering.Alchemy.FLBeamAppearance",
        }
    }

    pub fn particle_count(&self) -> i32 {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => appearance.pooled.particle_count(),
            FxAppearanceKind::Particle(_) => 0,
            FxAppearanceKind::Rect(appearance) => appearance.pooled.particle_count(),
            FxAppearanceKind::Perp(appearance) => appearance.pooled.particle_count(),
            FxAppearanceKind::Mesh(appearance) => appearance.pooled.particle_count(),
            FxAppearanceKind::Oriented(appearance) => appearance.pooled.particle_count(),
            FxAppearanceKind::FLDust(appearance) => appearance.pooled.particle_count(),
            FxAppearanceKind::FLBeam(appearance) => appearance.pooled.particle_count(),
        }
    }

    pub fn vertex_count(&self, node: &FxNode) -> i32 {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => appearance.vertex_count(),
            FxAppearanceKind::Rect(appearance) => appearance.vertex_count(),
            FxAppearanceKind::Perp(appearance) => appearance.vertex_count(),
            FxAppearanceKind::Oriented(appearance) => appearance.vertex_count(),
            FxAppearanceKind::FLDust(appearance) => appearance.vertex_count(),
            FxAppearanceKind::FLBeam(appearance) => appearance.vertex_count(node),
            FxAppearanceKind::Particle(_) | FxAppearanceKind::Mesh(_) => 0,
        }
    }

    pub fn index_count(&self, node: &FxNode) -> i32 {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => appearance.index_count(),
            FxAppearanceKind::Rect(appearance) => appearance.index_count(),
            FxAppearanceKind::Perp(appearance) => appearance.index_count(),
            FxAppearanceKind::Oriented(appearance) => appearance.index_count(),
            FxAppearanceKind::FLDust(appearance) => appearance.index_count(),
            FxAppearanceKind::FLBeam(appearance) => appearance.index_count(node),
            FxAppearanceKind::Particle(_) | FxAppearanceKind::Mesh(_) => 0,
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        match &self.kind {
            FxAppearanceKind::Basic(_) => FxBasicAppearance::create_properties(),
            FxAppearanceKind::Particle(_) => FxParticleAppearance::create_properties(),
            FxAppearanceKind::Rect(_) => FxRectAppearance::create_properties(),
            FxAppearanceKind::Perp(_) => FxPerpAppearance::create_properties(),
            FxAppearanceKind::Mesh(_) => FxMeshAppearance::create_properties(),
            FxAppearanceKind::Oriented(_) => FxOrientedAppearance::create_properties(),
            FxAppearanceKind::FLDust(_) => FLDustAppearance::create_properties(),
            FxAppearanceKind::FLBeam(_) => FLBeamAppearance::create_properties(),
        }
    }

    pub fn clone_appearance(&self, node: &FxNode) -> FxNodeRef {
        let kind = match &self.kind {
            FxAppearanceKind::Basic(_) => FxAppearanceKind::Basic(FxBasicAppearance::new()),
            FxAppearanceKind::Particle(_) => {
                FxAppearanceKind::Particle(FxParticleAppearance::new())
            }
            FxAppearanceKind::Rect(_) => FxAppearanceKind::Rect(FxRectAppearance::new()),
            FxAppearanceKind::Perp(_) => FxAppearanceKind::Perp(FxPerpAppearance::new()),
            FxAppearanceKind::Mesh(_) => FxAppearanceKind::Mesh(FxMeshAppearance::new()),
            FxAppearanceKind::Oriented(_) => {
                FxAppearanceKind::Oriented(FxOrientedAppearance::new())
            }
            FxAppearanceKind::FLDust(_) => FxAppearanceKind::FLDust(FLDustAppearance::new()),
            FxAppearanceKind::FLBeam(_) => FxAppearanceKind::FLBeam(FLBeamAppearance::new()),
        };
        let clone = FxNode::new(FxNodeKind::Appearance(FxAppearance::new(kind)));
        node.clone_into(&clone);
        let target = clone.appearance();
        for field in self.fields.borrow().iter() {
            field.add_reference();
            target.fields.borrow_mut().push(field.clone());
        }
        clone
    }

    pub fn begin_batch(&self, node: &FxNode, vertex_count: i32, index_count: i32) -> bool {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => {
                appearance.begin_batch(node, vertex_count, index_count)
            }
            FxAppearanceKind::Rect(appearance) => {
                appearance.begin_batch(node, vertex_count, index_count)
            }
            FxAppearanceKind::Perp(appearance) => {
                appearance.begin_batch(node, vertex_count, index_count)
            }
            FxAppearanceKind::FLBeam(appearance) => {
                appearance.begin_batch(node, vertex_count, index_count)
            }
            _ => true,
        }
    }

    pub fn submit_batch(&self, node: &FxNode) {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => appearance.submit_batch(node),
            FxAppearanceKind::Rect(appearance) => appearance.submit_batch(node),
            FxAppearanceKind::Perp(appearance) => appearance.submit_batch(node),
            FxAppearanceKind::FLBeam(appearance) => appearance.submit_batch(node),
            _ => {}
        }
    }

    pub fn append_to_batch(&self, node: &FxNode) {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => appearance.append_to_batch(node),
            FxAppearanceKind::Rect(appearance) => appearance.append_to_batch(node),
            FxAppearanceKind::Perp(appearance) => appearance.append_to_batch(node),
            FxAppearanceKind::FLBeam(appearance) => appearance.append_to_batch(node, self),
            _ => {}
        }
    }

    pub fn attach_field(&self, field: &FxNodeRef) {
        field.add_reference();
        self.fields.borrow_mut().push(field.clone());
    }

    pub fn begin_emission(&self, node: &FxNode) {
        for field in self.fields.borrow().iter() {
            field.field().prepare(field, node);
        }
    }

    pub fn admit_particle(
        &self,
        _node: &FxNode,
        motion: &FxParticleMotion,
        particle_age: f32,
        particle_life_span: f32,
    ) -> bool {
        if f64::from(particle_life_span) < 0.01 {
            return false;
        }
        let mut particle = *motion;
        let mut field_age = particle_age;
        for field in self.fields.borrow().iter() {
            field.field().affect(field, &mut particle, &mut field_age);
            if field_age != particle_age && field_age > particle_life_span {
                return false;
            }
        }
        true
    }

    pub fn emit_particle(
        &self,
        node: &FxNode,
        motion: &FxParticleMotion,
        particle_age: f32,
        particle_life_span: f32,
    ) {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => {
                appearance.emit_particle(node, motion, particle_age, particle_life_span)
            }
            FxAppearanceKind::Particle(appearance) => {
                appearance.emit_particle(node, motion, particle_age, particle_life_span)
            }
            FxAppearanceKind::Rect(appearance) => {
                appearance.emit_particle(node, motion, particle_age, particle_life_span)
            }
            FxAppearanceKind::Perp(appearance) => {
                appearance.emit_particle(node, motion, particle_age, particle_life_span)
            }
            FxAppearanceKind::Mesh(appearance) => {
                appearance.emit_particle(node, motion, particle_age, particle_life_span)
            }
            FxAppearanceKind::Oriented(appearance) => {
                appearance.emit_particle(node, motion, particle_age, particle_life_span)
            }
            FxAppearanceKind::FLDust(appearance) => {
                appearance.emit_particle(node, motion, particle_age, particle_life_span)
            }
            FxAppearanceKind::FLBeam(appearance) => {
                appearance.emit_particle(node, motion, particle_age, particle_life_span)
            }
        }
    }

    pub fn end_emission(&self) {
        for field in self.fields.borrow().iter() {
            field.field().end_pass();
        }
    }

    pub fn add_emitter(&self) {
        self.emitters.set(self.emitters.get().wrapping_add(1));
    }

    pub fn remove_emitter(&self) {
        self.emitters.set(self.emitters.get().wrapping_sub(1));
    }

    pub fn start_update(&self, node: &FxNode, seconds: f32, has_particles: bool) {
        node.age.set(node.age.get() + seconds);
        if self.emitters.get() == 0 && !has_particles {
            node.expired.set(true);
        }
    }

    pub fn apply_fields<TParticle: FxParticleKind>(
        &self,
        node: &FxNode,
        first: Option<i32>,
        admit: Option<ParticleFilter<'_, TParticle>>,
    ) {
        let renderer = node.renderer();
        let mut index = 0;
        loop {
            let field = {
                let fields = self.fields.borrow();
                if index >= fields.len() {
                    break;
                }
                fields[index].clone()
            };
            if field.is_detached() {
                self.fields.borrow_mut().remove(index);
                field.release();
                continue;
            }
            let kind = field.field();
            kind.prepare(&field, node);
            {
                let mut pool = TParticle::pool(&renderer).borrow_mut();
                let mut particle = first;
                while let Some(slot) = particle {
                    let entry = pool.particle_mut(slot);
                    if admit.is_none_or(|admit| admit(entry)) {
                        kind.affect(&field, &mut entry.motion, &mut entry.age);
                    }
                    particle = entry.next;
                }
            }
            kind.end_pass();
            index += 1;
        }
    }

    pub fn destroy_base(&self) {
        let fields = self.fields.borrow().clone();
        for field in fields.iter() {
            field.release();
        }
        self.fields.borrow_mut().clear();
    }

    pub fn flip_frame(frame: &mut TextureFrame, properties: &FxTexturedProperties) {
        if properties.flip_texture_u.get() {
            (frame.u0, frame.u1) = (frame.u1, frame.u0);
        }
        if properties.flip_texture_v.get() {
            (frame.v0, frame.v1) = (frame.v1, frame.v0);
        }
    }

    pub fn set_batch_state(
        node: &FxNode,
        blend: FxBlendPair,
        frame: &TextureFrame,
        model_view: &Transform,
    ) {
        let renderer = node.renderer();
        let mut pipeline = renderer.pipeline.borrow_mut();
        pipeline.states().source_blend = blend.source;
        pipeline.states().destination_blend = blend.destination;
        pipeline.set_texture(0, &frame.texture());
        pipeline.set_model_view_transform(model_view);
    }

    pub fn draw_batched(&self, node: &FxNode, queue: FxBatchQueue) {
        let renderer = node.renderer();
        if renderer.batching() {
            renderer.add_to_batch(queue, node.self_rc());
            return;
        }
        if self.begin_batch(node, self.vertex_count(node), self.index_count(node)) {
            self.append_to_batch(node);
            self.submit_batch(node);
        }
    }

    pub fn update(&self, node: &FxNode, seconds: f32) {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => appearance.update(node, self, seconds),
            FxAppearanceKind::Particle(appearance) => appearance.update(node, self, seconds),
            FxAppearanceKind::Rect(appearance) => appearance.update(node, self, seconds),
            FxAppearanceKind::Perp(appearance) => appearance.update(node, self, seconds),
            FxAppearanceKind::Mesh(appearance) => appearance.update(node, self, seconds),
            FxAppearanceKind::Oriented(appearance) => appearance.update(node, self, seconds),
            FxAppearanceKind::FLDust(appearance) => appearance.update(node, self, seconds),
            FxAppearanceKind::FLBeam(appearance) => appearance.update(node, self, seconds),
        }
    }

    pub fn draw(&self, node: &FxNode) {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => appearance.draw(node, self),
            FxAppearanceKind::Particle(_) => {}
            FxAppearanceKind::Rect(appearance) => appearance.draw(node, self),
            FxAppearanceKind::Perp(appearance) => appearance.draw(node, self),
            FxAppearanceKind::Mesh(appearance) => appearance.draw(node),
            FxAppearanceKind::Oriented(appearance) => appearance.draw(node),
            FxAppearanceKind::FLDust(appearance) => appearance.draw(node),
            FxAppearanceKind::FLBeam(appearance) => appearance.draw(node, self),
        }
    }

    pub fn destroy(&self, node: &FxNode) {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => appearance.destroy(node, self),
            FxAppearanceKind::Particle(appearance) => appearance.pooled.destroy(node, self),
            FxAppearanceKind::Rect(appearance) => appearance.destroy(node, self),
            FxAppearanceKind::Perp(appearance) => appearance.destroy(node, self),
            FxAppearanceKind::Mesh(appearance) => appearance.pooled.destroy(node, self),
            FxAppearanceKind::Oriented(appearance) => appearance.destroy(node, self),
            FxAppearanceKind::FLDust(appearance) => appearance.destroy(node, self),
            FxAppearanceKind::FLBeam(appearance) => appearance.destroy(node, self),
        }
    }

    pub fn update_transform(&self, node: &FxNode, parent_transform: &Transform) {
        match &self.kind {
            FxAppearanceKind::Particle(appearance) => {
                appearance.update_transform(node, parent_transform)
            }
            FxAppearanceKind::Mesh(appearance) => {
                appearance.update_transform(node, parent_transform)
            }
            _ => node.update_transform_base(parent_transform),
        }
    }

    pub fn set_parameter(&self, node: &FxNode, value: f32) {
        match &self.kind {
            FxAppearanceKind::Particle(appearance) => appearance.set_parameter(node, value),
            _ => node.parameter.set(value),
        }
    }

    pub fn set_intensity(&self, node: &FxNode, value: f32) {
        match &self.kind {
            FxAppearanceKind::Particle(appearance) => appearance.set_intensity(node, value),
            _ => node.intensity.set(value),
        }
    }

    pub fn get_bounding_sphere(&self, node: &FxNode) -> Option<FxSphere> {
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => appearance.get_bounding_sphere(node),
            FxAppearanceKind::Particle(appearance) => appearance.get_bounding_sphere(node),
            FxAppearanceKind::Rect(appearance) => appearance.get_bounding_sphere(node),
            FxAppearanceKind::Perp(appearance) => appearance.get_bounding_sphere(node),
            FxAppearanceKind::Mesh(appearance) => appearance.get_bounding_sphere(node),
            FxAppearanceKind::Oriented(appearance) => appearance.get_bounding_sphere(node),
            FxAppearanceKind::FLDust(appearance) => appearance.get_bounding_sphere(node),
            FxAppearanceKind::FLBeam(appearance) => appearance.get_bounding_sphere(node),
        }
    }

    pub fn erase_particle(&self, node: &FxNode, slot: i32) -> Option<i32> {
        let renderer = node.renderer();
        match &self.kind {
            FxAppearanceKind::Basic(appearance) => {
                appearance.pooled.erase_particle(&renderer, slot)
            }
            FxAppearanceKind::Particle(appearance) => appearance.erase_particle(node, slot),
            FxAppearanceKind::Rect(appearance) => appearance.pooled.erase_particle(&renderer, slot),
            FxAppearanceKind::Perp(appearance) => appearance.pooled.erase_particle(&renderer, slot),
            FxAppearanceKind::Mesh(appearance) => appearance.erase_particle(node, slot),
            FxAppearanceKind::Oriented(appearance) => {
                appearance.pooled.erase_particle(&renderer, slot)
            }
            FxAppearanceKind::FLDust(appearance) => {
                appearance.pooled.erase_particle(&renderer, slot)
            }
            FxAppearanceKind::FLBeam(appearance) => {
                appearance.pooled.erase_particle(&renderer, slot)
            }
        }
    }
}
