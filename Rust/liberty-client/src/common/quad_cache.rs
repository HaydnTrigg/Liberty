use crate::common::DisplayManager;
use crate::common::OpenGl;
use crate::common::Quad;
use crate::common::QuadBlend;
use crate::common::QuadGroup;
use crate::common::QuadImage;
use crate::common::QuadRect;
use crate::common::Required;
use crate::images::BigImageRectangle;
use crate::images::BigImageUv;
use bytemuck::Pod;
use bytemuck::Zeroable;
use indexmap::IndexMap;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::mathematics::Vector;
use liberty_graphics::BlendFactor;
use liberty_graphics::CompareFunction;
use liberty_graphics::CullMode;
use liberty_graphics::PipelineTexture;
use liberty_graphics::RenderPipelineRef;
use liberty_graphics::ScopedState;
use liberty_graphics::TextureAddress;
use liberty_graphics::TextureFilter;
use liberty_graphics::TextureTransformFlags;
use liberty_platform::FloatConversion;
use liberty_platform::PrimitiveType;
use liberty_platform::VertexFormat;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use std::cell::Cell;
use std::cell::RefCell;
use std::cell::RefMut;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static QUAD_CACHE_LISTS: RefCell<IndexMap<QuadGroup, Rc<QuadCacheBatchList>>> = RefCell::new(Default::default());
    static QUAD_CACHE_CURRENT_GROUP: Cell<QuadGroup> = Cell::new(QuadGroup::new(0));
    static QUAD_CACHE_CURRENT_LIST: RefCell<Option<Rc<QuadCacheBatchList>>> = RefCell::new(Default::default());
    static QUAD_CACHE_NO_GROUP: Cell<QuadGroup> = Cell::new(QuadGroup::new(0));
    static QUAD_CACHE_CURRENT_GROUP_KEY: Cell<QuadGroup> = Cell::new(QuadGroup::new(0xFFFFFFFF));
    static QUAD_CACHE_DEFAULT_IMAGE: Rc<QuadImage> = QuadCache::initial_default_image();
    static QUAD_CACHE_BATCH_QUAD_INDICES: RefCell<Vec<u16>> = RefCell::new(Default::default());
}

pub struct QuadCache;

