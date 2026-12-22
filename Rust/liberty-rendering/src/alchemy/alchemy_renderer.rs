use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use liberty_engine::cameras::IFxCamera;
use liberty_engine::mathematics::Transform;
use liberty_graphics::textures::TextureLibraryRef;
use liberty_graphics::{
    CullMode, PipelineTexture, RenderPipelineRef, RenderStates, TextureAddress, TextureArgument,
    TextureOperation,
};
use liberty_platform::Log;

use super::{
    AlchemyOptions, BasicParticle, BeamParticle, DustParticle, EffectParticle, FLBeamAppearance,
    FxBatchQueue, FxDrawBatch, FxEffectLibrary, FxNode, FxNodeKind, FxNodeLibrary, FxNodeRef,
    FxPool, FxRuntime, MeshParticle, OrientedParticle, PerpParticle, RectParticle,
};

const QUEUE_COUNT: usize = 4;

pub struct AlchemyRenderer {
    self_ref: Weak<AlchemyRenderer>,
    queue_heads: RefCell<[Option<FxNodeRef>; QUEUE_COUNT]>,
    queue_tails: RefCell<[Option<FxNodeRef>; QUEUE_COUNT]>,
    saved: Cell<RenderStates>,
    parent_transform: Cell<Transform>,
    drawing: Cell<bool>,
    nodes: Rc<FxNodeLibrary>,
    runtime: FxRuntime,
    root: FxNodeRef,
    camera: RefCell<Option<Rc<dyn IFxCamera>>>,
    batching: Cell<bool>,
    pub(crate) pipeline: RenderPipelineRef,
    pub(crate) textures: TextureLibraryRef,
    pub(crate) basic_pool: RefCell<FxPool<BasicParticle>>,
    pub(crate) effect_particle_pool: RefCell<FxPool<EffectParticle>>,
    pub(crate) rect_pool: RefCell<FxPool<RectParticle>>,
    pub(crate) perp_pool: RefCell<FxPool<PerpParticle>>,
    pub(crate) mesh_pool: RefCell<FxPool<MeshParticle>>,
    pub(crate) oriented_pool: RefCell<FxPool<OrientedParticle>>,
    pub(crate) dust_pool: RefCell<FxPool<DustParticle>>,
    pub(crate) beam_pool: RefCell<FxPool<BeamParticle>>,
    pub(crate) basic_batch: RefCell<FxDrawBatch>,
    pub(crate) rect_batch: RefCell<FxDrawBatch>,
    pub(crate) perp_batch: RefCell<FxDrawBatch>,
    pub(crate) oriented_batch: RefCell<FxDrawBatch>,
    pub(crate) dust_batch: RefCell<FxDrawBatch>,
    pub(crate) beam_batch: RefCell<FxDrawBatch>,
}

