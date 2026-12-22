use std::any::Any;
use std::cell::{Cell, OnceCell, RefCell};
use std::rc::{Rc, Weak};

use liberty_files::utf::UtfEntry;
use liberty_graphics::numerics::{Matrix4x4, Vector4};
use liberty_graphics::textures::TextureReference;
use liberty_graphics::{
    CompareFunction, CullMode, Material, PipelineTexture, RenderPipelineRef, TextureTransformFlags,
};
use liberty_platform::{DacomCrc, Log, PrimitiveType, VertexFormat};

use crate::materials::material_vertex_format::MaterialVertexFormat;
use crate::materials::{
    DrawOptions, MaterialBatcher, MaterialBin, MaterialContext, MaterialLibrary, MaterialReader,
    MaterialServices, MaterialStates, MaterialTexture,
};
use crate::pipeline_extensions;

pub type MaterialRef = Rc<dyn MaterialBase>;

pub trait MaterialBase: Any {
    fn base(&self) -> &MaterialFields;

    fn type_name(&self) -> &str;

    fn is_translucent(&self) -> bool {
        self.base().alpha_blend.get()
    }

    fn draws_opacity_pass(&self) -> bool {
        true
    }

    fn is_two_sided(&self) -> bool {
        false
    }

    fn applies_per_primitive(&self) -> bool {
        false
    }

    fn pass_count(&self) -> u32 {
        1
    }

    fn opacity(&self) -> f32 {
        1.0
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        None
    }

    #[doc(hidden)]
    fn load_values(&self, _reader: &MaterialReader) {}

    #[doc(hidden)]
    fn load_ambient(&self, reader: &MaterialReader) {
        self.base()
            .with_material(|material| reader.color("Ac", &mut material.ambient));
    }

    #[doc(hidden)]
    fn verify_states(&self) -> bool {
        verify_states_base(self)
    }

    fn update(&self, seconds: f32) {
        self.base().update(seconds);
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.base().apply(context);
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        self.base().unapply(context);
    }

    #[allow(clippy::too_many_arguments)]
    fn render(
        &self,
        context: &MaterialContext,
        primitive_type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        options: DrawOptions,
    ) {
        self.base().draw(
            context,
            primitive_type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            options,
        );
    }

    fn dispose(&self) {
        self.base().dispose();
    }

    #[doc(hidden)]
    fn verify_textures(&self) {
        self.base().verify_textures();
    }
}

pub fn verify_states_base<M: MaterialBase + ?Sized>(material: &M) -> bool {
    material.verify_textures();
    material.apply(None);
    let result = material.base().pipeline().borrow().verify_state();
    material.unapply(None);
    result
}

pub fn load_lighting<M: MaterialBase + ?Sized>(material: &M, reader: &MaterialReader) {
    material.load_ambient(reader);
    let base = material.base();
    base.load_diffuse(reader);
    base.with_material(|values| reader.color("Ec", &mut values.emissive));
    base.with_material(|values| reader.color("Sc", &mut values.specular));
    base.with_material(|values| reader.float("Sp", &mut values.power));
    if base.with_material(|values| reader.float("Oc", &mut values.diffuse.w)) {
        base.update_alpha_flags();
    }
}

impl dyn MaterialBase {
    pub const TEXTURE_NONE: &'static str = "(None)";

    pub const WRAP_MODE_DEFAULT: u32 = 4;

    pub const TILE_RATE_DEFAULT: f32 = 4.0;

    pub fn is<T: MaterialBase>(&self) -> bool {
        (self as &dyn Any).is::<T>()
    }

    pub fn downcast_ref<T: MaterialBase>(&self) -> Option<&T> {
        (self as &dyn Any).downcast_ref::<T>()
    }

    pub fn downcast_rc<T: MaterialBase>(self: &Rc<Self>) -> Option<Rc<T>> {
        let any: Rc<dyn Any> = self.clone();
        any.downcast::<T>().ok()
    }

    pub fn name(&self) -> String {
        self.base().name()
    }

    pub fn is_batched(&self) -> bool {
        self.base().is_batched()
    }

    pub fn bin(&self) -> MaterialBin {
        self.base().bin.get()
    }

    pub fn initialize(&self, services: &Rc<MaterialServices>) {
        self.base().initialize(services);
    }

    pub fn load(&self, directory: &UtfEntry) {
        let reader = MaterialReader::new(directory.clone());
        if self.is_batched() {
            let mut bin = MaterialBin::None.0;
            reader.uint("Bin", &mut bin);
            self.base().bin.set(MaterialBin(bin));
        }
        self.load_values(&reader);
    }

    pub fn verify(&self) {
        if self.verify_states() && self.is_batched() && self.bin() == MaterialBin::None {
            self.base().bin.set(if self.is_translucent() {
                MaterialBin::Sorted
            } else {
                MaterialBin::Immediate
            });
        }
    }