impl QuadCache {
    pub const VERTEX_FORMAT: VertexFormat = VertexFormat(452);
    pub fn with_lists<R>(
        f: impl FnOnce(&RefCell<IndexMap<QuadGroup, Rc<QuadCacheBatchList>>>) -> R,
    ) -> R {
        QUAD_CACHE_LISTS.with(f)
    }
    pub fn current_group() -> QuadGroup {
        QUAD_CACHE_CURRENT_GROUP.with(Cell::get)
    }
    pub fn set_current_group(value: QuadGroup) {
        QUAD_CACHE_CURRENT_GROUP.with(|cell| cell.set(value));
    }
    pub fn with_current_list<R>(
        f: impl FnOnce(&RefCell<Option<Rc<QuadCacheBatchList>>>) -> R,
    ) -> R {
        QUAD_CACHE_CURRENT_LIST.with(f)
    }
    pub fn no_group() -> QuadGroup {
        QUAD_CACHE_NO_GROUP.with(Cell::get)
    }
    pub fn set_no_group(value: QuadGroup) {
        QUAD_CACHE_NO_GROUP.with(|cell| cell.set(value));
    }
    pub fn current_group_key() -> QuadGroup {
        QUAD_CACHE_CURRENT_GROUP_KEY.with(Cell::get)
    }
    pub fn set_current_group_key(value: QuadGroup) {
        QUAD_CACHE_CURRENT_GROUP_KEY.with(|cell| cell.set(value));
    }
    fn initial_default_image() -> Rc<QuadImage> {
        let image = QuadImage::new();
        *image.texture.borrow_mut() = PipelineTexture::none();
        image.uv.set(QuadRect {
            x0: 0.0,
            y0: 0.0,
            x1: 1.0,
            y1: 1.0,
        });
        image
    }
    pub fn default_image() -> Rc<QuadImage> {
        QUAD_CACHE_DEFAULT_IMAGE.with(Clone::clone)
    }
    pub fn set_group(group: QuadGroup) {
        if QuadCache::current_group() != group {
            QuadCache::set_current_group(group);
            QuadCache::with_current_list(|list| *list.borrow_mut() = None);
        }
    }
    pub fn clear() {
        let lists = QuadCache::with_lists(|lists| std::mem::take(&mut *lists.borrow_mut()));
        drop(lists);
        QuadCache::set_current_group(QuadCache::no_group());
        QuadCache::with_current_list(|list| *list.borrow_mut() = None);
    }
    pub fn get_batch(image: &Rc<QuadImage>, blend: QuadBlend, search: bool) -> Rc<QuadCacheBatch> {
        QuadCache::get_list().get_batch(image, blend, search)
    }
    pub fn add_billboard(
        camera: &Rc<dyn IRenderCamera>,
        position: Vector,
        color: u32,
        size: f32,
        angle: f32,
    ) {
        let Some(ProjectedQuad {
            screen_x,
            screen_y,
            half_width,
            half_height,
            rhw,
        }) = QuadCache::project(camera, position, size)
        else {
            return;
        };

        let list = QuadCache::get_list();
        let pane = camera.pane();
        let depth = 1.0 - camera.z_near() * rhw;

        if angle
            .abs()
            .partial_cmp(&0.00001)
            .is_none_or(Ordering::is_le)
        {
            let mut uv = list.image.uv.get();
            let mut rect = QuadRect {
                x0: (f64::from(screen_x - half_width) + 0.5) as f32,
                x1: (f64::from(screen_x + half_width) + 0.5) as f32,
                y0: (f64::from(screen_y - half_height) + 0.5) as f32,
                y1: (f64::from(screen_y + half_height) + 0.5) as f32,
            };

            if !QuadCache::clip(
                &mut rect.x0,
                &mut rect.x1,
                &mut uv.x0,
                &mut uv.x1,
                pane.left as f32,
                pane.right as f32,
                half_width + half_width,
            ) || !QuadCache::clip(
                &mut rect.y0,
                &mut rect.y1,
                &mut uv.y0,
                &mut uv.y1,
                pane.top as f32,
                pane.bottom as f32,
                half_height + half_height,
            ) {
                return;
            }

            let quad = list.required_current().add_quad();
            quad.rect.set(rect);
            quad.z.set(depth);
            quad.rhw.set(rhw);
            quad.uv.set(uv);
            quad.color.set(color);
        } else {
            let cosine = angle.cos();
            let sine = angle.sin();
            let width_cos = cosine * half_width;
            let width_sin = half_width * sine;
            let height_cos = cosine * half_height;
            let height_sin = sine * half_height;

            let mut corner_x = [0.0f32; 4];
            let mut corner_y = [0.0f32; 4];
            corner_x[0] = screen_x - width_cos - height_sin;
            corner_y[0] = width_sin + screen_y - height_cos;
            corner_x[1] = screen_x - width_cos + height_sin;
            corner_y[1] = height_cos + width_sin + screen_y;
            corner_x[2] = height_sin + width_cos + screen_x;
            corner_y[2] = screen_y - width_sin + height_cos;
            corner_x[3] = width_cos + screen_x - height_sin;
            corner_y[3] = screen_y - width_sin - height_cos;

            for corner in 0..4 {
                if corner_x[corner] < pane.left as f32
                    || corner_x[corner] >= pane.right as f32
                    || corner_y[corner] < pane.top as f32
                    || corner_y[corner] >= pane.bottom as f32
                {
                    return;
                }
            }

            let uv = list.image.uv.get();
            let current = list.required_current();
            let mut vertices = current.add_vertices(4);
            vertices[0].set(
                Vector::new(corner_x[0], corner_y[0], depth),
                rhw,
                color,
                uv.x0,
                uv.y0,
            );
            vertices[1].set(
                Vector::new(corner_x[1], corner_y[1], depth),
                rhw,
                color,
                uv.x0,
                uv.y1,
            );
            vertices[2].set(
                Vector::new(corner_x[2], corner_y[2], depth),
                rhw,
                color,
                uv.x1,
                uv.y1,
            );
            vertices[3].set(
                Vector::new(corner_x[3], corner_y[3], depth),
                rhw,
                color,
                uv.x1,
                uv.y0,
            );
        }
    }
    pub fn add_flare(
        view: Option<&Rc<dyn IRenderCamera>>,
        position: Vector,
        first_color: &[f32],
        second_color: &[f32],
        first_size: f32,
        second_size: f32,
    ) {
        let camera = Required::require(view);
        let mut view_point = camera.inverse_transform().rotate_translate(position);
        view_point.z = (f64::from(view_point.z) - f64::from(view_point.z) * 0.001) as f32;
        if view_point.z - camera.z_near() >= 0.0 {
            return;
        }

        let rhw = -1.0 / view_point.z;
        let pixels_per_unit_x = camera.horizontal_projection_constant() * camera.z_near();
        let pixels_per_unit_y = camera.vertical_projection_constant() * camera.z_near();

        let first_half_width = pixels_per_unit_x * rhw * first_size;
        let first_half_height = (pixels_per_unit_y * rhw * first_size).abs();
        let second_half_width = pixels_per_unit_x * rhw * second_size;
        let second_half_height = (pixels_per_unit_y * rhw * second_size).abs();
        if first_half_width < 1.0 && second_half_width < 1.0 {
            return;
        }

        let pane = camera.pane();
        let width = (pane.right - pane.left) as f32;
        let height = (pane.bottom - pane.top) as f32;
        let screen_x = width * 0.5 + view_point.x * pixels_per_unit_x * rhw + pane.left as f32;
        let screen_y = height * 0.5 + view_point.y * pixels_per_unit_y * rhw + pane.top as f32;
        let depth = 1.0 - camera.z_near() * rhw;

        let list = QuadCache::get_list();
        if first_half_width > 1.0 {
            QuadCache::add_flare_quad(
                &list,
                pane,
                first_color,
                depth,
                ProjectedQuad {
                    screen_x,
                    screen_y,
                    half_width: first_half_width,
                    half_height: first_half_height,
                    rhw,
                },
            );
        }
        if second_half_width > 1.0 {
            QuadCache::add_flare_quad(
                &list,
                pane,
                second_color,
                depth,
                ProjectedQuad {
                    screen_x,
                    screen_y,
                    half_width: second_half_width,
                    half_height: second_half_height,
                    rhw,
                },
            );
        }
    }
    pub fn flush(pipeline: &RenderPipelineRef, group: QuadGroup) {
        let _clipping = ScopedState::new(pipeline, |states| &mut states.clipping, false);
        let _ambient = ScopedState::new(pipeline, |states| &mut states.ambient, 0xFFFFFFFF);
        let _cull_mode_state =
            ScopedState::new(pipeline, |states| &mut states.cull_mode, CullMode::None);
        QuadCache::set2_d_states(pipeline);

        if group == QuadCache::current_group_key() {
            QuadCache::get_list().draw();
        } else {
            let list = QuadCache::with_lists(|lists| lists.borrow().get(&group).cloned());
            if let Some(list) = list {
                list.draw();
            }
        }

        QuadCache::reset2_d_states(pipeline);
        QuadCache::set_group(QuadCache::no_group());
    }
    pub fn clip(
        low: &mut f32,
        high: &mut f32,
        texture_low: &mut f32,
        texture_high: &mut f32,
        min: f32,
        max: f32,
        size: f32,
    ) -> bool {
        if *high < min || *low >= max {
            return false;
        }

        let range = *texture_high - *texture_low;
        let mut overshoot = min - *low;
        if overshoot > 0.0 {
            *low += overshoot;
            *texture_low += range * (overshoot / size);
        }

        overshoot = max - *high;
        if overshoot < 0.0 {
            *high += overshoot;
            *texture_high += range * (overshoot / size);
        }
        true
    }
    pub fn draw_image(
        texture: PipelineTexture,
        color: u32,
        rect: &Rc<BigImageRectangle>,
        tile_uvs: &mut [BigImageUv],
    ) {
        let pipeline = RenderHost::pipeline();

        OpenGl::push_projection();
        OpenGl::ortho_screen();

        let _clipping = ScopedState::new(&pipeline, |states| &mut states.clipping, false);
        let _ambient = ScopedState::new(&pipeline, |states| &mut states.ambient, 0xFFFFFFFF);
        let _cull_mode_state =
            ScopedState::new(&pipeline, |states| &mut states.cull_mode, CullMode::None);
        QuadCache::set2_d_states(&pipeline);

        let magnification_filter = pipeline.borrow_mut().stage(0).magnification_filter;
        let minification_filter = pipeline.borrow_mut().stage(0).minification_filter;
        pipeline.borrow_mut().stage(0).magnification_filter = TextureFilter::Point;
        pipeline.borrow_mut().stage(0).minification_filter = TextureFilter::Point;

        let depth_function_state = ScopedState::new(
            &pipeline,
            |states| &mut states.z_function,
            CompareFunction::Always,
        );
        let depth_write_state =
            ScopedState::new(&pipeline, |states| &mut states.z_write_enable, false);

        QuadCache::set_group(QuadGroup::new_name("image"));

        let image = QuadImage::new();
        *image.texture.borrow_mut() = texture;
        let mut image_uv = image.uv.get();
        image_uv.x0 = tile_uvs[0].u;
        image_uv.y0 = tile_uvs[3].v;
        image_uv.y1 = tile_uvs[0].v;
        image_uv.x1 = tile_uvs[3].u;
        image.uv.set(image_uv);
        let batch = QuadCache::get_batch(&image, QuadBlend::Alpha, false);

        let mut screen_rect = QuadRect {
            x0: rect.left.get(),
            y0: rect.bottom.get(),
            x1: rect.right.get(),
            y1: rect.top.get(),
        };
        let width = screen_rect.x1 - screen_rect.x0;
        let pane = DisplayManager::window_pane();
        if QuadCache::clip(
            &mut screen_rect.x0,
            &mut screen_rect.x1,
            &mut image_uv.x0,
            &mut image_uv.x1,
            pane.left as f32,
            pane.right as f32,
            width,
        ) && {
            let height = screen_rect.y1 - screen_rect.y0;
            QuadCache::clip(
                &mut screen_rect.y0,
                &mut screen_rect.y1,
                &mut image_uv.y0,
                &mut image_uv.y1,
                pane.top as f32,
                pane.bottom as f32,
                height,
            )
        } {
            image.uv.set(image_uv);
            batch.add_quad_rect_uv_color(screen_rect, image_uv, color);
            QuadCache::flush(&pipeline, QuadCache::current_group_key());
        } else {
            image.uv.set(image_uv);
        }

        QuadCache::reset2_d_states(&pipeline);
        pipeline.borrow_mut().stage(0).magnification_filter = magnification_filter;
        pipeline.borrow_mut().stage(0).minification_filter = minification_filter;
        OpenGl::pop_projection();
        drop(depth_write_state);
        drop(depth_function_state);
    }
    pub fn get_list() -> Rc<QuadCacheBatchList> {
        if let Some(list) = QuadCache::with_current_list(|list| list.borrow().clone()) {
            return list;
        }
        let group = QuadCache::current_group();
        let list = match QuadCache::with_lists(|lists| lists.borrow().get(&group).cloned()) {
            Some(list) => list,
            None => {
                let list = QuadCacheBatchList::new();
                QuadCache::with_lists(|lists| lists.borrow_mut().insert(group, list.clone()));
                list.get_batch(&QuadCache::default_image(), QuadBlend::None, true);
                list
            }
        };
        QuadCache::with_current_list(|current| *current.borrow_mut() = Some(list.clone()));
        list
    }
    pub fn project(
        camera: &Rc<dyn IRenderCamera>,
        position: Vector,
        radius: f32,
    ) -> Option<ProjectedQuad> {
        let view_point = camera.inverse_transform().rotate_translate(position);
        if view_point.z - camera.z_near() >= 0.0 {
            return None;
        }

        let inverse_depth = -1.0 / view_point.z;

        let pixels_per_unit_x = camera.horizontal_projection_constant() * camera.z_near();
        let pixels_per_unit_y = camera.vertical_projection_constant() * camera.z_near();

        let half_width = pixels_per_unit_x * inverse_depth * radius * 0.5;
        let half_height = (pixels_per_unit_y * inverse_depth * radius * 0.5).abs();
        if half_width < 1.0 {
            return None;
        }

        let pane = camera.pane();
        let height = (pane.bottom - pane.top) as f32;
        let width = (pane.right - pane.left) as f32;
        Some(ProjectedQuad {
            screen_x: width * 0.5
                + view_point.x * pixels_per_unit_x * inverse_depth
                + pane.left as f32,
            screen_y: view_point.y * pixels_per_unit_y * inverse_depth
                + pane.top as f32
                + height * 0.5,
            half_width,
            half_height,
            rhw: inverse_depth,
        })
    }
    pub fn add_flare_quad(
        list: &Rc<QuadCacheBatchList>,
        pane: ViewPane,
        color: &[f32],
        depth: f32,
        projected: ProjectedQuad,
    ) {
        let ProjectedQuad {
            screen_x,
            screen_y,
            half_width,
            half_height,
            rhw,
        } = projected;
        let red = FloatConversion::float_to_int(color[0] * 255.0) as u32;
        let green = FloatConversion::float_to_int(color[1] * 255.0) as u32;
        let blue = FloatConversion::float_to_int(color[2] * 255.0) as u32;
        if red.wrapping_add(green).wrapping_add(blue) <= 1 {
            return;
        }

        let mut rect = QuadRect {
            x0: screen_x - half_width,
            x1: screen_x + half_width,
            y0: screen_y - half_height,
            y1: screen_y + half_height,
        };
        let mut uv = list.image.uv.get();

        if QuadCache::clip(
            &mut rect.x0,
            &mut rect.x1,
            &mut uv.x0,
            &mut uv.x1,
            pane.left as f32,
            pane.right as f32,
            half_width + half_width,
        ) && QuadCache::clip(
            &mut rect.y0,
            &mut rect.y1,
            &mut uv.y0,
            &mut uv.y1,
            pane.top as f32,
            pane.bottom as f32,
            half_height + half_height,
        ) {
            let quad = list.required_current().add_quad();
            quad.rect.set(rect);
            quad.z.set(depth);
            quad.rhw.set(rhw);
            quad.uv.set(uv);
            quad.color.set(
                (0xffu32 << 24) | ((red & 0xff) << 16) | ((green & 0xff) << 8) | (blue & 0xff),
            );
        }
    }
    pub fn set2_d_states(pipeline: &RenderPipelineRef) {
        let mut pipeline = pipeline.borrow_mut();
        MaterialStates::unlit(pipeline.states(), false);
        MaterialStates::vertex_color(pipeline.states());
        pipeline.stage(0).texture_coordinate_index = 0;
        MaterialStates::modulate(pipeline.stage(0));
        MaterialStates::disable(pipeline.stage(1));
        pipeline.stage(0).texture_transform_flags = TextureTransformFlags::Disable;
        pipeline.stage(0).address_u = TextureAddress::Clamp;
        pipeline.stage(0).address_v = TextureAddress::Clamp;
    }
    pub fn reset2_d_states(pipeline: &RenderPipelineRef) {
        let mut pipeline = pipeline.borrow_mut();
        pipeline.states().color_vertex = false;
        pipeline.stage(0).address_u = TextureAddress::Wrap;
        pipeline.stage(0).address_v = TextureAddress::Wrap;
    }
}