impl AlchemyRenderer {
    pub fn new(
        options: &AlchemyOptions,
        pipeline: &RenderPipelineRef,
        textures: &TextureLibraryRef,
    ) -> Rc<AlchemyRenderer> {
        let max_vertices = Ord::max(
            Ord::max(
                Ord::max(
                    4i32.wrapping_mul(options.basic_pool),
                    4i32.wrapping_mul(options.rect_pool),
                ),
                Ord::max(
                    4i32.wrapping_mul(options.perp_pool),
                    4i32.wrapping_mul(options.oriented_pool),
                ),
            ),
            Ord::max(
                4i32.wrapping_mul(options.dust_pool),
                FLBeamAppearance::VERTICES_PER_PARTICLE.wrapping_mul(options.beam_pool),
            ),
        );
        let max_indices = Ord::max(
            Ord::max(
                Ord::max(
                    6i32.wrapping_mul(options.basic_pool),
                    6i32.wrapping_mul(options.rect_pool),
                ),
                Ord::max(
                    6i32.wrapping_mul(options.perp_pool),
                    6i32.wrapping_mul(options.oriented_pool),
                ),
            ),
            Ord::max(
                6i32.wrapping_mul(options.dust_pool),
                FLBeamAppearance::INDICES_PER_PARTICLE.wrapping_mul(options.beam_pool),
            ),
        );
        let batch = || {
            RefCell::new(FxDrawBatch::new(
                pipeline.clone(),
                max_vertices,
                max_indices,
            ))
        };
        Rc::new_cyclic(|renderer| {
            let basic_pool = RefCell::new(FxPool::new(options.basic_pool));
            let effect_particle_pool = RefCell::new(FxPool::new(options.particle_pool));
            let rect_pool = RefCell::new(FxPool::new(options.rect_pool));
            let perp_pool = RefCell::new(FxPool::new(options.perp_pool));
            let mesh_pool = RefCell::new(FxPool::new(options.mesh_pool));
            let oriented_pool = RefCell::new(FxPool::new(options.oriented_pool));
            let dust_pool = RefCell::new(FxPool::new(options.dust_pool));
            let beam_pool = RefCell::new(FxPool::new(options.beam_pool));
            let nodes = Rc::new(FxNodeLibrary::new(renderer.clone()));
            let runtime = FxRuntime::new(
                nodes.clone(),
                Rc::new(FxEffectLibrary::new(renderer.clone())),
            );
            let root = Self::create_node_for(renderer);
            root.life_span.set(f32::MAX);
            AlchemyRenderer {
                self_ref: renderer.clone(),
                queue_heads: RefCell::new([None, None, None, None]),
                queue_tails: RefCell::new([None, None, None, None]),
                saved: Cell::new(RenderStates::default()),
                parent_transform: Cell::new(Transform::identity()),
                drawing: Cell::new(false),
                nodes,
                runtime,
                root,
                camera: RefCell::new(None),
                batching: Cell::new(false),
                pipeline: pipeline.clone(),
                textures: textures.clone(),
                basic_pool,
                effect_particle_pool,
                rect_pool,
                perp_pool,
                mesh_pool,
                oriented_pool,
                dust_pool,
                beam_pool,
                basic_batch: batch(),
                rect_batch: batch(),
                perp_batch: batch(),
                oriented_batch: batch(),
                dust_batch: batch(),
                beam_batch: batch(),
            }
        })
    }

    pub fn nodes(&self) -> &Rc<FxNodeLibrary> {
        &self.nodes
    }

    pub fn runtime(&self) -> &FxRuntime {
        &self.runtime
    }

    pub fn root(&self) -> &FxNodeRef {
        &self.root
    }

