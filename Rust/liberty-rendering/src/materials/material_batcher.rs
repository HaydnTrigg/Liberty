use std::cell::{Cell, RefCell};
use std::collections::BTreeMap;
use std::rc::Rc;

use liberty_engine::mathematics::Transform;
use liberty_files::profile::ProfileFile;
use liberty_graphics::{RenderPipelineRef, VertexBufferDescription, VertexData, VertexItem};
use liberty_platform::{ListSort, PrimitiveType, eq_ignore_case};

use crate::PipelineExtensions;
use crate::materials::material_pattern::MaterialPattern;
use crate::materials::{
    BatchMapType, DrawOptions, IBatchClient, IMaterialBatcherCallback, IndexMemory, MaterialBin,
    MaterialContext, MaterialLibrary, MaterialRef,
};

#[derive(Clone)]
struct Record {
    context: MaterialContext,
    object_to_view: Transform,
    r#type: PrimitiveType,
    start_vertex: i32,
    vertex_count: i32,
    start_index: i32,
    index_count: i32,
    options: DrawOptions,
    client: Option<Rc<dyn IBatchClient>>,
    depth: f32,
}

struct BatchMap {
    r#type: BatchMapType,
    pattern: MaterialPattern,
}

struct SortEntry {
    applies_per_primitive: bool,
    depth: f32,
    record: Record,
    material: MaterialRef,
}

pub struct MaterialBatcher {
    pipeline: RenderPipelineRef,
    batch_maps: RefCell<Vec<BatchMap>>,
    batches: RefCell<BTreeMap<i64, (MaterialRef, Vec<Record>)>>,
    current_bin: Cell<MaterialBin>,
    serial: Cell<i64>,
    sorting: Cell<bool>,
    callback: RefCell<Option<Rc<dyn IMaterialBatcherCallback>>>,
    client: RefCell<Option<Rc<dyn IBatchClient>>>,
}

fn same_client(
    first: &Option<Rc<dyn IBatchClient>>,
    second: &Option<Rc<dyn IBatchClient>>,
) -> bool {
    match (first, second) {
        (Some(first), Some(second)) => std::ptr::eq(
            Rc::as_ptr(first) as *const (),
            Rc::as_ptr(second) as *const (),
        ),
        (None, None) => true,
        _ => false,
    }
}

impl MaterialBatcher {
    pub fn new(pipeline: &RenderPipelineRef) -> Rc<MaterialBatcher> {
        Rc::new(MaterialBatcher {
            pipeline: pipeline.clone(),
            batch_maps: RefCell::new(Vec::new()),
            batches: RefCell::new(BTreeMap::new()),
            current_bin: Cell::new(MaterialBin::Immediate),
            serial: Cell::new(0),
            sorting: Cell::new(true),
            callback: RefCell::new(None),
            client: RefCell::new(None),
        })
    }

    pub fn sorting(&self) -> bool {
        self.sorting.get()
    }

    pub fn set_sorting(&self, value: bool) {
        self.sorting.set(value);
    }

    pub fn callback(&self) -> Option<Rc<dyn IMaterialBatcherCallback>> {
        self.callback.borrow().clone()
    }

    pub fn set_callback(&self, value: Option<Rc<dyn IMaterialBatcherCallback>>) {
        *self.callback.borrow_mut() = value;
    }

    pub fn client(&self) -> Option<Rc<dyn IBatchClient>> {
        self.client.borrow().clone()
    }

    pub fn set_client(&self, value: Option<Rc<dyn IBatchClient>>) {
        *self.client.borrow_mut() = value;
    }

    pub fn initialize(&self) {
        let dacom = ProfileFile::dacom();
        for line in dacom.section("BatchedMaterials").lines() {
            let Some(equals) = line.find('=') else {
                continue;
            };
            let keyword = MaterialLibrary::trim_end(
                &MaterialLibrary::skip_blanks(&line[..equals + 1]),
                "=; \t",
            );
            let pattern = MaterialLibrary::trim_end(
                &MaterialLibrary::skip_blanks(&line[equals + 1..]),
                "; \t",
            );
            if eq_ignore_case(&keyword, "type") {
                self.add_batch_map(BatchMapType::Type, &pattern);
            } else if eq_ignore_case(&keyword, "name") {
                self.add_batch_map(BatchMapType::Name, &pattern);
            }
        }
        let cleared = std::mem::take(&mut *self.batches.borrow_mut());
        drop(cleared);
        self.sorting.set(true);
        self.current_bin.set(MaterialBin::Immediate);
    }