    #[allow(clippy::too_many_arguments)]
    pub fn submit(
        self: &Rc<Self>,
        context: &MaterialContext,
        primitive_type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        mut options: DrawOptions,
    ) {
        let Some(batcher) = self.base().batcher() else {
            self.apply(Some(context));
            self.render(
                context,
                primitive_type,
                start_vertex,
                vertex_count,
                start_index,
                index_count,
                options,
            );
            self.unapply(Some(context));
            return;
        };
        let mut depth = 0.0f32;
        if options.sorted {
            options = DrawOptions {
                has_depth: true,
                ..options
            };
            depth = -(context.world_to_view * context.object_to_world.translation).z;
        }
        batcher.queue_primitive(
            self,
            context,
            primitive_type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            depth,
            options,
        );
    }

    pub fn set_name(&self, name: &str) {
        self.base().set_name(name);
    }
}

pub struct MaterialFields {
    pipeline: OnceCell<RenderPipelineRef>,
    services: OnceCell<Rc<MaterialServices>>,
    pub material: Cell<Material>,
    pub textures: Vec<Rc<MaterialTexture>>,
    pub alpha_blend: Cell<bool>,
    pub alpha_test: Cell<bool>,
    name: RefCell<Option<String>>,
    bin: Cell<MaterialBin>,
    batcher: RefCell<Option<Weak<MaterialBatcher>>>,
    serial: Cell<i64>,
}

impl MaterialFields {
    pub fn new(textures: Vec<MaterialTexture>) -> MaterialFields {
        MaterialFields {
            pipeline: OnceCell::new(),
            services: OnceCell::new(),
            material: Cell::new(Material {
                ambient: Vector4::new(1.0, 1.0, 1.0, 1.0),
                diffuse: Vector4::new(1.0, 1.0, 1.0, 1.0),
                ..Material::default()
            }),
            textures: textures.into_iter().map(Rc::new).collect(),
            alpha_blend: Cell::new(false),
            alpha_test: Cell::new(false),
            name: RefCell::new(None),
            bin: Cell::new(MaterialBin::None),
            batcher: RefCell::new(None),
            serial: Cell::new(0),
        }
    }

    pub fn pipeline(&self) -> &RenderPipelineRef {
        self.pipeline
            .get()
            .unwrap_or_else(|| panic!("The material is not initialized."))
    }

    pub fn services(&self) -> &Rc<MaterialServices> {
        self.services
            .get()
            .unwrap_or_else(|| panic!("The material is not initialized."))
    }

    pub fn texture(&self, index: usize) -> &Rc<MaterialTexture> {
        &self.textures[index]
    }

    pub fn with_material<R>(&self, change: impl FnOnce(&mut Material) -> R) -> R {
        let mut material = self.material.get();
        let result = change(&mut material);
        self.material.set(material);
        result
    }

    pub fn name(&self) -> String {
        self.name.borrow().clone().unwrap_or_default()
    }

    pub fn name_or_null(&self) -> String {
        self.name
            .borrow()
            .clone()
            .unwrap_or_else(|| "(null)".to_string())
    }

    pub fn set_name(&self, name: &str) {
        *self.name.borrow_mut() = Some(MaterialLibrary::lower_name(name));
    }

    pub fn is_batched(&self) -> bool {
        self.batcher.borrow().is_some()
    }

    pub fn bin(&self) -> MaterialBin {
        self.bin.get()
    }

    pub(crate) fn batcher(&self) -> Option<Rc<MaterialBatcher>> {
        self.batcher
            .borrow()
            .as_ref()
            .and_then(|batcher| batcher.upgrade())
    }

    pub(crate) fn set_batcher(&self, batcher: &Rc<MaterialBatcher>) {
        *self.batcher.borrow_mut() = Some(Rc::downgrade(batcher));
    }

    pub(crate) fn serial(&self) -> i64 {
        self.serial.get()
    }

    pub(crate) fn set_serial(&self, value: i64) {
        self.serial.set(value);
    }

    pub fn initialize(&self, services: &Rc<MaterialServices>) {
        let _ = self.services.set(services.clone());
        let _ = self.pipeline.set(services.pipeline().clone());
    }

    pub fn load_diffuse(&self, reader: &MaterialReader) {
        let mut material = self.material.get();
        if reader.color("Dc", &mut material.diffuse) {
            material.ambient = material.diffuse;
        }
        self.material.set(material);
    }

    pub fn update(&self, _seconds: f32) {
        for texture in self.textures.iter() {
            let reference = texture.reference();
            if reference == TextureReference::none() {
                texture.set_frame_texture(PipelineTexture::none());
            } else if !texture.static_frame.get() {
                texture.set_frame(reference.current_frame());
            }
        }
    }

