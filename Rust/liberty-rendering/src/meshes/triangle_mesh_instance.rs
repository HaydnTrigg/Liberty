use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Transform;
use liberty_engine::scene::{EngineInstance, EngineInstanceRef};
use liberty_graphics::{RenderPipelineRef, VertexData, VertexItem};

use crate::PipelineExtensions;
use crate::materials::{DrawOptions, MaterialContext, MaterialRef};
use crate::meshes::TriangleMeshArchetype;

pub struct TriangleMeshInstance {
    instance: Weak<EngineInstance>,
    uv0: Option<VertexItem>,
    uv0_data: Option<RefCell<Vec<f32>>>,
    uv0_tail: Vec<u8>,
    uv0_time: Cell<f32>,
    archetype: RefCell<Rc<TriangleMeshArchetype>>,
}

impl TriangleMeshInstance {
    pub(crate) fn new(
        archetype: Rc<TriangleMeshArchetype>,
        instance: &EngineInstanceRef,
    ) -> TriangleMeshInstance {
        let mut uv0 = None;
        let mut uv0_data = None;
        let mut uv0_tail = Vec::new();
        if archetype.data().animation().is_some() {
            let animated_uv = archetype.data().uv0();
            let data: Option<Vec<f32>> = animated_uv.data.as_ref().map(|bytes| {
                uv0_tail = bytes[bytes.len() / 4 * 4..].to_vec();
                bytes
                    .as_chunks()
                    .0
                    .iter()
                    .copied()
                    .map(f32::from_le_bytes)
                    .collect()
            });
            let indices: Rc<[u32]> = animated_uv
                .indices
                .clone()
                .unwrap_or_else(|| Rc::from(Vec::new()));
            uv0 = Some(VertexItem::new(
                VertexData::default(),
                animated_uv.size,
                animated_uv.size,
                indices,
                animated_uv.count,
            ));
            uv0_data = data.map(RefCell::new);
        }
        TriangleMeshInstance {
            instance: Rc::downgrade(instance),
            uv0,
            uv0_data,
            uv0_tail,
            uv0_time: Cell::new(0.0),
            archetype: RefCell::new(archetype),
        }
    }

    pub fn archetype(&self) -> Rc<TriangleMeshArchetype> {
        self.archetype.borrow().clone()
    }

    pub(crate) fn set_archetype(&self, value: Rc<TriangleMeshArchetype>) {
        *self.archetype.borrow_mut() = value;
    }

    pub(crate) fn update(&self, seconds: f32) {
        let Some(uv0_data) = &self.uv0_data else {
            return;
        };
        let archetype = self.archetype();
        let Some(animation) = archetype.data().animation() else {
            return;
        };
        self.uv0_time.set(self.uv0_time.get() + seconds);
        if self.uv0_time.get() >= animation.duration {
            self.uv0_time.set(self.uv0_time.get() - animation.duration);
        }
        let uv0_time = self.uv0_time.get();
        let frame_time = uv0_time * animation.fps;
        let whole_frames = liberty_platform::FloatConversion::float_to_long(frame_time) as u32;
        let frame = (whole_frames % animation.frame_count.wrapping_sub(1)) as i32;
        let fraction = frame_time - frame as f32;
        let mut coordinates = uv0_data.borrow_mut();
        let frames: &[f32] = animation.frames.as_deref().unwrap_or(&[]);
        let lookup = &animation.lookup;
        let first = frame as usize * lookup.len() * 2;
        if animation.interpolate {
            let next = first + lookup.len() * 2;
            for (lookup_index, &id) in lookup.iter().enumerate() {
                if id != u32::MAX {
                    coordinates[id as usize * 2] = (frames[next + lookup_index * 2]
                        - frames[first + lookup_index * 2])
                        * fraction
                        + frames[first + lookup_index * 2];
                    coordinates[id as usize * 2 + 1] = (frames[next + lookup_index * 2 + 1]
                        - frames[first + lookup_index * 2 + 1])
                        * fraction
                        + frames[first + lookup_index * 2 + 1];
                }
            }
        } else if frame
            != liberty_platform::FloatConversion::float_to_long(
                (uv0_time - seconds) * animation.fps,
            ) as i32
        {
            for (lookup_index, &id) in lookup.iter().enumerate() {
                if id != u32::MAX {
                    coordinates[id as usize * 2] = frames[first + lookup_index * 2];
                    coordinates[id as usize * 2 + 1] = frames[first + lookup_index * 2 + 1];
                }
            }
        }
    }

    pub(crate) fn render(
        &self,
        pipeline: &RenderPipelineRef,
        camera: &dyn IRenderCamera,
        draw_options: DrawOptions,
        modifier: Option<Transform>,
        material: Option<&MaterialRef>,
    ) {
        let Some(instance) = self.instance.upgrade() else {
            return;
        };
        let archetype = self.archetype();
        let world_to_view = camera.inverse_transform();
        let object_to_world = instance.transform();
        pipeline.borrow_mut().set_object_transform(
            &world_to_view,
            &object_to_world,
            false,
            modifier,
        );

        let options = DrawOptions {
            persistent_vertices: self.uv0.is_none(),
            persistent_indices: true,
            ..draw_options
        };
        let mut vertices = archetype.vertices().clone();
        if let Some(animated) = &self.uv0 {
            let data = match &self.uv0_data {
                Some(coordinates) => {
                    let mut bytes: Vec<u8> =
                        bytemuck::cast_slice(coordinates.borrow().as_slice()).to_vec();
                    bytes.extend_from_slice(&self.uv0_tail);
                    VertexData::new(Rc::from(bytes), 0)
                }
                None => VertexData::default(),
            };
            vertices.map_coordinates_mut()[0] = VertexItem {
                data,
                ..animated.clone()
            };
        }

        let mut context = MaterialContext {
            instance: Some(instance.clone()),
            object_to_world,
            world_to_view,
            vertices: Some(vertices),
            ..MaterialContext::new()
        };
        for group in archetype.face_groups() {
            context.indices = group.face_indices().clone();
            let mut drawn = group.material.borrow().clone();
            context.material = None;
            if let Some(material) = material {
                context.material = drawn;
                drawn = Some(material.clone());
            }
            if !group.face_indices().is_empty()
                && let Some(drawn) = drawn
            {
                drawn.submit(
                    &context,
                    group.primitive_type(),
                    group.data().min_vertex,
                    group.data().max_vertex - group.data().min_vertex + 1,
                    0,
                    group.face_indices().len() as i32,
                    options,
                );
            }
        }
    }
}
