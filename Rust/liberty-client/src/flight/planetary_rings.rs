use crate::PerformanceOptions;
use crate::common::LibraryTexture;
use crate::common::MultiTexturePrimitiveBuilder;
use crate::common::OpenGl;
use crate::common::PrimitiveBuilder;
use crate::common::PrimitiveMode;
use crate::common::Required;
use crate::common::ScopedTextureClamp;
use crate::common::Shape;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::flight::RingClouds;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::StringId;
use liberty_game::common::Universe;
use liberty_game::common::UniverseZone;
use liberty_game::common::UniverseZoneImmersion;
use liberty_game::common::UniverseZoneImmersionBase;
use liberty_graphics::CompareFunction;
use liberty_graphics::CullMode;
use liberty_graphics::ScopedState;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static PLANETARY_RINGS_RINGS: RefCell<Vec<Rc<PlanetaryRingsPlanetRing>>> = RefCell::new(Default::default());
    static PLANETARY_RINGS_PLANET_RING_BUILDER: Rc<MultiTexturePrimitiveBuilder> = PlanetaryRingsPlanetRing::initial_builder();
}

pub struct PlanetaryRings;

impl PlanetaryRings {
    pub fn draw_clouds(camera: &Rc<dyn IRenderCamera>) {
        for ring in Self::rings() {
            ring.draw_clouds(camera);
        }
    }
    pub fn set_intensity(intensity: f32) {
        for ring in Self::rings() {
            ring.set_intensity(intensity);
        }
    }
    pub fn create() -> Rc<PlanetaryRingsPlanetRing> {
        let ring = PlanetaryRingsPlanetRing::new();
        PLANETARY_RINGS_RINGS.with(|rings| rings.borrow_mut().push(ring.clone()));
        ring
    }
    pub fn destroy_all() {
        for ring in Self::rings() {
            ring.delete();
        }
        Self::set_rings(Vec::new());
    }
    pub fn rings() -> Vec<Rc<PlanetaryRingsPlanetRing>> {
        PLANETARY_RINGS_RINGS.with(|cell| cell.borrow().clone())
    }
    pub fn set_rings(value: Vec<Rc<PlanetaryRingsPlanetRing>>) {
        PLANETARY_RINGS_RINGS.with(|cell| *cell.borrow_mut() = value);
    }
}

#[derive(Default)]
pub struct PlanetaryRingsPiece {
    pub this: Weak<Self>,
    pub first_segment: Cell<i32>,
    pub last_segment: Cell<i32>,
    pub center: Cell<Vector>,
    pub radius: Cell<f32>,
}

