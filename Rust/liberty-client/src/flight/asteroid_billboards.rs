use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::EngineCameraBase;
use crate::common::EngineLight;
use crate::common::EngineLightBase;
use crate::common::LibraryTexture;
use crate::common::Required;
use crate::common::Shape;
use crate::common::ShapeMap;
use crate::flight::BillboardRock;
use crate::flight::ColorMath;
use crate::flight::GameLightBase;
use crate::flight::SpaceMath;
use crate::flight::VertexBatch;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::ExclusionAsteroidExclusionZoneManager;
use liberty_game::common::ExclusionExcludeObjectType;
use liberty_game::common::ExclusionExclusionZoneManager;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::RandomPoints;
use liberty_game::common::UniverseZone;
use liberty_graphics::CullMode;
use liberty_platform::FloatConversion;
use liberty_platform::LightType;
use liberty_platform::Log;
use liberty_rendering::PipelineExtensions;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ASTEROID_BILLBOARDS_ROCK_BATCH: Rc<VertexBatch> = AsteroidBillboards::initial_rock_batch();
}

#[derive(Clone, Copy)]
pub struct CornerColors {
    pub center: Vector,
    pub a: Vector,
    pub negative_a: Vector,
    pub b: Vector,
    pub negative_b: Vector,
}

#[derive(Default)]
pub struct AsteroidBillboards {
    pub this: Weak<Self>,
    pub sphere_radius: Cell<f32>,
    pub sphere_distance: Cell<f32>,
    pub start_distance: Cell<f32>,
    pub rocks: RefCell<Vec<Rc<BillboardRock>>>,
    pub full_density_count: Cell<i32>,
    pub rock_count: Cell<i32>,
    pub zone: RefCell<Option<Rc<dyn UniverseZone>>>,
    pub field_share: Cell<f32>,
    pub shape: RefCell<Option<Rc<Shape>>>,
    pub min_size: Cell<f32>,
    pub max_size: Cell<f32>,
    pub fade_distance: Cell<f32>,
    pub fade_percent: Cell<f32>,
    pub up_axis: Cell<Vector>,
    pub full_alpha_depth: Cell<f32>,
    pub zero_alpha_depth: Cell<f32>,
    pub max_suns: i32,
    pub diffuse: Cell<Vector>,
    pub ambient: Cell<Vector>,
    pub color_shift: Cell<Vector>,
    pub ambient_intensity: Cell<f32>,
    pub density: Cell<f32>,
    pub distance_scale: Cell<f32>,
    pub loaded: Cell<bool>,
}