    pub fn camera(&self) -> Rc<dyn IFxCamera> {
        self.camera
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("Nothing is being drawn."))
    }

    pub fn batching(&self) -> bool {
        self.batching.get()
    }

    pub fn set_batching(&self, value: bool) {
        self.batching.set(value);
    }

    fn create_node_for(renderer: &Weak<AlchemyRenderer>) -> FxNodeRef {
        let node = FxNode::new(FxNodeKind::Node);
        node.initialize(renderer.clone(), Some("FxNode"));
        node
    }

    pub fn create_node(&self) -> FxNodeRef {
        Self::create_node_for(&self.self_ref)
    }

    fn next_in_walk(node: &FxNodeRef, root: &FxNodeRef) -> Option<FxNodeRef> {
        if let Some(child) = node.first_child.borrow().clone() {
            return Some(child);
        }
        if Rc::ptr_eq(node, root) {
            return None;
        }
        if let Some(next) = node.next_sibling.borrow().clone() {
            return Some(next);
        }
        let mut ancestor = node.parent.borrow().upgrade();
        while let Some(current) = ancestor {
            if Rc::ptr_eq(&current, root) {
                break;
            }
            if let Some(next) = current.next_sibling.borrow().clone() {
                return Some(next);
            }
            ancestor = current.parent.borrow().upgrade();
        }
        None
    }

    fn update_transform_chain(&self, first: Option<FxNodeRef>) {
        let mut node = first;
        while let Some(current) = node {
            current.update_transform(&self.parent_transform.get());
            let child = current.first_child.borrow().clone();
            if child.is_some() {
                let saved = self.parent_transform.get();
                self.parent_transform.set(current.world.get());
                self.update_transform_chain(child);
                self.parent_transform.set(saved);
            }
            node = current.next_sibling.borrow().clone();
        }
    }

    pub fn update_transforms(&self, root: Option<&FxNodeRef>) {
        let root = root.unwrap_or(&self.root).clone();
        self.parent_transform.set(Transform::identity());
        root.update_transform(&self.parent_transform.get());
        self.parent_transform.set(root.world.get());
        let first = root.first_child.borrow().clone();
        self.update_transform_chain(first);
    }

    fn update_chain(&self, seconds: f32, first: Option<FxNodeRef>) {
        let mut node = first;
        while let Some(current) = node {
            let next = current.next_sibling.borrow().clone();
            current.update(seconds);
            if current.expired.get() {
                self.retire(&current);
            } else {
                let child = current.first_child.borrow().clone();
                if child.is_some() {
                    self.update_chain(seconds, child);
                }
            }
            node = next;
        }
    }

    pub fn update(&self, seconds: f32, root: Option<&FxNodeRef>) {
        let root = root.unwrap_or(&self.root).clone();
        root.update(seconds);
        if root.expired.get() {
            self.retire(&root);
            return;
        }
        let first = root.first_child.borrow().clone();
        self.update_chain(seconds, first);
    }

    pub fn draw(&self, camera: &Rc<dyn IFxCamera>, root: Option<&FxNodeRef>) {
        if !self.drawing.get() {
            Log::warning("AlchemyRenderer.Begin must be called before Draw.");
            return;
        }
        *self.camera.borrow_mut() = Some(camera.clone());
        let root = root.unwrap_or(&self.root).clone();
        let mut node = Some(root.clone());
        while let Some(current) = node {
            current.draw();
            node = Self::next_in_walk(&current, &root);
        }
    }

    fn attach_child(parent: &FxNodeRef, node: &FxNodeRef) {
        *node.parent.borrow_mut() = Rc::downgrade(parent);
        if parent.first_child.borrow().is_none() {
            *parent.first_child.borrow_mut() = Some(node.clone());
            return;
        }
        let class_id = node.class_id();
        let mut previous: Option<FxNodeRef> = None;
        let mut next = parent.first_child.borrow().clone();
        while let Some(current) = next.clone() {
            if current.class_id() > class_id {
                break;
            }
            next = current.next_sibling.borrow().clone();
            previous = Some(current);
        }
        match &previous {
            Some(previous) => *previous.next_sibling.borrow_mut() = Some(node.clone()),
            None => *parent.first_child.borrow_mut() = Some(node.clone()),
        }
        if let Some(next) = &next {
            *next.previous_sibling.borrow_mut() = Rc::downgrade(node);
        }
        *node.previous_sibling.borrow_mut() =
            previous.as_ref().map_or_else(Weak::new, Rc::downgrade);
        *node.next_sibling.borrow_mut() = next;
    }

    pub fn add_node(&self, parent: Option<&FxNodeRef>, node: &FxNodeRef) {
        let Some(parent) = parent else {
            return;
        };
        if node.parent.borrow().upgrade().is_some() {
            return;
        }
        Self::attach_child(parent, node);
        parent.add_reference();
        node.add_reference();
    }

    pub fn remove_node(&self, node: &FxNodeRef) {
        let Some(parent) = node.parent.borrow().upgrade() else {
            return;
        };
        let previous = node.previous_sibling.borrow().upgrade();
        let next = node.next_sibling.borrow().clone();
        if let Some(previous) = &previous {
            *previous.next_sibling.borrow_mut() = next.clone();
        }
        if let Some(next) = &next {
            *next.previous_sibling.borrow_mut() =
                previous.as_ref().map_or_else(Weak::new, Rc::downgrade);
        }
        let is_first = parent
            .first_child
            .borrow()
            .as_ref()
            .is_some_and(|first| Rc::ptr_eq(first, node));
        if is_first {
            *parent.first_child.borrow_mut() = next;
        }
        *node.parent.borrow_mut() = Weak::new();
        *node.next_sibling.borrow_mut() = None;
        *node.previous_sibling.borrow_mut() = Weak::new();
        parent.release();
        node.release();
    }

    fn retire_one(&self, node: &FxNodeRef) {
        node.detach();
        self.remove_node(node);
    }

    fn retire_chain(&self, first: Option<FxNodeRef>) {
        let mut node = first;
        while let Some(current) = node {
            let next = current.next_sibling.borrow().clone();
            let child = current.first_child.borrow().clone();
            if child.is_some() {
                self.retire_chain(child);
            }
            self.retire_one(&current);
            node = next;
        }
    }

    pub fn retire(&self, node: &FxNodeRef) {
        self.retire_children(node);
        self.retire_one(node);
    }

    pub fn retire_children(&self, node: &FxNodeRef) {
        let first = node.first_child.borrow().clone();
        self.retire_chain(first);
    }

    pub fn begin(&self) -> bool {
        if self.drawing.get() {
            Log::warning("AlchemyRenderer.End must be called before Begin.");
            return false;
        }
        self.drawing.set(true);
        if self.batching.get() {
            *self.queue_heads.borrow_mut() = [None, None, None, None];
            *self.queue_tails.borrow_mut() = [None, None, None, None];
        }
        self.saved.set(*self.pipeline.borrow_mut().states());
        self.set_default_render_state();
        true
    }

    pub fn end(&self) {
        if !self.drawing.get() {
            Log::error("AlchemyRenderer.Begin must be called before End.");
            return;
        }
        self.drawing.set(false);
        if self.batching.get() {
            self.flush_batches();
        }
        let saved = self.saved.get();
        let mut pipeline = self.pipeline.borrow_mut();
        let states = pipeline.states();
        states.cull_mode = saved.cull_mode;
        states.lighting = saved.lighting;
        states.z_write_enable = saved.z_write_enable;
        states.alpha_blend_enable = saved.alpha_blend_enable;
        states.source_blend = saved.source_blend;
        states.destination_blend = saved.destination_blend;
    }

    fn set_default_render_state(&self) {
        let mut pipeline = self.pipeline.borrow_mut();
        pipeline.states().lighting = false;
        pipeline.states().z_write_enable = false;
        pipeline.states().alpha_blend_enable = true;
        pipeline.states().cull_mode = CullMode::None;
        pipeline.stage(0).color_operation = TextureOperation::Modulate;
        pipeline.stage(0).color_argument1 = TextureArgument::Texture;
        pipeline.stage(0).color_argument2 = TextureArgument::Diffuse;
        pipeline.stage(0).alpha_operation = TextureOperation::Modulate;
        pipeline.stage(0).alpha_argument1 = TextureArgument::Texture;
        pipeline.stage(0).alpha_argument2 = TextureArgument::Diffuse;
        pipeline.stage(0).texture_coordinate_index = 0;
        pipeline.stage(0).address_u = TextureAddress::Clamp;
        pipeline.stage(0).address_v = TextureAddress::Clamp;
        pipeline.stage(1).color_operation = TextureOperation::Disable;
        pipeline.stage(1).alpha_operation = TextureOperation::Disable;
        pipeline.set_texture(1, &PipelineTexture::none());
    }

    pub(crate) fn add_to_batch(&self, queue: FxBatchQueue, appearance: FxNodeRef) {
        let index = queue as usize;
        let tail = self.queue_tails.borrow()[index].clone();
        self.queue_tails.borrow_mut()[index] = Some(appearance.clone());
        match tail {
            None => self.queue_heads.borrow_mut()[index] = Some(appearance.clone()),
            Some(tail) => *tail.appearance().batch_next.borrow_mut() = Some(appearance.clone()),
        }
        *appearance.appearance().batch_next.borrow_mut() = None;
    }

    fn flush_batches(&self) {
        let heads = self.queue_heads.borrow().clone();
        for head in heads.iter().flatten() {
            let mut vertices = 0i32;
            let mut indices = 0i32;
            let mut entry = Some(head.clone());
            while let Some(current) = entry {
                let appearance = current.appearance();
                vertices = vertices.wrapping_add(appearance.vertex_count(&current));
                indices = indices.wrapping_add(appearance.index_count(&current));
                entry = appearance.batch_next.borrow().clone();
            }
            let head_appearance = head.appearance();
            head_appearance.begin_batch(head, vertices, indices);
            let mut entry = Some(head.clone());
            while let Some(current) = entry {
                let appearance = current.appearance();
                appearance.append_to_batch(&current);
                entry = appearance.batch_next.borrow().clone();
            }
            head_appearance.submit_batch(head);
        }
    }
}
