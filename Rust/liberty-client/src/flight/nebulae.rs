use crate::common::EngineCameraBase;
use crate::common::EngineLightBase;
use crate::common::GlCapability;
use crate::common::LibraryTexture;
use crate::common::LibraryTextureBase;
use crate::common::ObjectHandle;
use crate::common::ObjectHandleBase;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Required;
use crate::common::Rgb;
use crate::common::Rgba;
use crate::common::Shape;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::flight::CurrentSystem;
use crate::flight::EffectInstance;
use crate::flight::GameLight;
use crate::flight::GameLightBase;
use crate::flight::NebulaLightning;
use crate::flight::PlanetaryRings;
use crate::flight::RingClouds;
use crate::flight::Space;
use crate::flight::SpaceMath;
use crate::flight::SpaceRandom;
use indexmap::IndexMap;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::ExclusionExclusionZoneManager;
use liberty_game::common::ExclusionNebulaExclusionZone;
use liberty_game::common::ExclusionNebulaExclusionZoneManager;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::NicknameId;
use liberty_game::common::Universe;
use liberty_game::common::UniverseZone;
use liberty_graphics::BlendFactor;
use liberty_graphics::CullMode;
use liberty_graphics::numerics::Vector4;
use liberty_platform::FloatConversion;
use liberty_platform::LightType;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::AppearanceColor;
use liberty_rendering::materials::AppearanceColorSlot;
use liberty_rendering::materials::IAppearanceColor;
use liberty_rendering::meshes::LodMode;
use liberty_rendering::meshes::RenderOptions;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NEBULAE_DETAIL: Cell<f32> = const { Cell::new(1.0) };
}

pub struct Nebulae;

impl Nebulae {
    pub fn static_detail() -> f32 {
        NEBULAE_DETAIL.with(Cell::get)
    }
    pub fn set_static_detail(value: f32) {
        NEBULAE_DETAIL.with(|cell| cell.set(value));
    }
    pub fn create() -> Rc<NebulaeNebula> {
        let nebula = NebulaeNebula::new();
        nebula.set_detail(Self::static_detail());
        nebula
    }
    pub fn destroy(nebula: Option<&Rc<NebulaeNebula>>) {
        if let Some(nebula) = nebula {
            nebula.delete();
        }
    }
    pub fn set_detail(value: f32) {
        Space::set_camera_cut();
        Self::set_static_detail(value);
        for nebula in CurrentSystem::get_nebulae() {
            nebula.set_detail(value);
        }
        PlanetaryRings::set_intensity(value);
    }
}

pub struct NebulaeNebula {
    pub this: Weak<Self>,
    pub shapes: Rc<dyn ShapeMap>,
    pub frame_time: Cell<f32>,
    pub zone: RefCell<Option<Rc<dyn UniverseZone>>>,
    pub zone_shell: Rc<NebulaeZoneShell>,
    pub exclusions: RefCell<Option<Rc<ExclusionNebulaExclusionZoneManager>>>,
    pub shell_models: RefCell<IndexMap<u32, Rc<NebulaeShellModel>>>,
    pub age: Cell<f32>,
    pub sort_timer: Cell<f32>,
    pub turn_timer: Cell<f32>,
    pub fill_shape: RefCell<Option<Rc<Shape>>>,
    pub puff_shapes: RefCell<Vec<Option<Rc<Shape>>>>,
    pub puff_shape_weights: RefCell<Vec<f32>>,
    pub shape_count: Cell<i32>,
    pub bit_radius: Cell<f32>,
    pub exterior_color: Cell<Vector>,
    pub opacity: Cell<f32>,
    pub detail_opacity: Cell<f32>,
    pub plane_slices: Cell<i32>,
    pub min_bits: Cell<i32>,
    pub max_bits: Cell<i32>,
    pub min_radius_scale: Cell<f32>,
    pub max_radius_scale: Cell<f32>,
    pub equator_bias: Cell<f32>,
    pub move_bit_percent: Cell<f32>,
    pub edge_fade: bool,
    pub puff_count: Cell<i32>,
    pub puffs: RefCell<Vec<Rc<NebulaePuff>>>,
    pub effect: Rc<EffectInstance>,
    pub clouds: RefCell<Vec<Rc<RingClouds>>>,
    pub lightning: Rc<NebulaLightning>,
    pub fog_flash_gap: Cell<f32>,
    pub fog_flash_duration: Cell<f32>,
    pub fog_flash_timer: Cell<f32>,
    pub fog_flash_tint: Cell<Vector>,
    pub fog_flash_intensity: Cell<f32>,
    pub fog_flashing: Cell<bool>,
    pub lightning_light: RefCell<Option<Rc<dyn GameLight>>>,
    pub light_gap: Cell<f32>,
    pub light_duration: Cell<f32>,
    pub light_timer: Cell<f32>,
    pub light_color: Cell<Vector>,
    pub light_intensity: Cell<f32>,
    pub light_flash_bonus: Cell<f32>,
    pub fog_amount: Cell<f32>,
    pub fog_distance: Cell<f32>,
    pub fog_near: Cell<f32>,
    pub fog_color: Cell<Vector>,
    pub fog_start: Cell<f32>,
    pub fade_distance: Cell<f32>,
    pub fog_drawn_full: Cell<bool>,
    pub min_far_clip: f32,
    pub loaded: Cell<bool>,
    pub sun_burnthrough_intensity: Cell<f32>,
    pub sun_burnthrough_scaler: Cell<f32>,
    pub has_ambient: Cell<bool>,
    pub ambient: Cell<Rgb>,
}

