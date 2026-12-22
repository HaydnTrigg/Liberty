use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::PrimitiveMode;
use crate::common::Required;
use crate::common::Rgba;
use bytemuck::Pod;
use bytemuck::Zeroable;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_graphics::BlendFactor;
use liberty_graphics::CompareFunction;
use liberty_graphics::CullMode;
use liberty_graphics::PipelineTexture;
use liberty_graphics::numerics::Matrix4x4;
use liberty_platform::FloatConversion;
use liberty_platform::FogMode;
use liberty_platform::Log;
use liberty_platform::PrimitiveType;
use liberty_platform::VertexFormat;
use liberty_rendering::PipelineExtensions;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static OPEN_GL_LAST_OVERFLOW_WARNING_TIME: Cell<f32> = Cell::new(Default::default());
    static OPEN_GL_STATE: Rc<OpenGlLayerState> = OpenGl::initial_state();
    static OPEN_GL_SAVED_PROJECTION: Cell<Matrix4x4> = Cell::new(Default::default());
    static OPEN_GL_CACHE_PROJECTION: Cell<bool> = const { Cell::new(true) };
    static OPEN_GL_VIEWPORT_X: Cell<i32> = Cell::new(Default::default());
    static OPEN_GL_VIEWPORT_Y: Cell<i32> = Cell::new(Default::default());
    static OPEN_GL_VIEWPORT_WIDTH: Cell<i32> = Cell::new(Default::default());
    static OPEN_GL_VIEWPORT_HEIGHT: Cell<i32> = Cell::new(Default::default());
}

pub struct OpenGl;