pub struct QuadCacheBatchList {
    pub this: Weak<Self>,
    pub spare: RefCell<Vec<Rc<QuadCacheBatch>>>,
    pub active: RefCell<Vec<Rc<QuadCacheBatch>>>,
    pub current: RefCell<Option<Rc<QuadCacheBatch>>>,
    pub image: Rc<QuadImage>,
}

impl QuadCacheBatchList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            spare: RefCell::new(Vec::new()),
            active: RefCell::new(Vec::new()),
            current: RefCell::new(None),
            image: QuadImage::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_batch(
        &self,
        image: &Rc<QuadImage>,
        blend: QuadBlend,
        search: bool,
    ) -> Rc<QuadCacheBatch> {
        self.image.copy_from(image);
        let texture = self.image.texture.borrow().clone();
        let current = self.current.borrow().clone();
        if let Some(current) = current
            && (*current.texture.borrow() != texture || current.blend.get() != blend)
        {
            *self.current.borrow_mut() = None;
            if search {
                let found = self
                    .active
                    .borrow()
                    .iter()
                    .find(|batch| *batch.texture.borrow() == texture && batch.blend.get() == blend)
                    .cloned();
                if let Some(batch) = found {
                    *self.current.borrow_mut() = Some(batch);
                }
            }
        }
        let current = self.current.borrow().clone();
        match current {
            Some(current) => current,
            None => {
                let spare = self.spare.borrow_mut().pop();
                let current = spare.unwrap_or_else(QuadCacheBatch::new);
                *self.current.borrow_mut() = Some(current.clone());
                self.active.borrow_mut().push(current.clone());
                current.init(texture, blend);
                current
            }
        }
    }
    pub fn draw(&self) {
        let active = std::mem::take(&mut *self.active.borrow_mut());
        for batch in &active {
            if batch.vertex_count() != 0 {
                batch.render(&RenderHost::pipeline());
            }
            self.spare.borrow_mut().push(batch.clone());
        }
        *self.current.borrow_mut() = None;
    }
    pub fn required_current(&self) -> Rc<QuadCacheBatch> {
        self.current
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("No batch is current in the quad group."))
    }
}