impl NebulaeNebula {
    pub const LOW_DETAIL_RADIUS: f32 = 0.707;
    pub const LOW_DETAIL_BITS: f32 = 0.35;
    pub const LOW_DETAIL_ALPHA: f32 = 0.5;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            shapes: ShapeMapBase::new_rc(),
            frame_time: Cell::new(0.0),
            zone: RefCell::new(None),
            zone_shell: NebulaeZoneShell::new(),
            exclusions: RefCell::new(None),
            shell_models: RefCell::new(IndexMap::new()),
            age: Cell::new(0.1),
            sort_timer: Cell::new(10.0),
            turn_timer: Cell::new(0.2),
            fill_shape: RefCell::new(None),
            puff_shapes: RefCell::new(vec![None; Shape::MAX_PUFF_SHAPES as usize]),
            puff_shape_weights: RefCell::new(vec![0.0; Shape::MAX_PUFF_SHAPES as usize]),
            shape_count: Cell::new(0),
            bit_radius: Cell::new(0.0),
            exterior_color: Cell::new(Vector::default()),
            opacity: Cell::new(0.0),
            detail_opacity: Cell::new(0.0),
            plane_slices: Cell::new(0),
            min_bits: Cell::new(4),
            max_bits: Cell::new(8),
            min_radius_scale: Cell::new(1.0),
            max_radius_scale: Cell::new(1.0),
            equator_bias: Cell::new(0.0),
            move_bit_percent: Cell::new(0.75),
            edge_fade: true,
            puff_count: Cell::new(0),
            puffs: RefCell::new(Vec::new()),
            effect: EffectInstance::new(),
            clouds: RefCell::new(Vec::new()),
            lightning: NebulaLightning::new(),
            fog_flash_gap: Cell::new(10.0),
            fog_flash_duration: Cell::new(0.5),
            fog_flash_timer: Cell::new(-1.0),
            fog_flash_tint: Cell::new(Vector::new(0.25, 0.25, 0.25)),
            fog_flash_intensity: Cell::new(1.0),
            fog_flashing: Cell::new(false),
            lightning_light: RefCell::new(None),
            light_gap: Cell::new(3.0),
            light_duration: Cell::new(0.5),
            light_timer: Cell::new(-1.0),
            light_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            light_intensity: Cell::new(0.25),
            light_flash_bonus: Cell::new(0.75),
            fog_amount: Cell::new(0.0),
            fog_distance: Cell::new(0.0),
            fog_near: Cell::new(0.0),
            fog_color: Cell::new(Vector::default()),
            fog_start: Cell::new(0.0),
            fade_distance: Cell::new(0.0),
            fog_drawn_full: Cell::new(false),
            min_far_clip: 5000.0,
            loaded: Cell::new(false),
            sun_burnthrough_intensity: Cell::new(0.5),
            sun_burnthrough_scaler: Cell::new(1.75),
            has_ambient: Cell::new(false),
            ambient: Cell::new(Rgb::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clip_color(color: &mut Vector) {
        color.x = if color.x < 1.0 { color.x } else { 1.0 };
        color.y = if color.y < 1.0 { color.y } else { 1.0 };
        color.z = if color.z < 1.0 { color.z } else { 1.0 };
    }
    pub fn light_off(light: &Rc<dyn GameLight>) {
        if light.engine_light_base().enabled.get() {
            light.disable();
        }
    }
    pub fn gl_blended_no_depth() {
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::depth_mask(false);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::enable(GlCapability::Blend);
    }
    pub fn gl_restore_depth() {
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::depth_mask(true);
        OpenGl::disable(GlCapability::Blend);
        OpenGl::enable(GlCapability::CullFace);
    }
    pub fn delete(&self) {
        self.unload();
        self.lightning.delete();
        self.effect.delete();
        self.shapes.clear();
    }
    fn read_exterior(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("bit_radius") {
                self.bit_radius.set(ini.get_float(0));
            } else if ini.is_value("color") {
                self.exterior_color.set(ini.get_vector() / 255.0);
            } else if ini.is_value("shape") {
                let shape_count = self.shape_count.get();
                if shape_count < Shape::MAX_PUFF_SHAPES {
                    self.puff_shapes.borrow_mut()[shape_count as usize] =
                        self.shapes.find_shape(Some(&ini.value()));
                    self.shape_count.set(shape_count + 1);
                }
            } else if ini.is_value("shape_weights") {
                for shape_index in 0..self.shape_count.get() {
                    self.puff_shape_weights.borrow_mut()[shape_index as usize] =
                        ini.get_float(shape_index as u32);
                }
            } else if ini.is_value("fill_shape") {
                *self.fill_shape.borrow_mut() = self.shapes.find_shape(Some(&ini.value()));
            } else if ini.is_value("plane_slices") {
                self.plane_slices
                    .set(FloatConversion::float_to_int(ini.get_float(0)));
            } else if ini.is_value("min_bits") {
                self.min_bits
                    .set(FloatConversion::float_to_int(ini.get_float(0)));
            } else if ini.is_value("max_bits") {
                self.max_bits
                    .set(FloatConversion::float_to_int(ini.get_float(0)));
            } else if ini.is_value("bit_radius_random_variation") {
                let mut variation = ini.get_float(0);
                variation = variation.clamp(0.0, 0.9999);
                self.min_radius_scale.set(1.0 - variation);
                self.max_radius_scale.set(variation + 1.0);
            } else if ini.is_value("equator_bias") {
                self.equator_bias.set(1.0 - ini.get_float(0));
            } else if ini.is_value("move_bit_percent") {
                self.move_bit_percent.set(ini.get_float(0));
            } else if ini.is_value("opacity") {
                self.opacity.set(ini.get_float(0));
                self.detail_opacity.set(ini.get_float(0));
            }
        }
    }
    fn read_exclusion_zones(&self, ini: &mut IniReader) {
        if self.exclusions.borrow().is_none() {
            *self.exclusions.borrow_mut() = Some(ExclusionNebulaExclusionZoneManager::new());
        }
        let exclusions = Required::require(self.exclusions.borrow().as_ref());
        let zone = self.zone.borrow().clone();

        let mut model: Option<Rc<NebulaeShellModel>> = None;
        let mut exclusion_count = 0;
        while ini.read_value() {
            if ini.is_value("exclusion") {
                let name = ini.value();
                if let Some(excluded) = Universe::get_zone_nickname(Some(&name)) {
                    exclusions.push_back(&excluded, zone.as_ref());
                    exclusion_count += 1;
                } else {
                    Log::error(&format!(
                        "AsteroidField linked to missing Exclusion Zone ({name})"
                    ));
                }
            } else if ini.is_value("fog_far") {
                if exclusion_count != 0 {
                    exclusions.back().fog_far.set(ini.get_float(0));
                }
            } else if ini.is_value("zone_shell") {
                model = None;
                if exclusion_count != 0 {
                    let last = exclusions.back();
                    let shell = ini.value();
                    last.set_zone_shell_name(Some(&shell));
                    model = self
                        .shell_models
                        .borrow()
                        .get(&NicknameId::create(Some(&shell)))
                        .cloned();
                    if model.is_none() {
                        let made = NebulaeShellModel::new();
                        if made.handle.load_model(Some(&shell), None) {
                            let instance =
                                made.handle.object_handle_base().instance.borrow().clone();
                            if let Some(instance) = instance {
                                instance.set_color_source(Some(made.clone()));
                            }
                            made.color.set(Vector::new(1.0, 1.0, 1.0));
                            self.shell_models
                                .borrow_mut()
                                .entry(last.zone_shell_name.get().id)
                                .or_insert_with(|| made.clone());
                            model = Some(made);
                        } else {
                            made.delete();
                        }
                    }
                }
            } else if ini.is_value("shell_scalar") {
                if let Some(model) = &model {
                    let scale = ini.get_float(0);
                    model.scale.set(if scale < 1.0 { 1.0 } else { scale });
                }
            } else if ini.is_value("max_alpha") {
                if let Some(model) = &model {
                    let max_alpha = ini.get_float(0);
                    model
                        .base_alpha
                        .set(if max_alpha > 1.0 { 1.0 } else { max_alpha });
                }
            } else if ini.is_value("exclusion_tint")
                && let Some(model) = &model
            {
                let mut tint = ini.get_vector() / 255.0;
                Self::clip_color(&mut tint);
                model.base_color.set(tint);
            }
        }
    }
    pub fn load(&self, file: &str, zone_name: &str) {
        if self.loaded.get() {
            self.unload();
        }
        *self.zone.borrow_mut() = Universe::get_zone_nickname(Some(zone_name));
        let Some(zone) = self.zone.borrow().clone() else {
            Log::error(&format!("Nebula linked to missing Zone ({zone_name})"));
            return;
        };
        zone.get_shape();

        self.detail_opacity.set(0.75);
        self.opacity.set(0.75);
        self.shape_count.set(0);
        self.puff_shape_weights.borrow_mut().fill(1.0);
        self.fog_distance.set(10000.0);
        self.fog_near.set(0.0);
        self.zone_shell.clear();
        self.fog_flash_timer.set(-1.0);
        self.plane_slices.set(1);

        let mut ini = IniReader::new();
        let path = DataFolder::path(file);
        if ini.open(&path) {
            while ini.read_header() {
                if ini.is_header("Exterior") {
                    self.read_exterior(&mut ini);
                } else if ini.is_header("Clouds") {
                    let cloud = RingClouds::new();
                    cloud.apply_intensity(Nebulae::static_detail());
                    cloud.load(&mut ini, &self.shapes);
                    *cloud.owner.borrow_mut() = Some(zone.universe_zone_immersion_rc());
                    self.clouds.borrow_mut().push(cloud);
                } else if ini.is_header("ObjectFog") {
                } else if ini.is_header("Fog") {
                    while ini.read_value() {
                        if ini.is_value("distance") {
                            self.fog_distance.set(ini.get_float(0));
                        } else if ini.is_value("near") {
                            self.fog_near.set(ini.get_float(0));
                        } else if ini.is_value("color") {
                            let mut fog_color = ini.get_vector() / 255.0;
                            Self::clip_color(&mut fog_color);
                            self.fog_color.set(fog_color);
                        }
                    }
                } else if ini.is_header("TexturePanels") {
                    while ini.read_value() {
                        if ini.is_value("file") {
                            self.shapes.load(&DataFolder::full_path(&ini.value()));
                        }
                    }
                } else if ini.is_header("Lightning") {
                    self.lightning.load(&mut ini);
                } else if ini.is_header("BackgroundLightning") {
                    while ini.read_value() {
                        if ini.is_value("gap") {
                            self.fog_flash_gap.set(ini.get_float(0));
                            self.fog_flash_timer.set(-self.fog_flash_gap.get());
                        } else if ini.is_value("duration") {
                            self.fog_flash_duration.set(ini.get_float(0));
                        } else if ini.is_value("color") {
                            self.fog_flash_tint.set(ini.get_vector() / 255.0);
                        } else if ini.is_value("intensity") {
                            self.fog_flash_intensity.set(ini.get_float(0));
                        }
                    }
                } else if ini.is_header("DynamicLightning") {
                    while ini.read_value() {
                        if ini.is_value("gap") {
                            self.light_gap.set(ini.get_float(0));
                        } else if ini.is_value("duration") {
                            self.light_duration.set(ini.get_float(0));
                        } else if ini.is_value("color") {
                            self.light_color.set(ini.get_vector() / 255.0);
                        } else if ini.is_value("ambient_intensity") {
                            self.light_intensity.set(ini.get_float(0));
                        } else if ini.is_value("intensity_increase") {
                            self.light_flash_bonus.set(ini.get_float(0));
                        }
                    }
                } else if ini.is_header("NebulaLight") {
                    while ini.read_value() {
                        if ini.is_value("ambient") {
                            self.has_ambient.set(true);
                            self.ambient.set(Rgb {
                                r: FloatConversion::float_to_int(ini.get_float(0)) as u8,
                                g: FloatConversion::float_to_int(ini.get_float(1)) as u8,
                                b: FloatConversion::float_to_int(ini.get_float(2)) as u8,
                            });
                        } else if ini.is_value("sun_burnthrough_intensity") {
                            self.sun_burnthrough_intensity.set(ini.get_float(0));
                        } else if ini.is_value("sun_burnthrough_scaler") {
                            self.sun_burnthrough_scaler.set(ini.get_float(0));
                        }
                    }
                } else if ini.is_header("Exclusion Zones") {
                    self.read_exclusion_zones(&mut ini);
                }
            }
        } else {
            Log::error(&format!("unable to open nebula file {path}"));
        }

        self.make_puffs();
        if self.light_duration.get() > 0.0 {
            let lightning_light: Rc<dyn GameLight> = GameLightBase::new_rc();
            lightning_light.set_type(LightType::Directional, false);
            lightning_light.set_position(Vector::new(0.0, 0.0, 0.0));
            lightning_light.set_color_color(Rgb {
                r: 255,
                g: 255,
                b: 255,
            });
            lightning_light.set_range(500000.0);
            if !lightning_light.enable() {
                lightning_light.release();
                *self.lightning_light.borrow_mut() = None;
                Log::warning("Could not create nebula light of range 500000");
            } else {
                Self::light_off(&lightning_light);
                *self.lightning_light.borrow_mut() = Some(lightning_light);
            }
        }
        self.loaded.set(true);
    }
    pub fn make_puffs(&self) {
        self.puffs.borrow_mut().clear();
        self.puff_count.set(0);
        let detail = Nebulae::static_detail();
        let zone = self.zone.borrow().clone();
        let shape_count = self.shape_count.get();
        let Some(zone) = zone
            .filter(|_| detail.partial_cmp(&0.05).is_none_or(Ordering::is_ge) && shape_count > 0)
        else {
            return;
        };

        let center = zone.get_position();
        let inverse = 1.0 - detail;
        let lod = 1.0 - inverse * inverse;
        let radius = ((1.0 - lod) * Self::LOW_DETAIL_RADIUS + lod) * self.bit_radius.get();
        let bit_scale = (1.0 - detail) * Self::LOW_DETAIL_BITS + detail;
        self.detail_opacity
            .set(((1.0 - lod) * Self::LOW_DETAIL_ALPHA + lod) * self.opacity.get());
        let max_ring_puffs =
            FloatConversion::float_to_int(self.max_bits.get() as f32 * bit_scale + 0.5);
        let min_ring_puffs =
            FloatConversion::float_to_int(self.min_bits.get() as f32 * bit_scale + 0.5);
        let plane_slices = self.plane_slices.get();
        if plane_slices <= 0 {
            return;
        }

        let weights = {
            let mut weights = self.puff_shape_weights.borrow_mut();
            let mut total = 0.0f32;
            for weight in &weights[..shape_count as usize] {
                total += *weight;
            }
            if total > 0.0 {
                for weight in &mut weights[..shape_count as usize] {
                    *weight *= 1.0 / total;
                }
            }
            weights.clone()
        };

        let middle = (plane_slices - 1) as f32 * 0.5;
        let ring_size = |slice: i32| {
            let slice_number = slice as f32;
            let toward_middle = if slice_number > middle {
                1.0 - (slice_number - middle) / middle
            } else {
                slice_number / middle
            };
            FloatConversion::double_to_int(
                ((1.0 - f64::from(toward_middle)) * f64::from(min_ring_puffs)
                    + f64::from(max_ring_puffs as f32 * toward_middle)
                    + 0.5)
                    .floor(),
            )
        };

        let ring_puff_total = if plane_slices == 1 {
            max_ring_puffs
        } else {
            (0..plane_slices).map(ring_size).sum()
        };

        self.puff_count.set(ring_puff_total + 2);
        let puffs: Vec<Rc<NebulaePuff>> = (0..self.puff_count.get())
            .map(|_| NebulaePuff::new())
            .collect();
        let puff_shapes = self.puff_shapes.borrow().clone();
        for puff in &puffs {
            puff.radius.set(
                SpaceRandom::range(self.min_radius_scale.get(), self.max_radius_scale.get())
                    * radius,
            );
            let roll = (SpaceRandom::next_fraction() * (2.0 * f64::from(MathConstants::PI))) as f32;
            puff.up_direction.set(Vector::new(
                f64::from(roll).sin() as f32,
                f64::from(roll).cos() as f32,
                0.0,
            ));
            let pick = SpaceRandom::next_fraction() as f32;
            *puff.shape.borrow_mut() = puff_shapes[shape_count as usize - 1].clone();
            let mut sum = 0.0f32;
            for shape_index in 0..shape_count as usize {
                sum += weights[shape_index];
                if pick < sum {
                    *puff.shape.borrow_mut() = puff_shapes[shape_index].clone();
                    break;
                }
            }
        }

        let place = |puff: &NebulaePuff, direction: Vector| {
            let mut position = zone.get_edge_point(center + direction) - center;
            position
                .resize(position.magnitude() - self.move_bit_percent.get() * self.bit_radius.get());
            puff.position.set(position);
        };
        let mut next_puff = 0usize;
        let mut offset = 0.0f32;
        for slice in 0..plane_slices {
            let ring_puff_count;
            if plane_slices == 1 {
                ring_puff_count = max_ring_puffs;
            } else {
                ring_puff_count = ring_size(slice);
                if slice as f32 > middle {
                    offset = MathConstants::PI / ring_puff_count as f32;
                }
            }
            let latitude = f64::from(
                ((slice as f32 + 1.0) / (plane_slices as f32 + 1.0) * 2.0 - 1.0)
                    * self.equator_bias.get(),
            )
            .acos();
            for ring_puff_index in 0..ring_puff_count {
                let angle = ((2.0 * f64::from(MathConstants::PI) * f64::from(ring_puff_index))
                    / f64::from(ring_puff_count))
                    + f64::from(offset);
                let direction = Vector::new(
                    (angle.cos() * latitude.sin()) as f32,
                    latitude.cos() as f32,
                    (angle.sin() * latitude.sin()) as f32,
                );
                place(&puffs[next_puff], direction);
                next_puff += 1;
            }
        }

        place(&puffs[next_puff], Vector::new(0.0, 1.0, 0.0));
        next_puff += 1;
        place(&puffs[next_puff], Vector::new(0.0, -1.0, 0.0));
        *self.puffs.borrow_mut() = puffs;
    }
    pub fn unload(&self) {
        if !self.loaded.get() {
            return;
        }

        self.shape_count.set(0);
        self.puffs.borrow_mut().clear();
        self.puff_count.set(0);

        let clouds = std::mem::take(&mut *self.clouds.borrow_mut());
        for cloud in clouds {
            cloud.delete();
        }

        let exclusions = self.exclusions.borrow_mut().take();
        if let Some(exclusions) = exclusions {
            exclusions.delete();
        }

        let shell_models = std::mem::take(&mut *self.shell_models.borrow_mut());
        for model in shell_models.values() {
            model.delete();
        }

        self.lightning.stop();
        self.effect.stop();
        let lightning_light = self.lightning_light.borrow_mut().take();
        if let Some(lightning_light) = lightning_light {
            Self::light_off(&lightning_light);
            lightning_light.release();
        }
        self.shapes.unload();
        *self.zone.borrow_mut() = None;
        self.loaded.set(false);
    }
    pub fn update(&self, camera: Option<&Rc<dyn IRenderCamera>>, seconds: f32) {
        let camera = camera.expect("Value cannot be null. (Parameter 'camera')");
        self.frame_time.set(seconds);

        let position = camera.position();
        let cut = EngineCameraBase::from_render_camera(camera)
            .engine_camera_base()
            .cut
            .get();
        if self.fog_amount.get() < 1.0 && (self.turn_timer.get() > 1.0 || cut) {
            self.turn_puffs(position);
            self.turn_timer.set(0.0);
        }
        let exclusions = self.exclusions.borrow().clone();
        if self.fog_amount.get() > 0.0
            && (cut || (self.age.get() > 0.25 && self.turn_timer.get() != 0.0))
            && let Some(exclusions) = &exclusions
        {
            exclusions.sort(position);
        }

        let zone = self.required_zone();
        let mut offset = position - zone.get_position();
        let distance = offset.magnitude();
        let depth_range = self.fog_distance.get() + self.fog_near.get();
        offset *= 1.0 / distance;
        let outside = distance - zone.get_edge_distance(offset);
        if outside > 0.0 {
            self.fog_amount.set(0.0);
        } else if -outside > depth_range {
            self.fog_amount.set(1.0);
        } else {
            self.fog_amount.set(-outside / depth_range);
        }

        if self.fog_amount.get() > 0.0 {
            self.fade_distance
                .set(self.fog_distance.get() + self.fog_near.get());
            self.fog_start.set(self.fog_near.get());
            let shell_zone = self.zone_shell.zone.borrow().clone();
            if let Some(shell_zone) = shell_zone {
                self.zone_shell
                    .immersion
                    .set(shell_zone.zone.get_immersion(position));
                if self.zone_shell.immersion.get() < 0.0001 {
                    self.zone_shell.clear();
                }
            }
            let mut shell_zone = self.zone_shell.zone.borrow().clone();
            if shell_zone.is_none()
                && let Some(exclusions) = &exclusions
            {
                let mut immersion = self.zone_shell.immersion.get();
                exclusions.is_in_exclusion_zone(position, &mut shell_zone, &mut immersion, true);
                self.zone_shell.immersion.set(immersion);
                *self.zone_shell.zone.borrow_mut() = shell_zone.clone();
                if let Some(shell_zone) = &shell_zone {
                    let found = self
                        .shell_models
                        .borrow()
                        .get(&shell_zone.zone_shell_name.get().id)
                        .cloned();
                    if let Some(found) = found {
                        self.zone_shell.has_model.set(true);
                        *self.zone_shell.model.borrow_mut() = Some(found);
                    }
                }
            }
            let immersion = self.zone_shell.immersion.get();
            if let Some(shell_zone) = shell_zone.filter(|_| immersion > 0.0) {
                let fog_far = shell_zone.fog_far.get();
                if fog_far > self.fog_start.get() {
                    self.fade_distance
                        .set((1.0 - immersion) * self.fade_distance.get() + fog_far * immersion);
                }
            }
        } else {
            self.fog_start.set(outside + self.fog_near.get());
            self.fade_distance
                .set(self.fog_start.get() + self.fog_distance.get());
            let lightning_light = self.lightning_light.borrow().clone();
            if let Some(lightning_light) = lightning_light {
                Self::light_off(&lightning_light);
            }
        }

        if outside < 300.0 {
            let clouds = self.clouds.borrow().clone();
            for cloud in &clouds {
                cloud.update(camera, seconds, self.fog_amount.get(), exclusions.as_ref());
            }
        }
        if self.fog_amount.get() >= 1.0 {
            self.update_lightning(position);
        }
        self.turn_timer.set(self.turn_timer.get() + seconds);
        self.age.set(self.age.get() + seconds);
        self.sort_timer.set(self.sort_timer.get() + seconds);
    }
    pub fn turn_puffs(&self, position: Vector) {
        let camera = position - self.required_zone().get_position();
        for puff in self.puffs.borrow().iter() {
            let mut direction = camera - puff.position.get();
            direction.normalize();
            if Vector::dot(direction, puff.up_direction.get()).abs() > 0.25 {
                let mut side = Vector::cross(direction, puff.up_direction.get());
                side.normalize();
                puff.up_direction.set(Vector::cross(side, direction));
            }
        }
    }
    pub fn draw_billboards(&self, position: Vector) {
        let Some(fill_shape) = self.fill_shape.borrow().clone() else {
            return;
        };
        let zone = self.required_zone();
        let size = zone.get_size();
        let center = zone.get_position();
        let orientation = zone.get_orientation();
        let mut axis;
        let other_axis;
        let radius;
        if size.x > size.z {
            axis = orientation.get_i();
            radius = size.x;
            other_axis = orientation.get_k();
        } else {
            axis = orientation.get_k();
            radius = size.z;
            other_axis = orientation.get_i();
        }
        let mut axis_j = orientation.get_j();
        let direction = SpaceMath::unit_vector(center - position);
        let unit = |value: f32| value.clamp(0.0, 1.0);

        let mut alpha = 1.0 - Vector::dot(direction, axis).abs();
        alpha = unit((alpha - 0.0001) / 0.0049);
        let mut side = SpaceMath::unit_vector(Vector::cross(direction, axis));
        side.resize(zone.get_edge_distance(side) * 1.15);
        axis *= radius * 1.15;

        let mut height_alpha = 1.0 - Vector::dot(axis_j, direction).abs();
        height_alpha = unit((height_alpha - 0.2) * 5.0);
        if height_alpha > 0.0 {
            let other_alpha = 1.0 - Vector::dot(other_axis, direction).abs();
            height_alpha = (other_alpha - 0.2) * height_alpha * 5.0;
            if height_alpha < 0.0 {
                height_alpha = 0.0;
            }
        }
        let mut height_side = SpaceMath::unit_vector(Vector::cross(direction, axis_j));
        height_side.resize(zone.get_edge_distance(height_side) * 1.15);
        axis_j *= size.y * 1.15;

        OpenGl::disable(GlCapability::Lighting);
        Self::gl_blended_no_depth();
        OpenGl::bind_texture(fill_shape.get_pipeline_handle(0));
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        OpenGl::begin(PrimitiveMode::Quads);
        let fog_color = self.fog_color.get();
        if alpha > 0.0 {
            OpenGl::color4f(fog_color.x, fog_color.y, fog_color.z, alpha);
            Self::draw_fill_quad(&fill_shape, center, side, axis);
        }
        if height_alpha > 0.0 {
            OpenGl::color4f(fog_color.x, fog_color.y, fog_color.z, height_alpha);
            Self::draw_fill_quad(&fill_shape, center, height_side, axis_j);
        }
        OpenGl::end();
        Self::gl_restore_depth();
    }
    fn draw_fill_quad(shape: &Rc<Shape>, center: Vector, side: Vector, axis: Vector) {
        OpenGl::tex_coord2f(shape.u0.get(), shape.v0.get());
        OpenGl::vertex3fv(center + side - axis);
        OpenGl::tex_coord2f(shape.u1.get(), shape.v0.get());
        OpenGl::vertex3fv(center + side + axis);
        OpenGl::tex_coord2f(shape.u1.get(), shape.v1.get());
        OpenGl::vertex3fv(center - side + axis);
        OpenGl::tex_coord2f(shape.u0.get(), shape.v1.get());
        OpenGl::vertex3fv(center - side - axis);
    }
    pub fn draw_puffs(&self, camera: &Rc<dyn IRenderCamera>) {
        let first = self.puff_shapes.borrow()[0].clone();
        let Some(shape) =
            first.filter(|_| self.puff_count.get() > 0 && self.fog_amount.get() < 1.0)
        else {
            return;
        };

        let view = Transform::new(camera.orientation(), camera.position());
        let eye = view.translation;
        let zone = self.required_zone();
        let center = zone.get_position();
        let local = view.inverse_rotate_translate(center);
        if camera.object_visibility(local, zone.get_radius()) < Visibility::PartiallyVisible {
            return;
        }

        let puffs = self.puffs.borrow().clone();
        if self.sort_timer.get() > 1.15 {
            loop {
                let mut swaps = 0;
                for pair in puffs.windows(2) {
                    let previous =
                        f64::from((center + pair[0].position.get() - eye).magnitude_squared());
                    let distance =
                        f64::from((center + pair[1].position.get() - eye).magnitude_squared());
                    if previous < distance && (previous - distance).abs() > 10.0 {
                        swaps += 1;
                        let saved = pair[0].clone_puff();
                        pair[0].copy_from(&pair[1]);
                        pair[1].copy_from(&saved);
                    }
                }
                if swaps == 0 {
                    break;
                }
            }
            self.sort_timer.set(0.0);
        }

        OpenGl::disable(GlCapability::Lighting);
        Self::gl_blended_no_depth();
        OpenGl::set_camera(Some(camera));
        OpenGl::bind_texture(shape.get_pipeline_handle(0));

        let alpha_texture = LibraryTextureBase::query_alpha(&shape.library_texture_rc());
        if alpha_texture {
            OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        } else {
            OpenGl::blend_function(BlendFactor::One, BlendFactor::One);
        }
        let alpha_reference = std::mem::replace(
            &mut RenderHost::pipeline().borrow_mut().states().alpha_reference,
            4,
        );

        let fog_amount = self.fog_amount.get();
        let mut puff_alpha = self.detail_opacity.get();
        if fog_amount > 0.5 {
            puff_alpha *= 1.0 - (fog_amount - 0.5) * 2.0;
        }

        let mut fade = 0.0f32;
        if fog_amount <= 0.0 {
            let distance = self.fog_start.get() - self.fog_near.get();
            if distance.partial_cmp(&7000.0).is_none_or(Ordering::is_ge) {
                fade = if distance < 10000.0 {
                    (1.0 - f64::from((10000.0 - distance) / 3000.0)) as f32
                } else {
                    1.0
                };
            }
        }

        let exterior_color = self.exterior_color.get();
        OpenGl::begin(PrimitiveMode::Quads);
        let mut look = eye - center;
        look.normalize();
        for puff in &puffs {
            let mut intensity = puff_alpha;
            let position = center + puff.position.get();
            let offset = position - eye;
            let depth = -view.inverse_rotate_translate(position).z;
            if depth <= 0.0 {
                continue;
            }
            if self.edge_fade || fade < 1.0 {
                let mut direction = puff.position.get();
                direction.normalize();
                let cosine = Vector::dot(direction, look);
                if self.edge_fade {
                    if cosine < 0.0 {
                        continue;
                    }
                    if cosine < 0.05 {
                        intensity = cosine * puff_alpha * 20.0;
                    }
                } else if cosine < 0.1 {
                    intensity = fade * puff_alpha;
                }
            }
            let radius = puff.radius.get();
            let mut side = Vector::cross(offset, puff.up_direction.get());
            side.resize(radius);
            let mut upward = Vector::cross(side, offset);
            upward.resize(radius);
            if depth < radius {
                intensity *= depth / radius;
            }
            let puff_shape = puff.shape.borrow().clone();
            let Some(puff_shape) =
                puff_shape.filter(|_| intensity.partial_cmp(&0.01).is_none_or(Ordering::is_ge))
            else {
                continue;
            };
            if alpha_texture {
                OpenGl::color4f(
                    exterior_color.x,
                    exterior_color.y,
                    exterior_color.z,
                    intensity,
                );
            } else {
                let scaled = exterior_color * intensity;
                OpenGl::color3f(scaled.x, scaled.y, scaled.z);
            }
            OpenGl::tex_coord2f(puff_shape.u0.get(), puff_shape.v0.get());
            OpenGl::vertex3fv(position + side + upward);
            OpenGl::tex_coord2f(puff_shape.u1.get(), puff_shape.v0.get());
            OpenGl::vertex3fv(position + side - upward);
            OpenGl::tex_coord2f(puff_shape.u1.get(), puff_shape.v1.get());
            OpenGl::vertex3fv(position - side - upward);
            OpenGl::tex_coord2f(puff_shape.u0.get(), puff_shape.v1.get());
            OpenGl::vertex3fv(position - side + upward);
        }
        OpenGl::end();
        RenderHost::pipeline().borrow_mut().states().alpha_reference = alpha_reference;
        Self::gl_restore_depth();
        self.effect.set_strength(1.0 - fog_amount);
    }
    pub fn draw_fog(&self, camera: &Rc<dyn IRenderCamera>) {
        if !self.loaded.get() {
            return;
        }

        let fog_amount = self.fog_amount.get();
        if fog_amount < 1.0 {
            self.fog_drawn_full.set(false);
        }
        if (fog_amount < 1.0 || !self.fog_drawn_full.get()) && fog_amount > 0.0 {
            if fog_amount >= 1.0 {
                self.fog_drawn_full.set(true);
            }
            OpenGl::ortho_camera(Some(camera));
            OpenGl::disable(GlCapability::Lighting);
            OpenGl::depth_mask(false);
            OpenGl::disable(GlCapability::DepthTest);
            OpenGl::disable(GlCapability::Texture2D);
            OpenGl::enable(GlCapability::Blend);
            OpenGl::disable(GlCapability::CullFace);
            OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
            OpenGl::begin(PrimitiveMode::Quads);
            let fog_color = self.fog_color.get();
            OpenGl::color4f(fog_color.x, fog_color.y, fog_color.z, fog_amount);
            let pane = camera.pane();
            let width = (pane.right - pane.left) as f32;
            let height = (pane.bottom - pane.top) as f32;
            OpenGl::vertex3f(0.0, 0.0, 0.0);
            OpenGl::vertex3f(width, 0.0, 0.0);
            OpenGl::vertex3f(width, height, 0.0);
            OpenGl::vertex3f(0.0, height, 0.0);
            OpenGl::end();
            OpenGl::depth_mask(true);
            OpenGl::enable(GlCapability::DepthTest);
            OpenGl::disable(GlCapability::Blend);
            OpenGl::enable(GlCapability::CullFace);
            OpenGl::perspective_camera(Some(camera));
        }
        if fog_amount > 0.0 {
            self.lightning.draw(camera);
        }
    }
    pub fn draw_exterior(&self, camera: &Rc<dyn IRenderCamera>) {
        if self.loaded.get() && self.fog_amount.get() < 1.0 {
            RenderHost::batcher().set_sorting(false);
            RenderHost::pipeline().borrow_mut().states().lighting = false;
            OpenGl::depth_mask(false);
            OpenGl::disable(GlCapability::DepthTest);
            EngineLightBase::disable_all();
            RenderHost::pipeline().borrow_mut().states().ambient = 0xFFFFFFFF;
            let view = Transform::new(camera.orientation(), camera.position());
            OpenGl::set_camera(Some(camera));
            self.draw_billboards(view.translation);
            RenderHost::batcher().set_sorting(true);
            RenderHost::pipeline().borrow_mut().states().lighting = true;
            OpenGl::depth_mask(true);
            OpenGl::enable(GlCapability::DepthTest);
        }
    }
    pub fn draw_interior(&self, camera: &Rc<dyn IRenderCamera>) {
        if self.loaded.get() {
            let fog_start = self.fog_start.get();
            let fog_distance = self.fog_distance.get();
            let fog_color = self.fog_color.get();
            let mut depth = (fog_start - self.fog_near.get()) * 20.0 / fog_distance;
            if depth < 0.0 {
                depth = 0.0;
            }
            OpenGl::set_fog(
                &[fog_color.x, fog_color.y, fog_color.z],
                fog_start,
                (depth + 1.0) * fog_distance + fog_start,
            );
            RenderHost::batcher().set_sorting(false);
            RenderHost::pipeline().borrow_mut().states().lighting = false;
            OpenGl::depth_mask(false);
            OpenGl::disable(GlCapability::DepthTest);
            EngineLightBase::disable_all();
            RenderHost::pipeline().borrow_mut().states().ambient = 0xFFFFFFFF;
            self.draw_puffs(camera);
            RenderHost::batcher().set_sorting(true);
            RenderHost::pipeline().borrow_mut().states().lighting = true;
            OpenGl::depth_mask(true);
            OpenGl::enable(GlCapability::DepthTest);
            OpenGl::disable(GlCapability::Fog);
        }
    }
    pub fn draw_zone_shell(&self, camera: &Rc<dyn IRenderCamera>) {
        if !self.loaded.get() || !self.zone_shell.has_model.get() {
            return;
        }

        RenderHost::batcher().set_sorting(false);
        RenderHost::pipeline().borrow_mut().states().lighting = false;
        EngineLightBase::disable_all();
        let old_ambient = std::mem::replace(
            &mut RenderHost::pipeline().borrow_mut().states().ambient,
            0xFFFFFFFF,
        );
        OpenGl::depth_mask(false);
        OpenGl::disable(GlCapability::Fog);

        let mut fade = (self.zone_shell.immersion.get() - 0.2) * 1.25;
        fade = fade.clamp(0.0, 1.0);
        let model = self.zone_shell.model();
        model.color.set(model.base_color.get());
        model.alpha.set(fade * model.base_alpha.get());

        let shell_zone = self.zone_shell.required_zone().zone.clone();
        let mut transform = Transform::identity();
        let scale = shell_zone.get_radius() * model.scale.get() * 0.001;
        transform.orientation.m00 = scale;
        transform.orientation.m11 = scale;
        transform.orientation.m22 = scale;
        transform = shell_zone.get_transform() * transform;
        let instance = model.handle.object_handle_base().instance.borrow().clone();
        if let Some(instance) = instance {
            instance.set_transform(transform);
            RenderHost::renderer().render_instance(
                &**camera,
                Some(&instance),
                1.0,
                RenderOptions {
                    skip_culling: true,
                    lod: LodMode::Relative,
                    ..Default::default()
                },
                None,
                None,
            );
        }

        RenderHost::batcher().set_sorting(true);
        {
            let pipeline = RenderHost::pipeline();
            let mut pipeline = pipeline.borrow_mut();
            let states = pipeline.states();
            states.cull_mode = CullMode::Clockwise;
            states.lighting = true;
            states.ambient = old_ambient;
        }
        OpenGl::depth_mask(true);
    }
    pub fn draw_clouds(&self, camera: &Rc<dyn IRenderCamera>) {
        if !self.loaded.get() {
            return;
        }

        RenderHost::batcher().set_sorting(false);
        RenderHost::pipeline().borrow_mut().states().lighting = false;
        EngineLightBase::disable_all();
        let old_ambient = std::mem::replace(
            &mut RenderHost::pipeline().borrow_mut().states().ambient,
            0xFFFFFFFF,
        );
        OpenGl::depth_mask(false);
        let fog_color = self.fog_color.get();
        OpenGl::set_fog(
            &[fog_color.x, fog_color.y, fog_color.z],
            self.fog_start.get(),
            self.fade_distance.get(),
        );
        RenderHost::pipeline().borrow_mut().states().cull_mode = CullMode::None;

        let clouds = self.clouds.borrow().clone();
        let exclusions = self.exclusions.borrow().clone();
        for cloud in &clouds {
            cloud.draw(camera, exclusions.as_ref());
        }

        RenderHost::batcher().set_sorting(true);
        {
            let pipeline = RenderHost::pipeline();
            let mut pipeline = pipeline.borrow_mut();
            let states = pipeline.states();
            states.cull_mode = CullMode::Clockwise;
            states.lighting = true;
            states.ambient = old_ambient;
        }
        OpenGl::depth_mask(true);
        OpenGl::disable(GlCapability::Fog);
    }
    pub fn get_immersion(&self, position: Vector) -> f32 {
        let zone = self.required_zone();
        let mut offset = position - zone.get_position();
        let radius = zone.get_radius();
        let mut distance = offset.magnitude_squared();
        if distance > radius * radius {
            return 0.0;
        }
        if distance < 0.1 {
            return 1.0;
        }
        distance = distance.sqrt();
        offset *= 1.0 / distance;
        let depth = zone.get_edge_distance(offset) - distance;
        if depth < 0.0 {
            return 0.0;
        }
        if depth > self.fog_distance.get() {
            return 1.0;
        }
        depth / self.fog_distance.get()
    }
    pub fn get_flashing_fog_color(&self) -> Vector {
        let fog_color = self.fog_color.get();
        if self.fog_flash_duration.get() <= 0.0 {
            return fog_color;
        }

        self.fog_flashing.set(false);
        let flashing = self.fog_flash_timer.get() > 0.0;
        self.fog_flash_timer
            .set(self.fog_flash_timer.get() + self.frame_time.get());
        if flashing {
            self.fog_flashing.set(true);
            if self.fog_flash_timer.get() > self.fog_flash_duration.get() {
                self.fog_flash_timer.set(
                    ((SpaceRandom::next_fraction() * f64::from(0.7f32) - 1.5)
                        * f64::from(self.fog_flash_gap.get())) as f32,
                );
            }
        } else if self.fog_flash_timer.get() > 0.0 {
            self.fog_flashing.set(true);
        }

        if !self.fog_flashing.get() {
            return fog_color;
        }

        let random = GameRandom::next_single();
        let mut flash = self.fog_flash_tint.get()
            * (GameRandom::next_single() * self.fog_flash_intensity.get() * random)
            + fog_color;
        Self::clip_color(&mut flash);
        flash
    }
    pub fn get_fog_end(&self, position: Vector) -> f32 {
        let fade_distance = self.fade_distance.get();
        let shell_zone = self.zone_shell.zone.borrow().clone();
        if let Some(shell_zone) = shell_zone {
            let immersion = shell_zone.zone.get_immersion(position);
            return (self.fog_near.get() + self.fog_distance.get()) * (1.0 - immersion)
                + immersion * fade_distance;
        }
        let nebula_immersion = self.get_immersion(position);
        if nebula_immersion < 1.0 {
            let mut square = nebula_immersion * nebula_immersion;
            if square < 0.0001 {
                square = 0.0001;
            }
            return fade_distance / square;
        }
        fade_distance
    }
    pub fn get_far_clip(&self) -> f32 {
        let mut clip = self.fade_distance.get() + 500.0;
        if clip < self.min_far_clip {
            clip = self.min_far_clip;
        }
        let shell_zone = self.zone_shell.zone.borrow().clone();
        if let Some(shell_zone) = shell_zone {
            let outer = shell_zone.zone.get_radius() * 2.0 + 500.0;
            return if clip > outer { clip } else { outer };
        }
        clip
    }
    pub fn get_ambient(&self) -> Option<Rgb> {
        self.has_ambient.get().then(|| self.ambient.get())
    }
    pub fn required_zone(&self) -> Rc<dyn UniverseZone> {
        self.zone.borrow().clone().expect("The nebula has no zone.")
    }
    pub fn update_lightning(&self, position: Vector) {
        let lightning_light = self.lightning_light.borrow().clone();
        let Some(lightning_light) = lightning_light.filter(|_| {
            self.light_duration
                .get()
                .partial_cmp(&0.0)
                .is_none_or(Ordering::is_gt)
        }) else {
            return;
        };

        lightning_light.set_position(position);
        let shining = self.light_timer.get() > 0.0;
        self.light_timer
            .set(self.light_timer.get() + self.frame_time.get());
        if shining {
            if self.light_timer.get() > self.light_duration.get() {
                self.light_timer.set(
                    ((SpaceRandom::next_fraction() * f64::from(0.7f32) - 1.5)
                        * f64::from(self.light_gap.get())) as f32,
                );
                let random_z = SpaceRandom::next_fraction();
                let random_y = SpaceRandom::next_fraction();
                let random_x = SpaceRandom::next_fraction();
                let mut direction = Vector::new(
                    (random_x * 2.0 - 1.0) as f32,
                    (random_y * 2.0 - 1.0) as f32,
                    (random_z * 2.0 - 1.0) as f32,
                );
                direction.normalize();
                lightning_light.set_direction(direction);
                Self::light_off(&lightning_light);
                return;
            }
        } else if self
            .light_timer
            .get()
            .partial_cmp(&0.0)
            .is_none_or(Ordering::is_le)
        {
            return;
        }

        let mut intensity = self.light_intensity.get();
        if self.fog_flashing.get() {
            intensity += self.light_flash_bonus.get();
        }
        let random = GameRandom::next_single();
        let mut flash = self.light_color.get() * (GameRandom::next_single() * random * intensity);
        Self::clip_color(&mut flash);
        lightning_light.set_color(Rgba::new_color(flash * 255.0));
        if !lightning_light.engine_light_base().enabled.get() {
            lightning_light.enable();
        }
    }
    pub fn set_detail(&self, detail: f32) {
        let clouds = self.clouds.borrow().clone();
        for cloud in &clouds {
            cloud.set_intensity(detail);
        }
        self.make_puffs();
    }
}