    pub fn apply(&self, context: Option<&MaterialContext>) {
        let material = self.material.get();
        self.pipeline().borrow_mut().set_material(&material);
        self.set_color_vertex(context, true);
    }

    pub fn unapply(&self, context: Option<&MaterialContext>) {
        self.set_color_vertex(context, false);
    }

    pub fn dispose(&self) {
        for texture in self.textures.iter() {
            self.disconnect_texture(texture);
        }
    }

    pub fn verify_textures(&self) {
        let library = self.services().textures().clone();
        for texture in self.textures.iter() {
            let old_reference = texture.reference();
            let mut found = true;
            texture.set_frame_texture(PipelineTexture::none());
            texture.set_reference(TextureReference::none());
            texture.static_frame.set(true);
            if let Some(name) = texture.name() {
                let reference = library
                    .borrow_mut()
                    .create_reference_crc(DacomCrc::compute_str(&name));
                texture.set_reference(reference.clone());
                if reference == TextureReference::none() {
                    found = name == <dyn MaterialBase>::TEXTURE_NONE;
                } else {
                    texture.static_frame.set(reference.frame_count() == 1);
                    if texture.static_frame.get() {
                        texture.set_frame(reference.frame(0));
                    }
                }
            }
            old_reference.dispose();
            if !found {
                Log::notice(&format!(
                    "texture verify failed: {}: {}",
                    self.name_or_null(),
                    texture.name().unwrap_or_default()
                ));
            }
        }
        self.update_alpha_flags();
    }

    pub fn update_alpha_flags(&self) -> bool {
        self.alpha_blend.set(self.material.get().diffuse.w < 1.0);
        self.alpha_test.set(false);
        if self.alpha_blend.get()
            || self.textures.is_empty()
            || self.textures[0].frame().texture() == PipelineTexture::none()
        {
            return self.alpha_blend.get();
        }
        let format = self.textures[0].frame().texture().format();
        self.alpha_test.set(format.alpha_bits() == 1);
        self.alpha_blend
            .set(!self.alpha_test.get() && format.has_alpha());
        self.alpha_blend.get()
    }

    pub fn disconnect_texture(&self, texture: &MaterialTexture) {
        texture.reference().dispose();
        texture.set_reference(TextureReference::none());
    }

    pub fn set_stage_texture(&self, stage: u32, texture: &MaterialTexture) {
        let frame_texture = texture.frame().texture();
        let mut pipeline = self.pipeline().borrow_mut();
        pipeline.set_texture(stage, &frame_texture);
        let wrap_mode = texture.wrap_mode.get();
        let set = if wrap_mode >= <dyn MaterialBase>::WRAP_MODE_DEFAULT {
            wrap_mode - <dyn MaterialBase>::WRAP_MODE_DEFAULT
        } else {
            0
        };
        pipeline.stage(stage).texture_coordinate_index = set;
        pipeline.stage(stage).address_u = texture.address_u.get();
        pipeline.stage(stage).address_v = texture.address_v.get();
    }

    pub fn set_stage_tile_rate(&self, stage: u32, tile_rate: f32) {
        let mut pipeline = self.pipeline().borrow_mut();
        pipeline.stage(stage).texture_transform_flags = TextureTransformFlags::Count2;
        pipeline.set_texture_transform(
            stage,
            Matrix4x4 {
                m11: tile_rate,
                m22: tile_rate,
                ..Matrix4x4::ZERO
            },
        );
    }

    pub fn reset_detail_stage(&self) {
        let mut pipeline = self.pipeline().borrow_mut();
        MaterialStates::disable(pipeline.stage(1));
        pipeline.stage(0).texture_transform_flags = TextureTransformFlags::Disable;
        pipeline.stage(1).texture_transform_flags = TextureTransformFlags::Disable;
        pipeline.stage(1).texture_coordinate_index = 1;
    }

    pub fn set_color_vertex(&self, context: Option<&MaterialContext>, enable: bool) {
        if let Some(vertices) = context.and_then(|context| context.vertices.as_ref())
            && !vertices.colors.data.is_empty()
        {
            self.pipeline().borrow_mut().states().color_vertex = enable;
        }
    }

