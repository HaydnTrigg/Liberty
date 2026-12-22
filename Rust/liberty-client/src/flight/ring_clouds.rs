use crate::common::EngineCameraBase;
use crate::common::LibraryTexture;
use crate::common::LibraryTextureBase;
use crate::common::OpenGl;
use crate::common::PipelineVertex;
use crate::common::Shape;
use crate::common::ShapeMap;
use crate::flight::AsteroidBillboards;
use crate::flight::CloudPuff;
use crate::flight::ColorMath;
use crate::flight::SpaceMath;
use crate::flight::SpaceRandom;
use crate::flight::VertexBatch;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::ExclusionNebulaExclusionZoneManager;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::RandomPoints;
use liberty_game::common::UniverseZoneImmersion;
use liberty_graphics::BlendFactor;
use liberty_graphics::CompareFunction;
use liberty_graphics::CullMode;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::PrimitiveType;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static RING_CLOUDS_DRAWN: RefCell<Vec<PipelineVertex>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct RingClouds {
    pub this: Weak<Self>,
    pub puffs: RefCell<Vec<Rc<CloudPuff>>>,
    pub puff_count: Cell<i32>,
    pub density: Cell<f32>,
    pub built_puff_count: Cell<i32>,
    pub target_shown_count: Cell<i32>,
    pub shown_count: Cell<i32>,
    pub puff_shapes: RefCell<Vec<Option<Rc<Shape>>>>,
    pub shape_weights: RefCell<Vec<f32>>,
    pub shape_count: Cell<i32>,
    pub up_axis: Cell<Vector>,
    pub colors: RefCell<Vec<Vector>>,
    pub lightning_color: Cell<Vector>,
    pub lightning_gap: Cell<f32>,
    pub lightning_duration: Cell<f32>,
    pub puff_radius: Cell<f32>,
    pub radius_scale: Cell<f32>,
    pub puff_drift: Cell<f32>,
    pub puff_max_alpha: Cell<f32>,
    pub center_distance: Cell<f32>,
    pub edge_distance: Cell<f32>,
    pub max_distance: Cell<f32>,
    pub owner: RefCell<Option<Rc<dyn UniverseZoneImmersion>>>,
    pub light_range: Cell<f32>,
    pub lightning_intensity: Cell<f32>,
    pub fog_fade: Cell<f32>,
    pub near_fade_distances: RefCell<Vec<f32>>,
    pub loaded: Cell<bool>,
    pub center: Cell<Vector>,
    pub spread: Cell<f32>,
    pub full_alpha_fog_amount: Cell<f32>,
    pub all_puffs_fog_amount: Cell<f32>,
    pub spawn_anywhere_fog_amount: Cell<f32>,
    pub disable_lightning_flash: Cell<bool>,
}