impl AsteroidBillboards {
    fn initial_rock_batch() -> Rc<VertexBatch> {
        VertexBatch::new()
    }
    pub fn rock_batch() -> Rc<VertexBatch> {
        ASTEROID_BILLBOARDS_ROCK_BATCH.with(Clone::clone)
    }
    pub const CORNER_LEAN: f32 = 1.0;
    pub const CORNER_WRAP: f32 = 0.5;
    pub const VIEW_ANGLE: f32 = 0.6108653;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            up_axis: Cell::new(Vector::new(0.0, 1.0, 0.0)),
            max_suns: 4,
            diffuse: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            ambient: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            color_shift: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            sphere_radius: Cell::new(2500.0),
            start_distance: Cell::new(1500.0),
            sphere_distance: Cell::new(4000.0),
            rocks: RefCell::new(Vec::new()),
            full_density_count: Cell::new(100),
            rock_count: Cell::new(100),
            zone: RefCell::new(None),
            field_share: Cell::new(1.0),
            shape: RefCell::new(None),
            min_size: Cell::new(500.0),
            max_size: Cell::new(100.0),
            fade_distance: Cell::new(700.0),
            fade_percent: Cell::new(0.3),
            full_alpha_depth: Cell::new(2000.0),
            zero_alpha_depth: Cell::new(1500.0),
            ambient_intensity: Cell::new(1.0),
            density: Cell::new(1.0),
            distance_scale: Cell::new(1.0),
            loaded: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {}
    pub fn random_bool() -> bool {
        GameRandom::next_single() > 0.5
    }
    pub fn corner_light(normal: Vector, axis: Vector, direction: Vector) -> f32 {
        let mut leaned = normal + axis * Self::CORNER_LEAN;
        leaned.normalize();
        let dot = Vector::dot(leaned, direction);
        if dot < -Self::CORNER_WRAP {
            return 0.0;
        }
        (dot + Self::CORNER_WRAP) / (Self::CORNER_WRAP + 1.0)
    }
    pub fn load(&self, ini: &mut IniReader, shapes: &Rc<dyn ShapeMap>) {
        self.fade_percent.set(0.3);
        self.loaded.set(true);
        while ini.read_value() {
            if ini.is_value("shape") {
                *self.shape.borrow_mut() = shapes.find_shape(Some(&ini.value()));
            } else if ini.is_value("count") {
                self.full_density_count
                    .set(FloatConversion::double_to_int(ini.get_number(0)));
            } else if ini.is_value("size") {
                self.min_size.set(ini.get_number(0) as f32);
                self.max_size.set(ini.get_number(1) as f32);
                if self.max_size.get() < self.min_size.get() {
                    self.min_size.swap(&self.max_size);
                }
            } else if ini.is_value("start_dist") {
                self.start_distance.set(ini.get_number(0) as f32);
            } else if ini.is_value("fade_dist_percent") {
                let value = ini.get_number(0) as f32;
                self.fade_percent.set(value.clamp(0.0, 1.0));
            } else if ini.is_value("ambient_intensity") {
                self.ambient_intensity.set(ini.get_number(0) as f32);
            } else if ini.is_value("color_shift") {
                self.color_shift.set(ini.get_vector());
            }
        }
    }
    pub fn build(&self) {
        if !self.loaded.get() {
            return;
        }
        self.rock_count.set(FloatConversion::float_to_int(
            self.full_density_count.get() as f32 * self.density.get(),
        ));
        if self.rock_count.get() <= 0 {
            Log::error(
                "Billboard rock count is not > 0  If we have no rocks to draw, this instance should not exist",
            );
            self.rocks.borrow_mut().clear();
            self.rock_count.set(0);
            return;
        }
        let rocks: Vec<Rc<BillboardRock>> = (0..self.rock_count.get())
            .map(|_| BillboardRock::new())
            .collect();
        let size_range = self.max_size.get() - self.min_size.get();
        let share = (1.0 / f64::from(self.rock_count.get())) as f32;
        for (rock_index, rock) in rocks.iter().enumerate() {
            rock.position.set(Vector::new(0.0, 0.0, 0.0));
            rock.size
                .set((GameRandom::next_single() * size_range + self.min_size.get()) * 0.5);
            rock.alpha.set(1.0);
            rock.shown.set(true);
            for flip in rock.flips.borrow_mut().iter_mut() {
                *flip = Self::random_bool();
            }
            rock.index_fraction.set(rock_index as f32 * share);
        }
        *self.rocks.borrow_mut() = rocks;
        if self.start_distance.get() > 0.0 {
            let distance = self.distance_scale.get() * self.start_distance.get();
            let tangent = f64::from(Self::VIEW_ANGLE).tan();
            self.sphere_radius
                .set((f64::from(distance) * tangent / (1.0 - tangent)) as f32);
            self.sphere_distance
                .set(self.sphere_radius.get() + distance);
            self.fade_distance
                .set(self.sphere_radius.get() * self.fade_percent.get());
        }
        let shape = self.shape.borrow().clone();
        if shape.is_some_and(|shape| !shape.get_pipeline_handle(0).is_live()) {
            *self.shape.borrow_mut() = None;
        }
    }
    pub fn in_range(&self, position: Vector) -> bool {
        let Some(zone) = self.zone.borrow().clone() else {
            return true;
        };
        let reach = (self.sphere_distance.get() + self.sphere_radius.get()) * 1.25;
        let mut offset = position - zone.get_position();
        let radius = zone.get_radius() + reach;
        let mut distance = offset.magnitude_squared();
        if distance > radius * radius {
            return false;
        }
        distance = distance.sqrt();
        offset *= 1.0 / distance;
        distance - zone.get_edge_distance(offset) <= reach
    }
    pub fn light_corners(
        &self,
        position: Vector,
        normal: Vector,
        axis_b: Vector,
        axis_a: Vector,
    ) -> CornerColors {
        let mut lights: Vec<Option<Rc<dyn EngineLight>>> =
            vec![None; GameLightBase::MAX_NEARBY_LIGHTS as usize];
        let light_count = GameLightBase::find_near(
            &mut lights,
            GameLightBase::MAX_NEARBY_LIGHTS,
            position,
            100.0,
            false,
        );
        let mut rgb = [0u8; 3];
        EngineLightBase::get_ambient(&mut rgb);
        let mut color_a = Vector::new(f32::from(rgb[0]), f32::from(rgb[1]), f32::from(rgb[2]));
        color_a *= self.ambient_intensity.get() / 255.0;
        color_a = ColorMath::modulate(color_a, self.ambient.get());
        color_a = ColorMath::modulate(color_a, self.color_shift.get());
        let mut color_negative_b = color_a;
        let mut color_b = color_a;
        let mut color_negative_a = color_a;
        let mut center_color = color_a;

        let mut sun_count = 0;
        let mut light_index = 0;
        while light_index < light_count && sun_count < self.max_suns {
            let sun = Required::require(lights[light_index as usize].as_ref());
            light_index += 1;
            if sun.engine_light_base().r#type.get() != LightType::Directional {
                continue;
            }
            let mut direction = Vector::default();
            let mut color = Vector::default();
            let mut light = Vector::new(0.0, 0.0, 0.0);
            sun.illuminate(position, &mut direction, &mut light, &mut color);
            color = ColorMath::modulate(color, self.diffuse.get());
            color_a += light;
            color_a += color * Self::corner_light(normal, axis_a, direction);
            color_negative_a += light;
            color_negative_a += color * Self::corner_light(normal, -axis_a, direction);
            color_b += light;
            color_b += color * Self::corner_light(normal, axis_b, direction);
            color_negative_b += light;
            color_negative_b += color * Self::corner_light(normal, -axis_b, direction);
            center_color += light;
            center_color +=
                color * Self::corner_light(normal, Vector::new(0.0, 0.0, 0.0), direction);
            sun_count += 1;
        }
        ColorMath::saturate(&mut color_a);
        ColorMath::saturate(&mut color_negative_a);
        ColorMath::saturate(&mut color_b);
        ColorMath::saturate(&mut color_negative_b);
        ColorMath::saturate(&mut center_color);
        CornerColors {
            center: center_color,
            a: color_a,
            negative_a: color_negative_a,
            b: color_b,
            negative_b: color_negative_b,
        }
    }
    pub fn draw(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        exclusions: Option<&Rc<ExclusionAsteroidExclusionZoneManager>>,
        exclude_type: ExclusionExcludeObjectType,
    ) {
        let position = camera.position();
        let forward = -camera.orientation().get_k();
        let center = position + forward * self.sphere_distance.get();
        let right = SpaceMath::unit_vector(Vector::cross(forward, self.up_axis.get()));
        let up_axis = SpaceMath::unit_vector(Vector::cross(right, forward));
        self.up_axis.set(up_axis);

        let CornerColors {
            center: center_color,
            a: color_a,
            negative_a: color_negative_a,
            b: color_b,
            negative_b: color_negative_b,
        } = if ClientConfig::is_option_on(ConfigOption::Lighting) {
            self.light_corners(position, forward, up_axis, right)
        } else {
            let color = self.diffuse.get();
            CornerColors {
                center: color,
                a: color,
                negative_a: color,
                b: color,
                negative_b: color,
            }
        };

        let corner_color = |rock: &BillboardRock| {
            let flips = rock.flips.borrow();
            match i32::from(flips[0]) + i32::from(flips[1]) * 2 {
                1 => color_negative_a,
                2 => color_b,
                3 => color_negative_b,
                _ => color_a,
            }
        };

        let Some(shape) = self.shape.borrow().clone() else {
            return;
        };

        let sphere_radius = self.sphere_radius.get();
        let sphere_distance = self.sphere_distance.get();
        let fade_percent = self.fade_percent.get();
        let full_alpha_depth = self.full_alpha_depth.get();
        let zero_alpha_depth = self.zero_alpha_depth.get();
        let sphere_radius_squared = f64::from(sphere_radius * sphere_radius);
        let cut = EngineCameraBase::from_render_camera(camera)
            .engine_camera_base()
            .cut
            .get();
        let fade_squared =
            f64::from(self.fade_distance.get()) * f64::from(self.fade_distance.get());
        let inverse_fade_squared = 1.0 / fade_squared;
        let fade_start_squared = sphere_radius_squared - fade_squared;

        let pipeline = RenderHost::pipeline();
        let view = camera.inverse_transform();
        let texture = shape.get_pipeline_handle(0);
        let alpha_reference = {
            let mut pipeline = pipeline.borrow_mut();
            pipeline.set_model_view_transform(&view);
            pipeline.states().cull_mode = CullMode::None;
            let alpha_reference = pipeline.states().alpha_reference;
            pipeline.states().alpha_reference = 0x80;
            pipeline.set_texture(0, &texture);
            pipeline.stage(0).texture_coordinate_index = 0;
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            MaterialStates::vertex_color(pipeline.states());
            MaterialStates::unlit(pipeline.states(), false);
            alpha_reference
        };

        let zone = self.zone.borrow().clone();
        let place = |rock: &BillboardRock| {
            if zone
                .as_ref()
                .is_some_and(|zone| zone.get_immersion(rock.position.get()) == 0.0)
            {
                rock.shown.set(false);
                return false;
            }
            if let Some(exclusions) = exclusions {
                let mut share = -1.0f32;
                if exclusions.is_excluded_density(rock.position.get(), exclude_type, &mut share) {
                    rock.shown.set(false);
                    return false;
                }
                if rock.index_fraction.get()
                    > (if share > 0.0 {
                        share
                    } else {
                        self.field_share.get()
                    })
                {
                    rock.shown.set(false);
                }
            }
            true
        };

        let rocks = self.rocks.borrow().clone();
        let rock_batch = Self::rock_batch();
        let mut fading_count = 0;
        *rock_batch.pipeline.borrow_mut() = Some(pipeline.clone());
        if rock_batch.begin(self.rock_count.get() * 3) {
            for rock in &rocks[..self.rock_count.get() as usize] {
                let distance_squared;
                if cut {
                    rock.position
                        .set(center + RandomPoints::inside_sphere(sphere_radius));
                    rock.shown.set(true);
                    if !place(rock) {
                        continue;
                    }
                    distance_squared =
                        f64::from((rock.position.get() - center).magnitude_squared());
                } else {
                    distance_squared =
                        f64::from((rock.position.get() - center).magnitude_squared());
                    if distance_squared > sphere_radius_squared + 10.0 {
                        rock.shown.set(true);
                        rock.position
                            .set(center + RandomPoints::on_unit_sphere() * sphere_radius);
                        rock.alpha.set(0.0);
                        place(rock);
                        continue;
                    }
                }

                if !rock.shown.get() {
                    continue;
                }
                let depth = Vector::dot(forward, rock.position.get() - position);
                if depth > sphere_distance {
                    let narrowing =
                        1.0 - (sphere_radius - (depth - sphere_distance)) / sphere_radius;
                    let scale = if 1.0 < narrowing { 1.0 } else { narrowing };
                    let mut edge =
                        ((1.0 - fade_percent) * scale * 0.5 + fade_percent) * sphere_radius;
                    edge = edge * edge;
                    if distance_squared > sphere_radius_squared - f64::from(edge) {
                        rock.alpha.set(
                            ((sphere_radius_squared - distance_squared) / f64::from(edge)) as f32,
                        );
                    } else {
                        rock.alpha.set(1.0);
                    }
                } else if distance_squared > fade_start_squared {
                    rock.alpha.set(
                        ((sphere_radius_squared - distance_squared) * inverse_fade_squared) as f32,
                    );
                } else {
                    rock.alpha.set(1.0);
                }

                if rock.alpha.get() < 0.02 {
                    continue;
                }
                if depth < full_alpha_depth {
                    if depth < zero_alpha_depth {
                        rock.alpha.set(0.0);
                    } else {
                        rock.alpha.set(
                            rock.alpha.get()
                                * ((depth - zero_alpha_depth)
                                    / (full_alpha_depth - zero_alpha_depth)),
                        );
                    }
                }
                if rock.alpha.get() < 1.0 {
                    fading_count += 1;
                    continue;
                }
                self.draw_rock(rock, right, up_axis, corner_color(rock), center_color);
            }
            rock_batch.end();

            if fading_count > 0 {
                {
                    let mut pipeline = pipeline.borrow_mut();
                    pipeline.states().z_write_enable = false;
                    pipeline.states().alpha_reference = 5;
                    MaterialStates::unlit(pipeline.states(), true);
                }
                if rock_batch.begin(fading_count * 3) {
                    let mut drawn_count = 0;
                    for rock in &rocks[..self.rock_count.get() as usize] {
                        if !rock.shown.get() || rock.alpha.get() >= 1.0 || rock.alpha.get() <= 0.02
                        {
                            continue;
                        }
                        drawn_count += 1;
                        if drawn_count > fading_count {
                            Log::error("asteroid billboard render count mistake");
                        } else {
                            self.draw_rock(rock, right, up_axis, corner_color(rock), center_color);
                        }
                    }
                    rock_batch.end();
                }
            }
        }

        *rock_batch.pipeline.borrow_mut() = None;
        let mut pipeline = pipeline.borrow_mut();
        let states = pipeline.states();
        states.z_write_enable = true;
        states.cull_mode = CullMode::Clockwise;
        states.alpha_reference = alpha_reference;
        states.alpha_blend_enable = false;
        states.color_vertex = false;
        MaterialStates::lit(states, false);
    }
    pub fn draw_rock(
        &self,
        rock: &Rc<BillboardRock>,
        right: Vector,
        upward: Vector,
        color: Vector,
        center_color: Vector,
    ) {
        let rock_batch = Self::rock_batch();
        let flips = rock.flips.borrow();
        let position = rock.position.get();
        let horizontal = rock.size.get() * 2.0 * right;
        let vertical = rock.size.get() * 2.0 * upward;
        rock_batch.set_color(color.x, color.y, color.z, rock.alpha.get());

        let (first_u, first_v, second_u, second_v) =
            match i32::from(flips[0]) + i32::from(flips[1]) * 2 {
                0 => (0.0, 0.0, 1.0, 0.0),
                1 => (1.0, 0.0, 1.0, 1.0),
                2 => (1.0, 1.0, 0.0, 1.0),
                _ => (0.0, 1.0, 0.0, 0.0),
            };

        let side = if flips[2] { horizontal } else { vertical };
        let mut outward = if flips[2] { vertical } else { horizontal };
        if flips[3] {
            outward *= -1.0;
        }

        let first_corner = position - side;
        let second_corner = position + side;
        let tip = position + outward;
        rock_batch.set_texture_coordinates(first_u, first_v);
        rock_batch.vertex(first_corner.x, first_corner.y, first_corner.z);
        rock_batch.set_texture_coordinates(second_u, second_v);
        rock_batch.vertex(second_corner.x, second_corner.y, second_corner.z);
        rock_batch.set_color(
            center_color.x,
            center_color.y,
            center_color.z,
            rock.alpha.get(),
        );
        rock_batch.set_texture_coordinates(0.5, 0.5);
        rock_batch.vertex(tip.x, tip.y, tip.z);
    }
    pub fn set_range(&self, first: f32, second: f32) {
        self.full_alpha_depth
            .set(if first < second { second } else { first });
        self.zero_alpha_depth
            .set(if second < first { second } else { first });
    }
    pub fn set_lighting(&self, diffuse: Vector, ambient: Vector) {
        let mut diffuse = ColorMath::modulate(self.color_shift.get(), diffuse);
        let mut ambient = ambient;
        ColorMath::saturate(&mut diffuse);
        ColorMath::saturate(&mut ambient);
        self.diffuse.set(diffuse);
        self.ambient.set(ambient);
    }
    pub fn set_intensity(&self, intensity: f32) {
        self.density.set((1.0 - intensity) * 0.25 + intensity);
        let scale = intensity * intensity;
        self.distance_scale.set((1.0 - scale) * 0.75 + scale);
        self.build();
    }
}