    #[allow(clippy::too_many_arguments)]
    pub fn draw(
        &self,
        context: &MaterialContext,
        r#type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        options: DrawOptions,
    ) -> bool {
        if options.prebound
            && let (Some(vertex_buffer), Some(index_buffer)) =
                (&context.vertex_buffer, &context.index_buffer)
            && self.pipeline().borrow_mut().draw_buffers(
                r#type,
                &vertex_buffer.handle,
                &index_buffer.handle,
                vertex_buffer.base_vertex,
                (start_index as u32).wrapping_add(index_buffer.base_index),
                index_count as u32,
            )
        {
            return true;
        }

        let indices = Self::indices_of(context, start_index, index_count);
        let mut result = false;
        if let Some(buffer) = &context.vertex_buffer {
            result = self.pipeline().borrow_mut().draw_indexed_vertex_buffer(
                r#type,
                &buffer.handle,
                (start_vertex as u32).wrapping_add(buffer.base_vertex),
                vertex_count as u32,
                indices,
                indices.len() as u32,
            );
        }
        let Some(vertices) = context.vertices.as_ref() else {
            return result;
        };
        if result || vertex_count == 0 || index_count == 0 {
            return result;
        }

        pipeline_extensions::pack_vertices(vertices, start_vertex, vertex_count, |packed| {
            self.pipeline().borrow_mut().draw_indexed::<u8>(
                r#type,
                vertices.format,
                packed,
                vertex_count as u32,
                indices,
                indices.len() as u32,
            );
        });
        true
    }

    #[allow(clippy::too_many_arguments)]
    pub fn draw_two_sided(
        &self,
        context: &MaterialContext,
        r#type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        options: DrawOptions,
    ) -> bool {
        let result = self.draw(
            context,
            r#type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            options,
        );
        if !result || context.vertices.is_none() {
            return result;
        }
        self.draw_back_faces(
            context,
            r#type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
        )
    }

    #[allow(clippy::too_many_arguments)]
    pub fn draw_alpha_tested(
        &self,
        context: &MaterialContext,
        r#type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        options: DrawOptions,
    ) -> bool {
        let test = self.alpha_test.get() && !options.no_alpha_test;
        let saved = *self.pipeline().borrow_mut().states();
        if test {
            let mut pipeline = self.pipeline().borrow_mut();
            let states = pipeline.states();
            states.alpha_reference = 128;
            states.alpha_function = CompareFunction::Greater;
            states.alpha_test_enable = true;
        }
        let result = self.draw(
            context,
            r#type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            options,
        );
        if test {
            let mut pipeline = self.pipeline().borrow_mut();
            let states = pipeline.states();
            states.alpha_reference = saved.alpha_reference;
            states.alpha_function = saved.alpha_function;
            states.alpha_test_enable = saved.alpha_test_enable;
        }
        result
    }

    pub fn draw_back_faces(
        &self,
        context: &MaterialContext,
        r#type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
    ) -> bool {
        let vertices = context.required_vertices();
        pipeline_extensions::pack_vertices(vertices, start_vertex, vertex_count, |copied| {
            if (vertices.format & VertexFormat::Normal) != VertexFormat::None {
                let vertex_size = MaterialVertexFormat::size_of(vertices.format);
                let position_size = vertex_size
                    - MaterialVertexFormat::size_of(
                        vertices.format & !VertexFormat::PositionKindMask,
                    );
                let normals = &vertices.normals;
                let source = normals.data.span();
                let source_indices = &normals.indices;
                let indexed = vertices.is_indexed;
                let source_size = MaterialVertexFormat::size_of(vertices.format);
                for vertex in 0..vertex_count {
                    let source_offset: i64 = if indexed {
                        if start_vertex + vertex >= source_indices.len() as i32 {
                            continue;
                        }
                        normals.stride as i64
                            * source_indices[(start_vertex + vertex) as usize] as i64
                    } else {
                        (start_vertex + vertex) as i64 * source_size as i64
                    };
                    let copy_offset = vertex * vertex_size + position_size;
                    if source_offset + 12 > source.len() as i64
                        || copy_offset + 12 > copied.len() as i32
                    {
                        continue;
                    }
                    for component in 0..3 {
                        let at = source_offset as usize + component * 4;
                        let value =
                            f32::from_le_bytes(source[at..at + 4].try_into().expect("four bytes"));
                        let to = copy_offset as usize + component * 4;
                        copied[to..to + 4].copy_from_slice(&(-value).to_le_bytes());
                    }
                }
            }

            let cull_mode = self.pipeline().borrow_mut().states().cull_mode;
            self.pipeline().borrow_mut().states().cull_mode = match cull_mode {
                CullMode::Clockwise => CullMode::CounterClockwise,
                CullMode::CounterClockwise => CullMode::Clockwise,
                _ => cull_mode,
            };
            let indices = Self::indices_of(context, start_index, index_count);
            let mut pipeline = self.pipeline().borrow_mut();
            pipeline.draw_indexed::<u8>(
                r#type,
                vertices.format,
                copied,
                vertex_count as u32,
                indices,
                indices.len() as u32,
            );
            pipeline.states().cull_mode = cull_mode;
        });
        true
    }

    pub fn indices_of(context: &MaterialContext, start_index: i32, index_count: i32) -> &[u16] {
        let indices = context.indices.span();
        if start_index >= 0
            && index_count >= 0
            && (start_index + index_count) as usize <= indices.len()
        {
            &indices[start_index as usize..(start_index + index_count) as usize]
        } else {
            &[]
        }
    }
}