impl RingClouds {
    fn with_drawn<R>(f: impl FnOnce(&RefCell<Vec<PipelineVertex>>) -> R) -> R {
        RING_CLOUDS_DRAWN.with(f)
    }
    #[cfg(feature = "testing")]
    pub fn drawn_vertices() -> Vec<PipelineVertex> {
        Self::with_drawn(|drawn| drawn.borrow().clone())
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            density: Cell::new(1.0),
            radius_scale: Cell::new(1.0),
            puff_shapes: RefCell::new(vec![None; Shape::MAX_PUFF_SHAPES as usize]),
            shape_weights: RefCell::new(vec![0.0; Shape::MAX_PUFF_SHAPES as usize]),
            colors: RefCell::new(vec![Vector::default(); 2]),
            near_fade_distances: RefCell::new(vec![0.0; 2]),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn unload(&self) {
        if self.loaded.get() {
            self.release_puffs();
            self.puff_count.set(0);
            self.loaded.set(false);
        }
    }
    pub fn delete(&self) {
        self.unload();
    }
    pub fn load(&self, ini: &mut IniReader, shapes: &Rc<dyn ShapeMap>) {
        self.unload();
        self.disable_lightning_flash.set(false);
        let mut up_axis = Vector::new(1.0, 1.0, 0.0);
        up_axis.normalize();
        self.up_axis.set(up_axis);

        self.lightning_intensity.set(1.0);
        self.puff_radius.set(50.0);
        self.puff_max_alpha.set(0.75);
        self.lightning_duration.set(0.0);
        self.puff_drift.set(0.0);
        self.max_distance.set(1500.0);
        self.light_range.set(0.0);
        self.shape_count.set(0);
        self.shape_weights.borrow_mut().fill(1.0);
        *self.near_fade_distances.borrow_mut() = vec![50.0, 100.0];
        self.full_alpha_fog_amount.set(0.1);
        self.all_puffs_fog_amount.set(0.3);
        self.spawn_anywhere_fog_amount.set(0.3);

        let mut color_count = 0;
        while ini.read_value() {
            if ini.is_value("puff_count") {
                self.puff_count
                    .set(FloatConversion::double_to_int(ini.get_number(0)));
            } else if ini.is_value("puff_radius") {
                self.puff_radius.set(ini.get_number(0) as f32);
            } else if ini.is_value("puff_colora") || ini.is_value("puff_colorb") {
                if color_count < 2 {
                    let mut colors = self.colors.borrow_mut();
                    colors[color_count] = ini.get_vector() / 255.0;
                    if color_count == 0 {
                        colors[1] = colors[0];
                    }
                    color_count += 1;
                }
            } else if ini.is_value("puff_shape") {
                let shape_count = self.shape_count.get();
                if shape_count < Shape::MAX_PUFF_SHAPES {
                    let shape = shapes.find_shape(Some(&ini.value()));
                    if shape.is_none() {
                        Log::error(&format!(
                            "Texture Shape ({}) not found for [Clouds] in file ({})",
                            ini.value(),
                            ini.file_name()
                        ));
                    }
                    self.puff_shapes.borrow_mut()[shape_count as usize] = shape;
                    self.shape_count.set(shape_count + 1);
                }
            } else if ini.is_value("puff_weights") {
                for shape_index in 0..self.shape_count.get() {
                    self.shape_weights.borrow_mut()[shape_index as usize] =
                        ini.get_number(shape_index as u32) as f32;
                }
            } else if ini.is_value("puff_opacity") {
            } else if ini.is_value("puff_max_alpha") {
                self.puff_max_alpha.set(ini.get_number(0) as f32);
            } else if ini.is_value("puff_drift") {
                self.puff_drift.set(ini.get_number(0) as f32);
            } else if ini.is_value("lightning_shape") {
                for shape_index in 0..4 {
                    shapes.find_shape(Some(&ini.get_string(shape_index)));
                }
            } else if ini.is_value("lightning_color") {
                self.lightning_color.set(ini.get_vector() / 255.0);
            } else if ini.is_value("lightning_gap") {
                self.lightning_gap.set(ini.get_number(0) as f32);
            } else if ini.is_value("lightning_duration") {
                self.lightning_duration.set(ini.get_number(0) as f32);
            } else if ini.is_value("llight_range") {
                self.light_range.set(ini.get_number(0) as f32);
            } else if ini.is_value("lightning_intensity") {
                self.lightning_intensity.set(ini.get_number(0) as f32);
            } else if ini.is_value("max_distance") {
                self.max_distance.set(ini.get_number(0) as f32);
            } else if ini.is_value("near_fade_distance") {
                let mut near_fade_distances = self.near_fade_distances.borrow_mut();
                near_fade_distances[0] = ini.get_number(0) as f32;
                near_fade_distances[1] = ini.get_number(1) as f32;
                if near_fade_distances[1] < near_fade_distances[0] {
                    Log::warning("near_fade_distances are flipped");
                    near_fade_distances.swap(0, 1);
                }
            } else if ini.is_value("disable_lightning_flash") {
                self.disable_lightning_flash
                    .set(FloatConversion::double_to_int(ini.get_number(0)) != 0);
            }
        }
        self.loaded.set(true);

        {
            let mut shape_weights = self.shape_weights.borrow_mut();
            let shape_weights = &mut shape_weights[..self.shape_count.get() as usize];
            let mut sum = 0.0f32;
            for weight in shape_weights.iter() {
                sum += *weight;
            }
            for weight in shape_weights.iter_mut() {
                *weight *= 1.0 / sum;
            }
        }
        self.built_puff_count.set(self.puff_count.get());
        self.target_shown_count.set(self.puff_count.get());
        self.spread
            .set(self.max_distance.get() * 0.5 + self.puff_radius.get());
        self.build();

        let near_fade_distance = self.near_fade_distances.borrow()[0];
        if near_fade_distance > 0.0 {
            let spread = self.spread.get();
            let tangent = f64::from(AsteroidBillboards::VIEW_ANGLE).tan();
            let farthest =
                (f64::from(spread * 0.8) / tangent - f64::from(near_fade_distance)) as f32;
            let reach = (tangent * f64::from(near_fade_distance)
                + f64::from(self.puff_radius.get() * 1.2)) as f32
                * 1.25;
            let mut distance = if reach > spread {
                farthest
            } else {
                (spread * spread - reach * reach).sqrt()
            };
            distance = if farthest < distance {
                farthest
            } else {
                distance
            };
            let edge = distance + near_fade_distance - spread;
            self.edge_distance.set(if edge < 0.0 { 0.0 } else { edge });
        } else {
            self.edge_distance.set(0.0);
        }
    }
    fn is_hidden(
        exclusions: Option<&Rc<ExclusionNebulaExclusionZoneManager>>,
        position: Vector,
    ) -> bool {
        let mut zone = None;
        let mut immersion = -1.0f32;
        exclusions.is_some_and(|exclusions| {
            exclusions.is_in_exclusion_zone(position, &mut zone, &mut immersion, true)
        }) && immersion > 0.9
    }
    pub fn build(&self) {
        if !self.loaded.get() {
            return;
        }
        self.built_puff_count.set(FloatConversion::float_to_int(
            self.puff_count.get() as f32 * self.density.get() + 0.5,
        ));
        let colors = self.colors.borrow();
        let shape_weights = self.shape_weights.borrow();
        let mut puffs = Vec::new();
        for _ in 0..self.built_puff_count.get() {
            let puff = CloudPuff::new();
            puff.init(
                RandomPoints::inside_sphere(self.spread.get()),
                self.puff_radius.get() * self.radius_scale.get(),
                colors[0],
                colors[1],
                &shape_weights,
                self.shape_count.get(),
            );
            puff.drift
                .set(RandomPoints::inside_sphere(self.puff_drift.get()));
            if self.lightning_duration.get() > 0.0 {
                puff.flash_time.set(
                    ((f64::from(-0.8f32) - SpaceRandom::next_fraction() * f64::from(0.7f32))
                        * f64::from(self.lightning_gap.get())) as f32,
                );
            } else {
                puff.flash_time.set(-1.0);
            }
            puff.placed.set(true);
            puffs.push(puff);
        }
        *self.puffs.borrow_mut() = puffs;
    }
    pub fn release_puffs(&self) {
        self.puffs.borrow_mut().clear();
    }
    pub fn update(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        delta_time: f32,
        fog_amount: f32,
        exclusions: Option<&Rc<ExclusionNebulaExclusionZoneManager>>,
    ) {
        if !self.loaded.get() {
            return;
        }

        let built_puff_count = self.built_puff_count.get();
        let wanted = FloatConversion::float_to_int(
            fog_amount / self.all_puffs_fog_amount.get() * built_puff_count as f32,
        );
        self.target_shown_count.set(if built_puff_count < wanted {
            built_puff_count
        } else if wanted < 0 {
            0
        } else {
            wanted
        });

        if fog_amount > self.full_alpha_fog_amount.get() {
            self.fog_fade.set(1.0);
        } else if fog_amount <= 0.0 {
            self.fog_fade.set(0.0);
        } else {
            self.fog_fade
                .set(fog_amount / self.full_alpha_fog_amount.get());
        }

        let spread = self.spread.get();
        self.center_distance.set(self.edge_distance.get() + spread);
        let keep_distance_squared = spread * spread * 1.02;
        let view = Transform::new(camera.orientation(), camera.position());
        let center = view.rotate_translate(Vector::new(0.0, 0.0, -self.center_distance.get()));
        self.center.set(center);

        let mut puffs = self.puffs.borrow().clone();
        let mut shown_count = 0;
        for puff in &puffs {
            if self.fog_fade.get() <= 0.0 {
                puff.placed.set(false);
                puff.hidden.set(true);
            }
            if puff.placed.get() {
                if (center - puff.position.get()).magnitude_squared() > keep_distance_squared {
                    puff.placed.set(false);
                    puff.hidden.set(true);
                } else {
                    shown_count += 1;
                }
            }
        }

        loop {
            let mut swaps = 0;
            for puff_index in 1..puffs.len() {
                if puffs[puff_index - 1].depth.get() < puffs[puff_index].depth.get() {
                    puffs.swap(puff_index - 1, puff_index);
                    swaps += 1;
                }
            }
            if swaps == 0 {
                break;
            }
        }
        *self.puffs.borrow_mut() = puffs.clone();

        let owner = self.owner.borrow().clone();
        let lightning_duration = self.lightning_duration.get();
        for puff in &puffs {
            if !puff.placed.get() && shown_count < self.target_shown_count.get() {
                puff.position
                    .set(spread * RandomPoints::on_unit_sphere() + center);
                puff.drift
                    .set(RandomPoints::inside_sphere(self.puff_drift.get()));
                if fog_amount >= self.spawn_anywhere_fog_amount.get()
                    || owner
                        .as_ref()
                        .is_some_and(|owner| owner.get_immersion(puff.position.get()) > 0.0)
                {
                    shown_count += 1;
                    puff.placed.set(true);
                    puff.hidden
                        .set(Self::is_hidden(exclusions, puff.position.get()));
                }
            }

            if !puff.placed.get() || puff.hidden.get() {
                continue;
            }
            if lightning_duration > 0.0 {
                let flashing = puff.flash_time.get() >= 0.0;
                puff.flash_time.set(puff.flash_time.get() + delta_time);
                if flashing {
                    if puff.flash_time.get() > lightning_duration {
                        puff.flash_time
                            .set(SpaceRandom::range(-0.8, -1.5) * self.lightning_gap.get());
                    }
                } else if puff.flash_time.get() >= 0.0 {
                    puff.flash_position.set(puff.position.get());
                    let look =
                        OrientationMatrices::look(puff.flash_position.get() - camera.position());
                    let angle =
                        (SpaceRandom::next_fraction() * f64::from(2.0 * MathConstants::PI)) as f32;
                    let mut flash_up = look * Vector::new(angle.cos(), angle.sin(), 0.0);
                    flash_up.resize(5.0);
                    puff.flash_up.set(flash_up);
                    SpaceRandom::next_fraction();
                }
                if puff.flash_time.get() >= 0.0 {
                    let scale = SpaceRandom::next_fraction();
                    puff.flash_brightness
                        .set((SpaceRandom::next_fraction() * scale) as f32);
                }
            }
            puff.position
                .set(puff.position.get() + delta_time * puff.drift.get());
        }
        self.shown_count.set(shown_count);
    }
    pub fn place_puffs(&self, exclusions: Option<&Rc<ExclusionNebulaExclusionZoneManager>>) {
        let puffs = self.puffs.borrow().clone();
        let owner = self.owner.borrow().clone();
        for (puff_index, puff) in puffs.iter().enumerate() {
            if puff_index as i32 >= self.target_shown_count.get() {
                puff.placed.set(false);
                puff.hidden.set(true);
                continue;
            }
            puff.position
                .set(self.center.get() + RandomPoints::inside_sphere(self.spread.get()));
            puff.drift
                .set(RandomPoints::inside_sphere(self.puff_drift.get()));
            if owner
                .as_ref()
                .is_some_and(|owner| owner.get_immersion(puff.position.get()) > 0.0)
            {
                puff.placed.set(true);
                puff.hidden
                    .set(Self::is_hidden(exclusions, puff.position.get()));
            } else {
                puff.placed.set(false);
                puff.hidden.set(true);
            }
        }
    }
    pub fn draw(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        exclusions: Option<&Rc<ExclusionNebulaExclusionZoneManager>>,
    ) {
        if EngineCameraBase::from_render_camera(camera)
            .engine_camera_base()
            .cut
            .get()
        {
            self.place_puffs(exclusions);
        }
        let puff_shapes = self.puff_shapes.borrow().clone();
        let Some(first) = puff_shapes[0]
            .clone()
            .filter(|_| self.loaded.get() && self.shown_count.get() != 0)
        else {
            return;
        };

        let view = Transform::new(camera.orientation(), camera.position());
        let forward = view.rotate(Vector::new(0.0, 0.0, 1.0));
        let side = Vector::cross(self.up_axis.get(), forward);
        self.up_axis
            .set(SpaceMath::unit_vector(Vector::cross(forward, side)));

        let center_distance = self.center_distance.get();
        let fade_start = center_distance * 0.8;
        let puffs = self.puffs.borrow().clone();
        let vertex_count = self.built_puff_count.get() as usize * 6;
        let mut written_vertex_count = 0;
        let mut drawn = Self::with_drawn(|drawn| std::mem::take(&mut *drawn.borrow_mut()));
        if drawn.len() < vertex_count {
            drawn = vec![PipelineVertex::default(); vertex_count];
        }

        let alpha_texture = LibraryTextureBase::query_alpha(&first.library_texture_rc());

        let pipeline = RenderHost::pipeline();
        let (lighting, cull_mode) = {
            let mut pipeline = pipeline.borrow_mut();
            let states = pipeline.states();
            MaterialStates::vertex_color(states);
            let lighting = std::mem::replace(&mut states.lighting, false);
            let cull_mode = std::mem::replace(&mut states.cull_mode, CullMode::None);
            states.z_enable = true;
            states.z_write_enable = false;
            states.alpha_blend_enable = true;
            (lighting, cull_mode)
        };
        OpenGl::world_transform(None, Transform::identity());
        let texture = first.get_pipeline_handle(0);
        let alpha_reference = {
            let mut pipeline = pipeline.borrow_mut();
            let states = pipeline.states();
            if alpha_texture {
                states.source_blend = BlendFactor::SourceAlpha;
                states.destination_blend = BlendFactor::InverseSourceAlpha;
            } else {
                states.source_blend = BlendFactor::One;
                states.destination_blend = BlendFactor::InverseSourceColor;
            }
            pipeline.set_texture(0, &texture);
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            std::mem::replace(&mut pipeline.states().alpha_reference, 5)
        };

        let mut upward = Matrix3::transpose_multiply(view.orientation, self.up_axis.get());
        upward.z = 0.0;
        upward = SpaceMath::unit_vector(upward);
        let right = SpaceMath::unit_vector(Vector::cross(upward, Vector::new(0.0, 0.0, 1.0)));

        let spread = self.spread.get();
        let near_fade_distances = self.near_fade_distances.borrow().clone();
        let outer_squared = spread * spread;
        let inner_radius = spread * 0.7;
        let inner_squared = inner_radius * inner_radius;
        let fade_scale = 1.0 / (outer_squared - inner_squared);
        let near_scale = 1.0 / (near_fade_distances[1] - near_fade_distances[0]);
        for puff in &puffs {
            let mut alpha = self.puff_max_alpha.get() * self.fog_fade.get();
            if !puff.placed.get() || puff.hidden.get() {
                continue;
            }

            let position = view.inverse_rotate_translate(puff.position.get());
            let depth = -position.z;
            puff.depth.set(depth);
            if depth <= near_fade_distances[0] {
                continue;
            }
            if depth > fade_start {
                let distance =
                    (Vector::new(0.0, 0.0, -center_distance) - position).magnitude_squared();
                if distance > outer_squared {
                    continue;
                }
                if distance > inner_squared {
                    alpha = (outer_squared - distance) * alpha * fade_scale;
                }
            }
            if f64::from(alpha) < 0.02 {
                continue;
            }

            let mut fade = alpha;
            if depth < near_fade_distances[1] {
                fade = (depth - near_fade_distances[0]) * alpha * near_scale;
            }
            if f64::from(fade) < 0.02 {
                continue;
            }

            let mut color = puff.color.get();
            if !self.disable_lightning_flash.get()
                && self.lightning_intensity.get() > 0.0
                && puff.flash_time.get() >= 0.0
            {
                color += self.lightning_color.get()
                    * puff.flash_brightness.get()
                    * self.lightning_intensity.get();
                ColorMath::saturate(&mut color);
            }
            let diffuse = if alpha_texture {
                VertexBatch::pack_argb(color.x, color.y, color.z, fade)
            } else {
                VertexBatch::pack_argb(color.x * fade, color.y * fade, color.z * fade, 1.0)
            };

            let Some(shape) = &puff_shapes[puff.shape.get() as usize] else {
                continue;
            };

            let up_extent = upward * puff.size.get();
            let right_extent = right * puff.size.get();
            let (u0, v0, u1, v1) = (
                shape.u0.get(),
                shape.v0.get(),
                shape.u1.get(),
                shape.v1.get(),
            );
            let corners = [
                (position - right_extent - up_extent, u0, v0),
                (position + right_extent - up_extent, u1, v0),
                (position + right_extent + up_extent, u1, v1),
                (position + right_extent + up_extent, u1, v1),
                (position - right_extent + up_extent, u0, v1),
                (position - right_extent - up_extent, u0, v0),
            ];
            for (corner, u, v) in corners {
                drawn[written_vertex_count] = PipelineVertex::new(corner, diffuse, u, v);
                written_vertex_count += 1;
            }
        }

        let mut pipeline = pipeline.borrow_mut();
        pipeline.draw::<PipelineVertex>(
            PrimitiveType::TriangleList,
            PipelineVertex::FORMAT,
            &drawn,
            written_vertex_count as u32,
        );
        Self::with_drawn(|cell| *cell.borrow_mut() = drawn);
        let states = pipeline.states();
        states.alpha_function = CompareFunction::Greater;
        states.alpha_reference = alpha_reference;
        states.lighting = lighting;
        states.cull_mode = cull_mode;
        states.color_vertex = false;
        states.z_write_enable = true;
        states.alpha_blend_enable = false;
    }
    pub fn set_intensity(&self, intensity: f32) {
        self.release_puffs();
        self.apply_intensity(intensity);
        self.build();
    }
    pub fn apply_intensity(&self, intensity: f32) {
        let rest = 1.0 - intensity;
        self.density.set(rest * 0.5 + intensity);
        let scale = 1.0 - rest * rest;
        self.radius_scale.set((1.0 - scale) * 0.707 + scale);
    }
}