    pub fn is_batched(&self, material_name: &str, material_type: &str) -> bool {
        for map in self.batch_maps.borrow().iter() {
            let subject = match map.r#type {
                BatchMapType::Type => Some(material_type),
                BatchMapType::Name => Some(material_name),
            };
            if map.pattern.is_match(subject) {
                return true;
            }
        }
        false
    }

    pub(crate) fn batch(self: &Rc<Self>, material: &MaterialRef) {
        material.base().set_batcher(self);
        self.serial.set(self.serial.get() + 1);
        material.base().set_serial(self.serial.get());
    }

    pub fn add_batch_map(&self, map_type: BatchMapType, pattern: &str) {
        self.batch_maps.borrow_mut().push(BatchMap {
            r#type: map_type,
            pattern: MaterialPattern::new(pattern),
        });
    }

    pub fn flush(&self, clear: bool) {
        if !self.sorting.get() || self.batches.borrow().is_empty() {
            return;
        }
        self.render_sorted();
        if clear {
            let cleared = std::mem::take(&mut *self.batches.borrow_mut());
            drop(cleared);
        }
    }

    #[allow(clippy::too_many_arguments)]
    pub(crate) fn queue_primitive(
        &self,
        material: &MaterialRef,
        context: &MaterialContext,
        primitive_type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        depth: f32,
        options: DrawOptions,
    ) {
        let bin = material.bin();
        if bin == MaterialBin::Immediate || bin == MaterialBin::Sorted {
            self.current_bin.set(bin);
        }
        if self.current_bin.get() == MaterialBin::Immediate || !self.sorting.get() {
            material.apply(Some(context));
            material.render(
                context,
                primitive_type,
                start_vertex,
                vertex_count,
                start_index,
                index_count,
                options,
            );
            material.unapply(Some(context));
            return;
        }

        let prebound = options.prebound;
        let persistent_indices = options.persistent_indices;
        let copy = MaterialContext {
            instance: context.instance.clone(),
            material: context.material.clone(),
            component_context: context.component_context.clone(),
            object_to_world: context.object_to_world,
            world_to_view: context.world_to_view,
            vertex_buffer: if prebound {
                Some(context.vertex_buffer.clone().unwrap_or_default())
            } else {
                None
            },
            index_buffer: if prebound {
                Some(context.index_buffer.clone().unwrap_or_default())
            } else {
                None
            },
            vertices: if options.persistent_vertices {
                context.vertices.clone()
            } else {
                Some(Self::copy_vertices(context.required_vertices()))
            },
            indices: if persistent_indices {
                context.indices.clone()
            } else {
                IndexMemory::from_slice(
                    context
                        .indices
                        .slice(start_index as usize, index_count as usize)
                        .span(),
                )
            },
        };
        let record = Record {
            context: copy,
            object_to_view: context.world_to_view * context.object_to_world,
            r#type: primitive_type,
            start_vertex,
            vertex_count,
            start_index: if persistent_indices { start_index } else { 0 },
            index_count,
            options,
            depth,
            client: self.client(),
        };
        self.batches
            .borrow_mut()
            .entry(material.base().serial())
            .or_insert_with(|| (material.clone(), Vec::new()))
            .1
            .push(record);
    }

    fn copy_vertices(vertices: &VertexBufferDescription) -> VertexBufferDescription {
        let mut copy = VertexBufferDescription::default();
        copy.is_array_of_structures = vertices.is_array_of_structures;
        copy.is_indexed = vertices.is_indexed;
        copy.format = vertices.format;
        copy.vertex_count = vertices.vertex_count;
        copy.positions = Self::copy_item(&vertices.positions, vertices.vertex_count);
        copy.normals = Self::copy_item(&vertices.normals, vertices.vertex_count);
        copy.colors = Self::copy_item(&vertices.colors, vertices.vertex_count);
        for set in 0..VertexBufferDescription::MAP_CHANNELS {
            copy.map_coordinates_mut()[set] =
                Self::copy_item(&vertices.map_coordinates()[set], vertices.vertex_count);
        }
        copy
    }

    fn copy_item(stream: &VertexItem, vertex_count: i32) -> VertexItem {
        let data = if stream.data.is_empty() {
            VertexData::default()
        } else {
            let span = stream.data.span();
            VertexData::new(
                Rc::from(&span[..(stream.stride * stream.count) as usize]),
                0,
            )
        };
        let indices: Rc<[u32]> = if stream.indices.is_empty() {
            Rc::from(Vec::new())
        } else {
            Rc::from(&stream.indices[..vertex_count as usize])
        };
        VertexItem {
            data,
            indices,
            ..stream.clone()
        }
    }

    fn depth_row(object_to_view: &Transform) -> (f32, f32, f32, f32) {
        (
            object_to_view.orientation.m02,
            object_to_view.orientation.m12,
            object_to_view.orientation.m22,
            object_to_view.translation.z,
        )
    }

    fn build_sort_entries(&self) -> Vec<SortEntry> {
        let mut entries = Vec::new();
        for (material, records) in self.batches.borrow().values() {
            let applies_per_primitive = material.applies_per_primitive();
            for record in records {
                let depth = if record.options.has_depth {
                    -record.depth
                } else {
                    let (depth_x, depth_y, depth_z, depth_offset) =
                        Self::depth_row(&record.object_to_view);
                    let positions = &record.context.required_vertices().positions;
                    let position_bytes = positions.data.span();
                    let mut sum = 0.0f32;
                    let mut offset = 0;
                    while offset < positions.stride * positions.count {
                        let at = offset as usize;
                        let x = f32::from_le_bytes(
                            position_bytes[at..at + 4].try_into().expect("four bytes"),
                        );
                        let y = f32::from_le_bytes(
                            position_bytes[at + 4..at + 8]
                                .try_into()
                                .expect("four bytes"),
                        );
                        let z = f32::from_le_bytes(
                            position_bytes[at + 8..at + 12]
                                .try_into()
                                .expect("four bytes"),
                        );
                        sum = sum + (depth_z * z + depth_y * y) + depth_x * x + depth_offset;
                        offset += positions.stride;
                    }
                    sum / positions.count as f32
                };
                entries.push(SortEntry {
                    applies_per_primitive,
                    depth,
                    record: record.clone(),
                    material: material.clone(),
                });
            }
        }
        entries
    }

    fn compare_depth(first: f32, second: f32) -> i32 {
        if first < second {
            -1
        } else if first > second {
            1
        } else if first == second {
            0
        } else if first.is_nan() {
            if second.is_nan() { 0 } else { -1 }
        } else {
            1
        }
    }

    fn render_sorted(&self) {
        let mut entries = self.build_sort_entries();
        ListSort::sort_as_dotnet(&mut entries, |first, second| {
            Self::compare_depth(first.depth, second.depth)
        });

        let mut applied: Option<MaterialRef> = None;
        let mut applied_context: Option<MaterialContext> = None;
        let mut last_client: Option<Rc<dyn IBatchClient>> = None;
        for entry in entries {
            let record = entry.record;
            self.pipeline.borrow_mut().set_object_transform(
                &record.context.world_to_view,
                &record.context.object_to_world,
                true,
                None,
            );

            let same_material = applied.as_ref().is_some_and(|applied| {
                std::ptr::eq(
                    Rc::as_ptr(applied) as *const (),
                    Rc::as_ptr(&entry.material) as *const (),
                )
            });
            if !same_material || entry.applies_per_primitive {
                if let Some(previous) = &applied {
                    previous.unapply(applied_context.as_ref());
                }
                entry.material.apply(Some(&record.context));
                applied = Some(entry.material.clone());
            }

            if let Some(callback) = self.callback()
                && (record.client.is_none() || !same_client(&last_client, &record.client))
            {
                callback.begin_primitive(record.client.as_ref());
                last_client = record.client.clone();
            }

            let material = applied.as_ref().expect("a material is applied");
            material.render(
                &record.context,
                record.r#type,
                record.start_vertex,
                record.vertex_count,
                record.start_index,
                record.index_count,
                record.options,
            );
            applied_context = Some(record.context);
        }

        if let Some(material) = &applied {
            material.unapply(applied_context.as_ref());
        }
    }
}