#[derive(Default)]
pub struct NebulaePuff {
    pub this: Weak<Self>,
    pub position: Cell<Vector>,
    pub radius: Cell<f32>,
    pub shape: RefCell<Option<Rc<Shape>>>,
    pub up_direction: Cell<Vector>,
}

impl NebulaePuff {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            radius: Cell::new(Default::default()),
            shape: RefCell::new(Default::default()),
            up_direction: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clone_puff(&self) -> Rc<NebulaePuff> {
        let copy = Self::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<NebulaePuff>) {
        self.position.set(other.position.get());
        self.radius.set(other.radius.get());
        let shape = other.shape.borrow().clone();
        *self.shape.borrow_mut() = shape;
        self.up_direction.set(other.up_direction.get());
    }
}

pub struct NebulaeShellModel {
    pub this: Weak<Self>,
    pub handle: Rc<dyn ObjectHandle>,
    pub color: Cell<Vector>,
    pub alpha: Cell<f32>,
    pub scale: Cell<f32>,
    pub base_alpha: Cell<f32>,
    pub base_color: Cell<Vector>,
}

impl NebulaeShellModel {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handle: ObjectHandleBase::new_rc(),
            color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            alpha: Cell::new(1.0),
            scale: Cell::new(1.0),
            base_alpha: Cell::new(1.0),
            base_color: Cell::new(Vector::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.handle.unload();
    }
}

impl IAppearanceColor for NebulaeShellModel {
    fn appearance_color(&self) -> AppearanceColor {
        let color = self.color.get();
        AppearanceColor::new(
            Vector4::new(color.x, color.y, color.z, 1.0),
            self.alpha.get(),
        )
    }
}

#[derive(Default)]
pub struct NebulaeZoneShell {
    pub this: Weak<Self>,
    pub zone: RefCell<Option<Rc<ExclusionNebulaExclusionZone>>>,
    pub immersion: Cell<f32>,
    pub has_model: Cell<bool>,
    pub model: RefCell<Option<Rc<NebulaeShellModel>>>,
}

impl NebulaeZoneShell {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        *self.zone.borrow_mut() = None;
        self.immersion.set(0.0);
        self.has_model.set(false);
        *self.model.borrow_mut() = None;
    }
    pub fn model(&self) -> Rc<NebulaeShellModel> {
        self.model
            .borrow()
            .clone()
            .expect("The zone shell has no model.")
    }
    pub fn required_zone(&self) -> Rc<ExclusionNebulaExclusionZone> {
        self.zone
            .borrow()
            .clone()
            .expect("The camera is in no exclusion zone.")
    }
}