impl PlanetaryRingsPiece {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            first_segment: Cell::new(Default::default()),
            last_segment: Cell::new(Default::default()),
            center: Cell::new(Default::default()),
            radius: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct PlanetaryRingsPlanetRing {
    pub this: Weak<Self>,
    pub base: UniverseZoneImmersionBase,
    pub shapes: Rc<dyn ShapeMap>,
    pub zone: RefCell<Option<Rc<dyn UniverseZone>>>,
    pub segment_count: Cell<i32>,
    pub transition_distance: Cell<f32>,
    pub vertex_count: Cell<i32>,
    pub vertices: RefCell<Vec<Vector>>,
    pub piece_count: Cell<i32>,
    pub pieces: RefCell<Vec<Rc<PlanetaryRingsPiece>>>,
    pub color: Cell<Vector>,
    pub opacity: Cell<f32>,
    pub shape: RefCell<Option<Rc<Shape>>>,
    pub detail_shape: RefCell<Option<Rc<Shape>>>,
    pub detail_tile_v: Cell<f32>,
    pub detail_tile_u: Cell<i32>,
    pub clouds: RefCell<Vec<Rc<RingClouds>>>,
    pub camera_immersion: Cell<f32>,
    pub loaded: Cell<bool>,
}

impl PlanetaryRingsPlanetRing {
    fn initial_builder() -> Rc<MultiTexturePrimitiveBuilder> {
        MultiTexturePrimitiveBuilder::new(None, 128)
    }
    pub fn builder() -> Rc<MultiTexturePrimitiveBuilder> {
        PLANETARY_RINGS_PLANET_RING_BUILDER.with(Clone::clone)
    }
    pub const TEXTURE_DETAIL_OPTION: StringId = StringId(1624);
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UniverseZoneImmersionBase::new(),
            shapes: ShapeMapBase::new_rc(),
            zone: RefCell::new(None),
            segment_count: Cell::new(32),
            transition_distance: Cell::new(150.0),
            vertex_count: Cell::new(0),
            vertices: RefCell::new(Vec::new()),
            piece_count: Cell::new(0),
            pieces: RefCell::new(Vec::new()),
            color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            opacity: Cell::new(1.0),
            shape: RefCell::new(None),
            detail_shape: RefCell::new(None),
            detail_tile_v: Cell::new(10.0),
            detail_tile_u: Cell::new(2),
            clouds: RefCell::new(Vec::new()),
            camera_immersion: Cell::new(0.0),
            loaded: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn wrap_vertex(index: i32, count: i32) -> i32 {
        if index >= count { index - count } else { index }
    }
    pub fn delete(&self) {
        self.unload();
        self.shapes.clear();
    }
    pub fn load(&self, file: Option<&str>, zone_name: Option<&str>) {
        if self.loaded.get() {
            self.unload();
        }

        *self.zone.borrow_mut() = Universe::get_zone_nickname(zone_name);

        self.opacity.set(1.0);
        *self.shape.borrow_mut() = None;
        *self.detail_shape.borrow_mut() = None;
        self.segment_count.set(32);
        self.transition_distance.set(150.0);

        let find_shape = |name: &str| {
            let shape = self.shapes.find_shape(Some(name));
            if shape.is_none() {
                Log::error(&format!("shape \"{name}\" not found for planet rings"));
            }
            shape
        };
        let mut ini = IniReader::new();
        let path = DataFolder::path(file.unwrap_or(""));
        if ini.open(&path) {
            while ini.read_header() {
                if ini.is_header("TexturePanels") {
                    while ini.read_value() {
                        if ini.is_value("file") {
                            self.shapes.load(&DataFolder::full_path(&ini.value()));
                        }
                    }
                } else if ini.is_header("Exterior") {
                    while ini.read_value() {
                        if ini.is_value("color") {
                            self.color.set(ini.get_vector() / 255.0);
                        } else if ini.is_value("shape") {
                            *self.shape.borrow_mut() = find_shape(&ini.value());
                        } else if ini.is_value("detail_shape") {
                            *self.detail_shape.borrow_mut() = find_shape(&ini.value());
                        } else if ini.is_value("detail_tile") {
                            self.detail_tile_v.set(ini.get_float(0));
                            self.detail_tile_u
                                .set(FloatConversion::float_to_int(ini.get_float(1)));
                        } else if ini.is_value("opacity") {
                            self.opacity.set(ini.get_float(0));
                        } else if ini.is_value("num_segments") {
                            self.segment_count
                                .set(FloatConversion::float_to_int(ini.get_float(0)));
                        } else if ini.is_value("transition_dist") {
                            self.transition_distance.set(ini.get_float(0));
                        }
                    }
                } else if ini.is_header("Clouds") {
                    let clouds = RingClouds::new();
                    clouds.load(&mut ini, &self.shapes);
                    *clouds.owner.borrow_mut() = Some(self.rc());
                    clouds.full_alpha_fog_amount.set(0.5);
                    clouds.all_puffs_fog_amount.set(0.9);
                    clouds.spawn_anywhere_fog_amount.set(1.1);
                    self.clouds.borrow_mut().push(clouds);
                }
            }
        }

        self.loaded.set(true);
        let Some(zone) = self.zone.borrow().clone() else {
            Log::error("planet ring must have zone");
            return;
        };

        let outer = zone.get_size().x;
        let inner = zone.get_size().y;
        let segment_count = self.segment_count.get();
        let step = (2.0 * f64::from(MathConstants::PI) / f64::from(segment_count)) as f32;
        let mut angle = 0.0f32;

        let vertex_count = segment_count * 2;
        let mut vertices = Vec::with_capacity(vertex_count as usize);
        let zone_transform = zone.get_transform();
        for _ in 0..segment_count {
            let sine = angle.sin();
            let cosine = angle.cos();
            vertices.push(zone_transform.rotate_translate(Vector::new(
                sine * outer,
                0.0,
                cosine * outer,
            )));
            vertices.push(zone_transform.rotate_translate(Vector::new(
                sine * inner,
                0.0,
                cosine * inner,
            )));
            angle += step;
        }

        let piece_count = 8;
        let segments_per_piece = segment_count as f32 / piece_count as f32;
        let mut end = 0.0f32;
        let mut first = 0;
        let mut pieces = Vec::new();
        for _ in 0..piece_count {
            let piece = PlanetaryRingsPiece::new();
            end += segments_per_piece;
            piece.first_segment.set(first);
            first = FloatConversion::float_to_int(0.0001 + end);
            piece.last_segment.set(first);

            let first_vertex = 2 * piece.first_segment.get();
            let last_vertex = 2 * piece.last_segment.get() + 1;
            let mut low = Vector::default();
            let mut high = Vector::default();
            for vertex_index in first_vertex..=last_vertex {
                let vertex: Vector =
                    vertices[Self::wrap_vertex(vertex_index, vertex_count) as usize];
                if vertex_index == first_vertex {
                    high = vertex;
                    low = vertex;
                }
                if vertex.x < low.x {
                    low.x = vertex.x;
                } else if vertex.x > high.x {
                    high.x = vertex.x;
                }
                if vertex.y < low.y {
                    low.y = vertex.y;
                } else if vertex.y > high.y {
                    high.y = vertex.y;
                }
                if vertex.z < low.z {
                    low.z = vertex.z;
                } else if vertex.z > high.z {
                    high.z = vertex.z;
                }
            }

            let center = Vector::new(
                (high.x + low.x) * 0.5,
                (high.y + low.y) * 0.5,
                (high.z + low.z) * 0.5,
            );
            piece.center.set(center);
            piece.radius.set((high - center).magnitude());
            pieces.push(piece);
        }
        self.vertex_count.set(vertex_count);
        *self.vertices.borrow_mut() = vertices;
        self.piece_count.set(piece_count);
        *self.pieces.borrow_mut() = pieces;

        let texture_detail =
            PerformanceOptions::find_callback_ids_name(Self::TEXTURE_DETAIL_OPTION);
        if texture_detail.is_some_and(|texture_detail| {
            texture_detail
                .performance_options_callback_class_base()
                .applied
                .get()
                .partial_cmp(&0.4)
                .is_none_or(Ordering::is_lt)
        }) {
            *self.detail_shape.borrow_mut() = None;
        }

        let live = |shape: &RefCell<Option<Rc<Shape>>>| {
            let current = shape
                .borrow()
                .clone()
                .filter(|current| current.get_pipeline_handle(0).is_live());
            *shape.borrow_mut() = current.clone();
            current
        };
        let shape = live(&self.shape);
        let detail_shape = live(&self.detail_shape);

        if shape.is_some() || detail_shape.is_some() {
            self.set_textures();
            if !Self::verify_state() && detail_shape.is_some() {
                *self.detail_shape.borrow_mut() = None;
                self.set_textures();
                if !Self::verify_state() {
                    *self.shape.borrow_mut() = None;
                }
            }
            if self.detail_shape.borrow().is_none() {
                self.opacity.set(self.opacity.get() * 0.5);
            }
        }
    }
    pub fn unload(&self) {
        if self.loaded.get() {
            let clouds = std::mem::take(&mut *self.clouds.borrow_mut());
            for clouds in clouds {
                clouds.delete();
            }

            self.vertex_count.set(0);
            self.vertices.borrow_mut().clear();
            self.piece_count.set(0);
            self.pieces.borrow_mut().clear();
            self.shapes.unload();
            *self.zone.borrow_mut() = None;
            self.loaded.set(false);
        }
    }
    pub fn update(&self, camera: Option<&Rc<dyn IRenderCamera>>, seconds: f32) {
        let camera = camera.expect("Value cannot be null. (Parameter 'camera')");
        let position = camera.position();
        self.camera_immersion.set(self.get_immersion(position));
        let clouds = self.clouds.borrow().clone();
        for clouds in &clouds {
            clouds.update(camera, seconds, self.camera_immersion.get(), None);
        }
    }
    pub fn set_textures(&self) -> bool {
        let Some(shape) = self.shape.borrow().clone() else {
            return false;
        };
        let detail_shape = self.detail_shape.borrow().clone();
        let texture = shape.get_pipeline_handle(0);
        let detail_texture = detail_shape.map(|detail_shape| detail_shape.get_pipeline_handle(0));
        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        pipeline.set_texture(0, &texture);
        pipeline.stage(0).texture_coordinate_index = 0;
        if let Some(detail_texture) = detail_texture {
            pipeline.set_texture(1, &detail_texture);
            pipeline.stage(1).texture_coordinate_index = 1;
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::detail(pipeline.stage(1));
            MaterialStates::disable(pipeline.stage(2));
            MaterialStates::unlit(pipeline.states(), true);
            pipeline.verify_state();
        } else {
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            MaterialStates::unlit(pipeline.states(), true);
        }
        true
    }
    fn verify_state() -> bool {
        RenderHost::pipeline().borrow().verify_state()
    }
    pub fn draw_piece(&self, camera: &Rc<dyn IRenderCamera>, piece: i32) {
        if !self.loaded.get() || piece < 0 || piece >= self.piece_count.get() {
            return;
        }

        let pipeline = RenderHost::pipeline();
        let _cull = ScopedState::new(&pipeline, |states| &mut states.cull_mode, CullMode::None);
        let _depth_write = ScopedState::new(&pipeline, |states| &mut states.z_write_enable, false);
        let _depth_function = ScopedState::new(
            &pipeline,
            |states| &mut states.z_function,
            CompareFunction::LessEqual,
        );

        ScopedTextureClamp::new().destruct();

        OpenGl::world_transform(Some(camera), Transform::identity());

        if !self.set_textures() {
            return;
        }

        let shape = Required::require(self.shape.borrow().as_ref());
        let band_piece = self.pieces.borrow()[piece as usize].clone();
        let color = self.color.get();
        let vertex_count = self.vertex_count.get();
        let vertices = self.vertices.borrow().clone();
        let builder = Self::builder();
        builder.set_pipeline(Some(pipeline.clone()));
        builder.begin(PrimitiveMode::TriangleStrip);
        builder.color4f(color.x, color.y, color.z, self.opacity.get());
        for segment_index in band_piece.first_segment.get()..=band_piece.last_segment.get() {
            let outer_vertex =
                vertices[Self::wrap_vertex(2 * segment_index, vertex_count) as usize];
            let inner_vertex =
                vertices[Self::wrap_vertex(2 * segment_index + 1, vertex_count) as usize];
            let odd = (segment_index & 1) != 0;
            let texture_u = if odd { shape.u1.get() } else { shape.u0.get() };
            let detail_u = if odd {
                self.detail_tile_u.get() as f32
            } else {
                0.0
            };

            builder.tex_coord2f(texture_u, shape.v0.get());
            builder.multi_tex_coord2f(detail_u, 0.0);
            builder.vertex3f_f32_f32_f32(outer_vertex.x, outer_vertex.y, outer_vertex.z);
            builder.tex_coord2f(texture_u, shape.v1.get());
            builder.multi_tex_coord2f(detail_u, self.detail_tile_v.get());
            builder.vertex3f_f32_f32_f32(inner_vertex.x, inner_vertex.y, inner_vertex.z);
        }
        builder.end();
        builder.set_pipeline(None);

        let mut states = pipeline.borrow_mut();
        if self.detail_shape.borrow().is_some() {
            MaterialStates::disable(states.stage(1));
        }
        states.states().alpha_blend_enable = false;
    }
    pub fn draw_clouds(&self, camera: &Rc<dyn IRenderCamera>) {
        if self.loaded.get() && self.camera_immersion.get() > 0.0 {
            let clouds = self.clouds.borrow().clone();
            for clouds in &clouds {
                clouds.draw(camera, None);
            }
        }
    }
    pub fn required_zone(&self) -> Rc<dyn UniverseZone> {
        self.zone.borrow().clone().expect("The ring has no zone.")
    }
    pub fn get_piece_position(&self, piece: i32) -> Option<Vector> {
        if piece < self.piece_count.get() {
            return Some(self.pieces.borrow()[piece as usize].center.get());
        }

        Log::error("piece num specified in plantary ring is out of range");
        None
    }
    pub fn get_piece_radius(&self, piece: i32) -> f32 {
        if piece < self.piece_count.get() {
            return self.pieces.borrow()[piece as usize].radius.get();
        }

        Log::error("piece num specified in plantary ring is out of range");
        0.0
    }
    pub fn set_intensity(&self, intensity: f32) {
        let clouds = self.clouds.borrow().clone();
        for clouds in &clouds {
            clouds.set_intensity(intensity);
        }
    }
}

impl UniverseZoneImmersion for PlanetaryRingsPlanetRing {
    fn universe_zone_immersion_base(&self) -> &UniverseZoneImmersionBase {
        &self.base
    }
    fn universe_zone_immersion_rc(&self) -> Rc<dyn UniverseZoneImmersion> {
        self.rc()
    }
    fn get_immersion(&self, position: Vector) -> f32 {
        let Some(zone) = self.zone.borrow().clone() else {
            return 0.0;
        };

        let transition_distance = self.transition_distance.get();
        let size = zone.get_size();
        let outer = size.x;
        let inner = size.y;
        let height = size.z;
        let outer_squared = outer * outer;
        let inner_squared = inner * inner;
        let outer_fade_squared = (outer + transition_distance) * (outer + transition_distance);
        let inner_fade_squared = (inner - transition_distance) * (inner - transition_distance);

        let local = zone.get_transform().inverse_rotate_translate(position);

        let from_plane = local.y.abs();
        let vertical_fade = if from_plane < height {
            1.0
        } else {
            1.0 - (from_plane - height) / transition_distance
        };

        let mut fade = 0.0f32;
        if vertical_fade > 0.0 {
            let distance_squared = local.z * local.z + local.x * local.x;
            if distance_squared > outer_fade_squared {
                fade = 0.0;
            } else if distance_squared > outer_squared {
                fade =
                    (outer_fade_squared - distance_squared) / (outer_fade_squared - outer_squared);
            } else if distance_squared > inner_squared {
                fade = 1.0;
            } else if distance_squared > inner_fade_squared {
                fade =
                    (distance_squared - inner_fade_squared) / (inner_squared - inner_fade_squared);
            }
        }
        fade * vertical_fade
    }
}