pub struct QuadCacheBatch {
    pub this: Weak<Self>,
    drawn: RefCell<Vec<QuadCacheVertex>>,
    pub quads: RefCell<Vec<Rc<Quad>>>,
    pub vertices: RefCell<Vec<QuadCacheVertex>>,
    pub texture: RefCell<PipelineTexture>,
    pub blend: Cell<QuadBlend>,
}

impl QuadCacheBatch {
    fn with_static_quad_indices<R>(f: impl FnOnce(&RefCell<Vec<u16>>) -> R) -> R {
        QUAD_CACHE_BATCH_QUAD_INDICES.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            drawn: RefCell::new(Vec::new()),
            quads: RefCell::new(Vec::new()),
            vertices: RefCell::new(Vec::new()),
            texture: RefCell::new(PipelineTexture::none()),
            blend: Cell::new(QuadBlend::None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn render(&self, pipeline: &RenderPipelineRef) {
        let texture = self.texture.borrow().clone();
        {
            let mut pipeline = pipeline.borrow_mut();
            pipeline.set_texture(0, &texture);
            match self.blend.get() {
                QuadBlend::Additive => {
                    pipeline.states().source_blend = BlendFactor::One;
                    pipeline.states().destination_blend = BlendFactor::One;
                }
                QuadBlend::Alpha => {
                    pipeline.states().source_blend = BlendFactor::SourceAlpha;
                    pipeline.states().destination_blend = BlendFactor::InverseSourceAlpha;
                }
                QuadBlend::None => {}
            }
            pipeline.states().alpha_blend_enable = self.blend.get() != QuadBlend::None;
        }

        let count = self.vertex_count();
        let mut drawn = self.drawn.borrow_mut();
        if (drawn.len() as i32) < count {
            *drawn = vec![QuadCacheVertex::default(); count as usize];
        }
        let mut at = 0usize;
        for quad in self.quads.borrow().iter() {
            let rect = quad.rect.get();
            let uv = quad.uv.get();
            let (z, rhw, color) = (quad.z.get(), quad.rhw.get(), quad.color.get());
            drawn[at].set(Vector::new(rect.x0, rect.y0, z), rhw, color, uv.x0, uv.y0);
            drawn[at + 1].set(Vector::new(rect.x0, rect.y1, z), rhw, color, uv.x0, uv.y1);
            drawn[at + 2].set(Vector::new(rect.x1, rect.y1, z), rhw, color, uv.x1, uv.y1);
            drawn[at + 3].set(Vector::new(rect.x1, rect.y0, z), rhw, color, uv.x1, uv.y0);
            at += 4;
        }
        let vertices = self.vertices.borrow();
        drawn[at..at + vertices.len()].copy_from_slice(&vertices);
        let index_count = count / 4 * 6;
        QuadCacheBatch::quad_indices(index_count);
        QuadCacheBatch::with_static_quad_indices(|indices| {
            pipeline.borrow_mut().draw_indexed::<QuadCacheVertex>(
                PrimitiveType::TriangleList,
                QuadCache::VERTEX_FORMAT,
                &drawn,
                count as u32,
                &indices.borrow(),
                index_count as u32,
            )
        });

        pipeline.borrow_mut().states().alpha_blend_enable = false;
    }
    pub fn reset(&self) {
        self.quads.borrow_mut().clear();
        self.vertices.borrow_mut().clear();
    }
    pub fn init(&self, texture: PipelineTexture, blend: QuadBlend) {
        *self.texture.borrow_mut() = texture;
        self.blend.set(blend);
        self.reset();
    }
    fn quad_indices(index_count: i32) {
        QuadCacheBatch::with_static_quad_indices(|indices| {
            let mut indices = indices.borrow_mut();
            if (indices.len() as i32) < index_count {
                *indices = vec![0u16; index_count as usize];
                for quad in 0..(index_count / 6) as usize {
                    let first = (quad * 4) as u16;
                    let at = quad * 6;
                    indices[at] = first;
                    indices[at + 1] = first + 1;
                    indices[at + 2] = first + 2;
                    indices[at + 3] = first;
                    indices[at + 4] = first + 2;
                    indices[at + 5] = first + 3;
                }
            }
        });
    }
    pub fn vertex_count(&self) -> i32 {
        self.vertices.borrow().len() as i32 + self.quads.borrow().len() as i32 * 4
    }
    pub fn add_quad(&self) -> Rc<Quad> {
        let quad = Quad::new();
        self.quads.borrow_mut().push(quad.clone());
        quad
    }
    pub fn add_quad_rect_uv_color(&self, rect: QuadRect, uv: QuadRect, color: u32) {
        let quad = self.add_quad();
        quad.rect.set(rect);
        quad.z.set(1.0);
        quad.rhw.set(1.0);
        quad.uv.set(uv);
        quad.color.set(color);
    }
    pub fn add_vertices(&self, count: i32) -> RefMut<'_, [QuadCacheVertex]> {
        let first = self.vertices.borrow().len();
        let mut vertices = self.vertices.borrow_mut();
        vertices.resize(first + count as usize, QuadCacheVertex::default());
        for vertex in &mut vertices[first..] {
            *vertex = QuadCacheVertex::default();
        }
        RefMut::map(vertices, |vertices| &mut vertices[first..])
    }
}

#[derive(Clone, Copy)]
pub struct ProjectedQuad {
    pub screen_x: f32,
    pub screen_y: f32,
    pub half_width: f32,
    pub half_height: f32,
    pub rhw: f32,
}

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct QuadCacheVertex {
    pub x: f32,
    pub y: f32,
    pub z: f32,
    pub rhw: f32,
    pub diffuse: u32,
    pub specular: u32,
    pub u: f32,
    pub v: f32,
}

impl QuadCacheVertex {
    pub fn set(&mut self, position: Vector, rhw: f32, diffuse: u32, u: f32, v: f32) {
        self.x = position.x;
        self.y = position.y;
        self.z = position.z;
        self.rhw = rhw;
        self.diffuse = diffuse;
        self.specular = 0;
        self.u = u;
        self.v = v;
    }
}