impl OpenGl {
    pub fn last_overflow_warning_time() -> f32 {
        OPEN_GL_LAST_OVERFLOW_WARNING_TIME.with(Cell::get)
    }
    pub fn set_last_overflow_warning_time(value: f32) {
        OPEN_GL_LAST_OVERFLOW_WARNING_TIME.with(|cell| cell.set(value));
    }
    pub const VERTEX_LAYOUT: VertexFormat = VertexFormat(322);
    pub const VERTEX_CAPACITY: u32 = 12288;
    pub const LOCAL_INDEX_COUNT: i32 = 4096;
    pub const MAX_QUAD_INDICES: i32 = 2730;
    fn initial_state() -> Rc<OpenGlLayerState> {
        OpenGlLayerState::new()
    }
    pub fn state() -> Rc<OpenGlLayerState> {
        OPEN_GL_STATE.with(Clone::clone)
    }
    pub fn saved_projection() -> Matrix4x4 {
        OPEN_GL_SAVED_PROJECTION.with(Cell::get)
    }
    pub fn set_saved_projection(value: Matrix4x4) {
        OPEN_GL_SAVED_PROJECTION.with(|cell| cell.set(value));
    }
    pub fn static_cache_projection() -> bool {
        OPEN_GL_CACHE_PROJECTION.with(Cell::get)
    }
    pub fn set_static_cache_projection(value: bool) {
        OPEN_GL_CACHE_PROJECTION.with(|cell| cell.set(value));
    }
    pub fn viewport_x() -> i32 {
        OPEN_GL_VIEWPORT_X.with(Cell::get)
    }
    pub fn set_viewport_x(value: i32) {
        OPEN_GL_VIEWPORT_X.with(|cell| cell.set(value));
    }
    pub fn viewport_y() -> i32 {
        OPEN_GL_VIEWPORT_Y.with(Cell::get)
    }
    pub fn set_viewport_y(value: i32) {
        OPEN_GL_VIEWPORT_Y.with(|cell| cell.set(value));
    }
    pub fn viewport_width() -> i32 {
        OPEN_GL_VIEWPORT_WIDTH.with(Cell::get)
    }
    pub fn set_viewport_width(value: i32) {
        OPEN_GL_VIEWPORT_WIDTH.with(|cell| cell.set(value));
    }
    pub fn viewport_height() -> i32 {
        OPEN_GL_VIEWPORT_HEIGHT.with(Cell::get)
    }
    pub fn set_viewport_height(value: i32) {
        OPEN_GL_VIEWPORT_HEIGHT.with(|cell| cell.set(value));
    }
    pub fn init() {
        OpenGl::state().reset();
    }
    pub fn frame_reset() {
        OpenGl::set_static_cache_projection(!ClientConfig::is_option_on(ConfigOption::LikePetal));
    }
    pub fn clear_color(r: f32, g: f32, b: f32, a: f32) {
        let color = ((u32::from(OpenGl::color_component(a)) & 0xff) << 24)
            | ((u32::from(OpenGl::color_component(r)) & 0xff) << 16)
            | ((u32::from(OpenGl::color_component(g)) & 0xff) << 8)
            | (u32::from(OpenGl::color_component(b)) & 0xff);
        RenderHost::pipeline().borrow_mut().set_clear_color(color);
    }
    pub fn clear(color: bool, depth: bool) {
        let pipeline = RenderHost::pipeline();
        pipeline.borrow_mut().set_depth_range(0.0, 1.0);
        pipeline.borrow_mut().clear(color, depth, None);
    }
    pub fn set_viewport(left: i32, bottom: i32, width: i32, height: i32) {
        OpenGl::set_viewport_x(left);
        OpenGl::set_viewport_y(bottom);
        OpenGl::set_viewport_width(width);
        OpenGl::set_viewport_height(height);
        RenderHost::pipeline().borrow_mut().set_viewport(
            left,
            DisplayManager::screen_height() - bottom - height,
            width,
            height,
        );
    }
    pub fn begin(mode: PrimitiveMode) {
        let state = OpenGl::state();
        state.mode.set(Some(mode));
        state.index_count.set(0);
        if !state.uses_caller_indices.get() {
            state.vertex_count.set(0);
        }
    }
    pub fn end() {
        let state = OpenGl::state();
        let pipeline = RenderHost::pipeline();
        pipeline.borrow_mut().states().clipping = true;
        OpenGl::apply_texture();

        if state.vertex_count.get() > 0 {
            MaterialStates::vertex_color(pipeline.borrow_mut().states());

            let mut indices = vec![0u16; OpenGl::LOCAL_INDEX_COUNT as usize];
            let lighting = pipeline.borrow_mut().states().lighting;
            pipeline.borrow_mut().states().lighting = state.lighting.get();
            pipeline
                .borrow_mut()
                .set_model_view_transform(&state.model_view.get());

            let vertices = state.vertices.borrow();
            let vertex_count = state.vertex_count.get();
            let mut pipeline_mut = pipeline.borrow_mut();
            match state.mode.get() {
                Some(PrimitiveMode::Points) => pipeline_mut.draw::<OpenGlVertex>(
                    PrimitiveType::PointList,
                    OpenGl::VERTEX_LAYOUT,
                    &vertices,
                    vertex_count,
                ),
                Some(PrimitiveMode::Lines) => {
                    if state.uses_caller_indices.get() {
                        pipeline_mut.draw_indexed::<OpenGlVertex>(
                            PrimitiveType::LineList,
                            OpenGl::VERTEX_LAYOUT,
                            &vertices,
                            vertex_count,
                            &state.indices.borrow(),
                            state.index_count.get(),
                        );
                    } else {
                        pipeline_mut.draw::<OpenGlVertex>(
                            PrimitiveType::LineList,
                            OpenGl::VERTEX_LAYOUT,
                            &vertices,
                            vertex_count,
                        );
                    }
                }
                Some(PrimitiveMode::LineStrip) => pipeline_mut.draw::<OpenGlVertex>(
                    PrimitiveType::LineStrip,
                    OpenGl::VERTEX_LAYOUT,
                    &vertices,
                    vertex_count,
                ),
                Some(PrimitiveMode::LineLoop) => {
                    pipeline_mut.draw::<OpenGlVertex>(
                        PrimitiveType::LineStrip,
                        OpenGl::VERTEX_LAYOUT,
                        &vertices,
                        vertex_count,
                    );
                    indices[0] = (vertex_count - 1) as u16;
                    indices[1] = 0;
                    pipeline_mut.draw_indexed::<OpenGlVertex>(
                        PrimitiveType::LineList,
                        OpenGl::VERTEX_LAYOUT,
                        &vertices,
                        vertex_count,
                        &indices,
                        2,
                    );
                }
                Some(PrimitiveMode::Triangles) => {
                    if state.uses_caller_indices.get() {
                        pipeline_mut.draw_indexed::<OpenGlVertex>(
                            PrimitiveType::TriangleList,
                            OpenGl::VERTEX_LAYOUT,
                            &vertices,
                            vertex_count,
                            &state.indices.borrow(),
                            state.index_count.get(),
                        );
                    } else {
                        pipeline_mut.draw::<OpenGlVertex>(
                            PrimitiveType::TriangleList,
                            OpenGl::VERTEX_LAYOUT,
                            &vertices,
                            vertex_count,
                        );
                    }
                }
                Some(PrimitiveMode::TriangleStrip) => pipeline_mut.draw::<OpenGlVertex>(
                    PrimitiveType::TriangleStrip,
                    OpenGl::VERTEX_LAYOUT,
                    &vertices,
                    vertex_count,
                ),
                Some(PrimitiveMode::Quads) => {
                    let mut count = state.index_count.get() as i32;
                    if count >= OpenGl::MAX_QUAD_INDICES {
                        count = OpenGl::MAX_QUAD_INDICES;
                    }

                    let source = state.indices.borrow();
                    let mut triangle_index_count = 0usize;
                    let mut quad_index = 0usize;
                    while quad_index as i32 + 3 < count {
                        indices[triangle_index_count] = source[quad_index];
                        indices[triangle_index_count + 1] = source[quad_index + 1];
                        indices[triangle_index_count + 2] = source[quad_index + 2];
                        indices[triangle_index_count + 3] = source[quad_index];
                        indices[triangle_index_count + 4] = source[quad_index + 2];
                        indices[triangle_index_count + 5] = source[quad_index + 3];
                        quad_index += 4;
                        triangle_index_count += 6;
                    }

                    pipeline_mut.draw_indexed::<OpenGlVertex>(
                        PrimitiveType::TriangleList,
                        OpenGl::VERTEX_LAYOUT,
                        &vertices,
                        vertex_count,
                        &indices,
                        triangle_index_count as u32,
                    );
                }
                Some(PrimitiveMode::TriangleFan) | Some(PrimitiveMode::Polygon) => pipeline_mut
                    .draw::<OpenGlVertex>(
                    PrimitiveType::TriangleFan,
                    OpenGl::VERTEX_LAYOUT,
                    &vertices,
                    vertex_count,
                ),
                mode => {
                    let name = match mode {
                        Some(mode) => format!("{mode:?}"),
                        None => "none".to_string(),
                    };
                    Log::warning(&format!("GL: End with an invalid vertex mode ({name})"));
                }
            }

            pipeline_mut.states().color_vertex = false;
            pipeline_mut.states().lighting = lighting;
        }

        state.mode.set(None);
        state.vertex_count.set(0);
        state.index_count.set(0);
        state.uses_caller_indices.set(false);
        state.texture_enabled.set(false);
        *state.texture.borrow_mut() = PipelineTexture::none();
        pipeline
            .borrow_mut()
            .set_texture(0, &PipelineTexture::none());
    }
    pub fn color3ub(r: u8, g: u8, b: u8) {
        OpenGl::state().color.set(
            (0xffu32 << 24)
                | ((u32::from(r) & 0xff) << 16)
                | ((u32::from(g) & 0xff) << 8)
                | (u32::from(b) & 0xff),
        );
    }
    pub fn color3ubv(rgb: &[u8]) {
        OpenGl::state().color.set(
            (0xffu32 << 24)
                | ((u32::from(rgb[0]) & 0xff) << 16)
                | ((u32::from(rgb[1]) & 0xff) << 8)
                | (u32::from(rgb[2]) & 0xff),
        );
    }
    pub fn color3f(r: f32, g: f32, b: f32) {
        let blue_byte = OpenGl::color_component(b);
        let green_byte = OpenGl::color_component(g);
        let red_byte = OpenGl::color_component(r);
        OpenGl::color3ub(red_byte, green_byte, blue_byte);
    }
    pub fn color4ub(r: u8, g: u8, b: u8, a: u8) {
        OpenGl::state().color.set(
            ((u32::from(a) & 0xff) << 24)
                | ((u32::from(r) & 0xff) << 16)
                | ((u32::from(g) & 0xff) << 8)
                | (u32::from(b) & 0xff),
        );
    }
    pub fn color4ubv(rgba: &[u8]) {
        OpenGl::state().color.set(
            ((u32::from(rgba[3]) & 0xff) << 24)
                | ((u32::from(rgba[0]) & 0xff) << 16)
                | ((u32::from(rgba[1]) & 0xff) << 8)
                | (u32::from(rgba[2]) & 0xff),
        );
    }
    pub fn color4f(r: f32, g: f32, b: f32, a: f32) {
        let alpha_byte = OpenGl::color_component(a);
        let blue_byte = OpenGl::color_component(b);
        let green_byte = OpenGl::color_component(g);
        let red_byte = OpenGl::color_component(r);
        OpenGl::color4ub(red_byte, green_byte, blue_byte, alpha_byte);
    }
    pub fn tex_coord2f(u: f32, v: f32) {
        let state = OpenGl::state();
        state.u.set(u);
        state.v.set(v);
    }
    pub fn vertex3f(x: f32, y: f32, z: f32) {
        let state = OpenGl::state();
        if state.index_count.get() < state.max_indices.get()
            && state.vertex_count.get() < state.max_vertices.get()
        {
            let index = state.index_count.get();
            state.index_count.set(index + 1);
            state.indices.borrow_mut()[index as usize] = state.vertex_count.get() as u16;
            let vertex_index = state.vertex_count.get();
            state.vertex_count.set(vertex_index + 1);
            let mut vertices = state.vertices.borrow_mut();
            let vertex = &mut vertices[vertex_index as usize];
            vertex.x = x;
            vertex.y = y;
            vertex.z = z;
            vertex.color = state.color.get();
            vertex.u = state.u.get();
            vertex.v = state.v.get();
            return;
        }

        let now = FrameTiming::total_time() as f32;
        if now - OpenGl::last_overflow_warning_time() > 1.0 {
            OpenGl::set_last_overflow_warning_time(now);
            Log::warning("GL: Vertex3f overflow");
        }
    }
    pub fn vertex3fv(point: Vector) {
        OpenGl::vertex3f(point.x, point.y, point.z);
    }
    pub fn enable(capability: GlCapability) {
        let state = OpenGl::state();
        match capability {
            GlCapability::CullFace => {
                RenderHost::pipeline().borrow_mut().states().cull_mode = CullMode::Clockwise
            }
            GlCapability::Lighting => state.lighting.set(true),
            GlCapability::DepthTest => {
                state.depth_test.set(true);
                OpenGl::apply_depth();
            }
            GlCapability::Blend => {
                state.blend_enable.set(true);
                RenderHost::pipeline()
                    .borrow_mut()
                    .states()
                    .alpha_blend_enable = true;
            }
            GlCapability::Texture2D => state.texture_enabled.set(true),
            _ => Log::warning("GL: Enable - invalid"),
        }
    }
    pub fn disable(capability: GlCapability) {
        let state = OpenGl::state();
        match capability {
            GlCapability::CullFace => {
                RenderHost::pipeline().borrow_mut().states().cull_mode = CullMode::None
            }
            GlCapability::Lighting => state.lighting.set(false),
            GlCapability::Fog => {
                let pipeline = RenderHost::pipeline();
                let mut pipeline = pipeline.borrow_mut();
                let states = pipeline.states();
                states.fog_enable = false;
                states.fog_table_mode = FogMode::None;
                states.fog_vertex_mode = FogMode::None;
                states.fog_color = 0;
                states.fog_start = 0.0;
                states.fog_end = 0.0;
                states.fog_density = 0.0;
            }
            GlCapability::DepthTest => {
                state.depth_test.set(false);
                OpenGl::apply_depth();
            }
            GlCapability::Blend => {
                state.blend_enable.set(false);
                RenderHost::pipeline()
                    .borrow_mut()
                    .states()
                    .alpha_blend_enable = false;
            }
            GlCapability::Texture2D => {
                state.texture_enabled.set(false);
                RenderHost::pipeline()
                    .borrow_mut()
                    .set_texture(0, &PipelineTexture::none());
            }
        }
    }
    pub fn bind_texture(texture: PipelineTexture) {
        let state = OpenGl::state();
        *state.texture.borrow_mut() = texture;
        state.texture_enabled.set(true);
    }
    pub fn blend_function(source: BlendFactor, destination: BlendFactor) {
        let state = OpenGl::state();
        state.source_blend.set(source);
        state.destination_blend.set(destination);
        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        let states = pipeline.states();
        states.source_blend = state.source_blend.get();
        states.destination_blend = state.destination_blend.get();
        states.alpha_blend_enable = state.blend_enable.get();
    }
    pub fn depth_function(function: CompareFunction) {
        OpenGl::state().depth_function.set(function);
        OpenGl::apply_depth();
    }
    pub fn depth_mask(write: bool) {
        OpenGl::state().depth_write.set(write);
        OpenGl::apply_depth();
    }
    pub fn ortho(left: f32, right: f32, bottom: f32, top: f32, near_plane: f32, far_plane: f32) {
        let identity = Transform::identity();
        OpenGl::state().model_view.set(identity);

        RenderHost::pipeline()
            .borrow_mut()
            .set_object_transform(&identity, &identity, true, None);

        if OpenGl::static_cache_projection() {
            let parameters = [left, right, bottom, top, near_plane, far_plane];
            if !OpenGl::cache_projection(OpenGlProjectionType::Ortho, &parameters, 6) {
                return;
            }
        }

        RenderHost::pipeline()
            .borrow_mut()
            .set_orthographic(left, right, bottom, top, near_plane, far_plane);
    }
    pub fn get_viewport(viewport: &mut [i32]) {
        viewport[0] = OpenGl::viewport_x();
        viewport[1] = OpenGl::viewport_y();
        viewport[2] = OpenGl::viewport_width();
        viewport[3] = OpenGl::viewport_height();
    }
    pub fn set_fog(color: &[f32], start: f32, end: f32) {
        let red = OpenGl::color_component(color[0]);
        let green = OpenGl::color_component(color[1]);
        let blue = OpenGl::color_component(color[2]);

        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        let fog_w = pipeline.abilities().fog_w();
        let states = pipeline.states();
        if !fog_w {
            states.fog_table_mode = FogMode::None;
            states.fog_vertex_mode = FogMode::Linear;
        } else {
            states.fog_table_mode = FogMode::Linear;
            states.fog_vertex_mode = FogMode::None;
            states.range_fog_enable = false;
        }

        states.fog_color = (0xffu32 << 24)
            | ((u32::from(red) & 0xff) << 16)
            | ((u32::from(green) & 0xff) << 8)
            | (u32::from(blue) & 0xff);
        states.fog_start = start;
        states.fog_end = end;
        states.fog_enable = true;
    }
    pub fn ortho_screen() {
        let (left, width, height) = (
            OpenGl::viewport_x(),
            OpenGl::viewport_width(),
            OpenGl::viewport_height(),
        );
        let top = DisplayManager::screen_height() - OpenGl::viewport_y() - height;
        OpenGl::ortho(
            left as f32,
            (left + width) as f32,
            (top + height) as f32,
            top as f32,
            -1.0,
            1.0,
        );
    }
    pub fn set_viewport_to_camera(camera: Option<&Rc<dyn IRenderCamera>>) {
        let (left, top, width, height);
        if let Some(camera) = camera {
            let pane = camera.pane();
            left = pane.left;
            top = pane.top;
            width = pane.right - pane.left + 1;
            height = pane.bottom - pane.top + 1;
        } else {
            let pane = DisplayManager::window_pane();
            left = pane.left;
            top = pane.top;
            width = pane.right - pane.left + 1;
            height = pane.bottom - pane.top + 1;
        }

        OpenGl::set_viewport(
            left,
            DisplayManager::screen_height() - top - height,
            width,
            height,
        );
    }
    pub fn world_transform(camera: Option<&Rc<dyn IRenderCamera>>, world: Transform) {
        let state = OpenGl::state();
        if let Some(camera) = camera {
            state.model_view.set(camera.inverse_transform() * world);
        } else {
            state.model_view.set(world);
        }

        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        if pipeline.view_space_lights() {
            pipeline.set_model_view_transform(&state.model_view.get());
        } else {
            if let Some(camera) = camera {
                pipeline.set_view_transform(&camera.inverse_transform());
            } else {
                pipeline.set_view_transform(&Transform::identity());
            }

            pipeline.set_world_transform(&world);
        }
    }
    pub fn begin_flat_draw(transform: Transform) {
        OpenGl::world_transform(None, transform);
        MaterialStates::flat_blend(RenderHost::pipeline().borrow_mut().states());
    }
    pub fn ortho_camera(camera: Option<&Rc<dyn IRenderCamera>>) {
        let pane = Required::require(camera).pane();
        OpenGl::ortho(
            0.0,
            (pane.right - pane.left + 1) as f32,
            (pane.bottom - pane.top + 1) as f32,
            0.0,
            -1.0,
            1.0,
        );
    }
    pub fn perspective(fov_y: f32, aspect: f32, near_plane: f32, far_plane: f32) {
        if OpenGl::static_cache_projection() {
            let parameters = [fov_y, aspect, near_plane, far_plane];
            if !OpenGl::cache_projection(OpenGlProjectionType::Perspective, &parameters, 4) {
                return;
            }
        }

        RenderHost::pipeline()
            .borrow_mut()
            .set_perspective(fov_y, aspect, near_plane, far_plane);
    }
    pub fn perspective_camera(camera: Option<&Rc<dyn IRenderCamera>>) {
        let drawn = Required::require(camera);
        OpenGl::perspective(drawn.fov_y(), drawn.aspect(), drawn.z_near(), drawn.z_far());
    }
    pub fn set_camera(camera: Option<&Rc<dyn IRenderCamera>>) {
        OpenGl::perspective_camera(camera);
        OpenGl::world_transform(None, Required::require(camera).inverse_transform());
    }
    pub fn push_projection() {
        if OpenGl::static_cache_projection() {
            let state = OpenGl::state();
            state.saved_projection.set(state.cached_projection.get());
            let cached = state.cached_projection_parameters.borrow();
            let mut saved = state.saved_projection_parameters.borrow_mut();
            let length = saved.len();
            saved.copy_from_slice(&cached[..length]);
        } else {
            OpenGl::set_saved_projection(RenderHost::pipeline().borrow().projection());
        }
    }
    pub fn pop_projection() {
        if OpenGl::static_cache_projection() {
            let state = OpenGl::state();
            let saved = state.saved_projection_parameters.borrow().clone();
            if state.saved_projection.get() == OpenGlProjectionType::Perspective {
                OpenGl::perspective(saved[0], saved[1], saved[2], saved[3]);
            } else if state.saved_projection.get() == OpenGlProjectionType::Ortho {
                OpenGl::ortho(saved[0], saved[1], saved[2], saved[3], saved[4], saved[5]);
            }

            state.saved_projection.set(OpenGlProjectionType::None);
        } else {
            RenderHost::pipeline()
                .borrow_mut()
                .set_projection(OpenGl::saved_projection());
        }
    }
    pub fn color_component(component: f32) -> u8 {
        Rgba::clamp_byte(FloatConversion::float_to_int(component * 255.0))
    }
    pub fn float_bits(number: f32) -> u32 {
        number.to_bits()
    }
    pub fn apply_texture() {
        let state = OpenGl::state();
        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        if state.texture_enabled.get() {
            let texture = state.texture.borrow().clone();
            if texture.is_live() {
                pipeline.set_texture(0, &texture);
                pipeline.stage(0).texture_coordinate_index = 0;
                MaterialStates::modulate(pipeline.stage(0));
                MaterialStates::disable(pipeline.stage(1));
            } else {
                pipeline.set_texture(0, &PipelineTexture::none());
                MaterialStates::disable(pipeline.stage(0));
                *state.texture.borrow_mut() = PipelineTexture::none();
            }
        } else {
            pipeline.set_texture(0, &PipelineTexture::none());
            MaterialStates::disable(pipeline.stage(0));
        }
    }
    pub fn apply_depth() {
        let state = OpenGl::state();
        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        let states = pipeline.states();
        states.z_function = state.depth_function.get();
        states.z_enable = state.depth_test.get();
        states.z_write_enable = state.depth_write.get();
    }
    pub fn cache_projection(r#type: OpenGlProjectionType, parameters: &[f32], count: i32) -> bool {
        let state = OpenGl::state();
        let mut changed = state.cached_projection.get() != r#type;
        let mut cached = state.cached_projection_parameters.borrow_mut();
        for parameter_index in 0..count as usize {
            changed = changed || cached[parameter_index] != parameters[parameter_index];
            cached[parameter_index] = parameters[parameter_index];
        }

        if !changed {
            return false;
        }

        state.cached_projection.set(r#type);
        true
    }
}

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct OpenGlVertex {
    pub x: f32,
    pub y: f32,
    pub z: f32,
    pub color: u32,
    pub u: f32,
    pub v: f32,
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum OpenGlProjectionType {
    #[default]
    None = 0,
    Perspective = 1,
    Ortho = 2,
}

pub struct OpenGlLayerState {
    pub this: Weak<Self>,
    pub mode: Cell<Option<PrimitiveMode>>,
    pub color: Cell<u32>,
    pub u: Cell<f32>,
    pub v: Cell<f32>,
    pub max_vertices: Cell<u32>,
    pub vertex_count: Cell<u32>,
    pub uses_caller_indices: Cell<bool>,
    pub max_indices: Cell<u32>,
    pub index_count: Cell<u32>,
    pub vertices: RefCell<Vec<OpenGlVertex>>,
    pub indices: RefCell<Vec<u16>>,
    pub blend_enable: Cell<bool>,
    pub source_blend: Cell<BlendFactor>,
    pub destination_blend: Cell<BlendFactor>,
    pub depth_test: Cell<bool>,
    pub depth_write: Cell<bool>,
    pub depth_function: Cell<CompareFunction>,
    pub texture_enabled: Cell<bool>,
    pub texture: RefCell<PipelineTexture>,
    pub lighting: Cell<bool>,
    pub model_view: Cell<Transform>,
    pub cached_projection: Cell<OpenGlProjectionType>,
    pub cached_projection_parameters: RefCell<Vec<f32>>,
    pub saved_projection: Cell<OpenGlProjectionType>,
    pub saved_projection_parameters: RefCell<Vec<f32>>,
}

impl OpenGlLayerState {
    pub fn new() -> Rc<Self> {
        let state = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            mode: Cell::new(None),
            color: Cell::new(0),
            u: Cell::new(0.0),
            v: Cell::new(0.0),
            max_vertices: Cell::new(0),
            vertex_count: Cell::new(0),
            uses_caller_indices: Cell::new(false),
            max_indices: Cell::new(0),
            index_count: Cell::new(0),
            vertices: RefCell::new(vec![OpenGlVertex::default(); 12288]),
            indices: RefCell::new(vec![0; 12288]),
            blend_enable: Cell::new(false),
            source_blend: Cell::new(Default::default()),
            destination_blend: Cell::new(Default::default()),
            depth_test: Cell::new(false),
            depth_write: Cell::new(false),
            depth_function: Cell::new(Default::default()),
            texture_enabled: Cell::new(false),
            texture: RefCell::new(PipelineTexture::none()),
            lighting: Cell::new(false),
            model_view: Cell::new(Transform::identity()),
            cached_projection: Cell::new(OpenGlProjectionType::None),
            cached_projection_parameters: RefCell::new(vec![0.0; 6]),
            saved_projection: Cell::new(OpenGlProjectionType::None),
            saved_projection_parameters: RefCell::new(vec![0.0; 6]),
        });
        state.reset();
        state
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reset(&self) {
        self.mode.set(None);
        self.max_vertices.set(OpenGl::VERTEX_CAPACITY);
        self.vertex_count.set(0);
        self.uses_caller_indices.set(false);
        self.max_indices.set(OpenGl::VERTEX_CAPACITY);
        self.index_count.set(0);
        self.model_view.set(Transform::identity());
        self.source_blend.set(BlendFactor::One);
        self.destination_blend.set(BlendFactor::One);
        self.blend_enable.set(false);
        self.depth_test.set(true);
        self.depth_write.set(true);
        self.depth_function.set(CompareFunction::LessEqual);
        self.texture_enabled.set(false);
        *self.texture.borrow_mut() = PipelineTexture::none();
        self.lighting.set(false);
        self.cached_projection.set(OpenGlProjectionType::None);
        self.saved_projection.set(OpenGlProjectionType::None);
    }
}
