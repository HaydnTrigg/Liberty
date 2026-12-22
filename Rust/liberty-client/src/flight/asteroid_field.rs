use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::CameraDistances;
use crate::common::EngineCameraBase;
use crate::common::EngineLightBase;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::Rgb;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::flight::AsteroidBillboards;
use crate::flight::AsteroidFields;
use crate::flight::AsteroidRendering;
use crate::flight::CameraNebula;
use crate::flight::ClientAsteroidAsteroidCube;
use crate::flight::CurrentSystem;
use crate::flight::DynamicAsteroidManager;
use crate::flight::FieldVertex;
use crate::flight::NebulaView;
use crate::flight::NebulaeNebula;
use crate::flight::PieceGroup;
use indexmap::IndexMap;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::CommonAsteroids;
use liberty_game::common::CommonAsteroidsAsteroidField;
use liberty_game::common::ExclusionAsteroidExclusionZoneManager;
use liberty_game::common::ExclusionExcludeObjectType;
use liberty_game::common::ExclusionExclusionZoneManager;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::Universe;
use liberty_game::common::UniverseZone;
use liberty_graphics::BlendFactor;
use liberty_graphics::Material;
use liberty_graphics::PipelineVertexBuffer;
use liberty_graphics::VertexBufferDescription;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::PrimitiveType;
use liberty_rendering::PipelineExtensions;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialBase;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct AsteroidField {
    pub this: Weak<Self>,
    pub test_placement: Cell<bool>,
    pub common_field: RefCell<Option<Rc<CommonAsteroidsAsteroidField>>>,
    pub cubes: RefCell<IndexMap<u32, Rc<ClientAsteroidAsteroidCube>>>,
    pub zone: RefCell<Option<Rc<dyn UniverseZone>>>,
    pub cube_size: Cell<i32>,
    pub fill_distance: Cell<i32>,
    pub empty_cube_frequency: Cell<f32>,
    pub loaded: Cell<bool>,
    pub vertex_description: RefCell<VertexBufferDescription>,
    pub material: RefCell<Option<Rc<dyn MaterialBase>>>,
    pub vertices: RefCell<Option<Vec<FieldVertex>>>,
    vertex_buffer: RefCell<PipelineVertexBuffer>,
    pub indices: RefCell<Option<Vec<u16>>>,
    pub index_count: Cell<u32>,
    pub primitive_type: Cell<PrimitiveType>,
    pub diffuse_color: Cell<Vector>,
    pub ambient_color: Cell<Vector>,
    pub max_alpha: Cell<f32>,
    pub ambient_increase: Cell<Rgb>,
    pub contains_fog: Cell<bool>,
    pub nebula: RefCell<Option<Rc<NebulaeNebula>>>,
    pub exclusion_timer: Cell<f32>,
    pub exclusions: RefCell<Option<Rc<ExclusionAsteroidExclusionZoneManager>>>,
    pub shapes: Rc<dyn ShapeMap>,
    pub has_band: Cell<bool>,
    pub band: Rc<PieceGroup>,
    pub has_exclusion_bands: Cell<bool>,
    pub exclusion_bands: RefCell<Vec<Rc<PieceGroup>>>,
    pub exclusion_band_piece_count: Cell<i32>,
    pub has_billboards: Cell<bool>,
    pub billboards: Rc<AsteroidBillboards>,
    pub nebula_lookup_pending: Cell<bool>,
    pub managers: RefCell<Vec<Rc<DynamicAsteroidManager>>>,
    pub detail_scale: Cell<f32>,
    pub pieces_enabled: bool,
}

impl AsteroidField {
    pub const EXCLUSION_INTERVAL: f32 = 0.5;
    pub fn new() -> Rc<Self> {
        let common_field = CommonAsteroids::create_asteroid_field(CurrentSystem::get_id());
        if let Some(common_field) = &common_field {
            common_field.add_reference();
        } else {
            Log::error("no common asteroid field created for the client asteroid field");
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            test_placement: Cell::new(false),
            common_field: RefCell::new(common_field),
            cubes: RefCell::new(IndexMap::new()),
            zone: RefCell::new(None),
            cube_size: Cell::new(400),
            fill_distance: Cell::new(1200),
            empty_cube_frequency: Cell::new(0.0),
            loaded: Cell::new(false),
            vertex_description: RefCell::new(VertexBufferDescription::default()),
            material: RefCell::new(None),
            vertices: RefCell::new(None),
            vertex_buffer: RefCell::new(PipelineVertexBuffer::none()),
            indices: RefCell::new(None),
            index_count: Cell::new(0),
            primitive_type: Cell::new(PrimitiveType::default()),
            diffuse_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            ambient_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            max_alpha: Cell::new(1.0),
            ambient_increase: Cell::new(Rgb { r: 0, g: 0, b: 0 }),
            contains_fog: Cell::new(false),
            nebula: RefCell::new(None),
            exclusion_timer: Cell::new(100.0),
            exclusions: RefCell::new(None),
            shapes: ShapeMapBase::new_rc(),
            has_band: Cell::new(false),
            band: PieceGroup::new(),
            has_exclusion_bands: Cell::new(false),
            exclusion_bands: RefCell::new(Vec::new()),
            exclusion_band_piece_count: Cell::new(0),
            has_billboards: Cell::new(false),
            billboards: AsteroidBillboards::new(),
            nebula_lookup_pending: Cell::new(true),
            managers: RefCell::new(Vec::new()),
            detail_scale: Cell::new(1.0),
            pieces_enabled: true,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_zone(&self, zone: Option<Rc<dyn UniverseZone>>) {
        *self.zone.borrow_mut() = zone.clone();
        let common_field = self.common_field.borrow().clone();
        if let Some(common_field) = common_field {
            common_field.set_zone(zone);
        }
    }
    pub fn required_zone(&self) -> Rc<dyn UniverseZone> {
        self.zone
            .borrow()
            .clone()
            .expect("The asteroid field has no zone.")
    }
    pub fn cube_coordinate(coordinate: f32) -> i32 {
        FloatConversion::float_to_int(if coordinate > 0.0 {
            coordinate + 0.1
        } else {
            coordinate - 0.1
        })
    }
    pub fn widen(value: i32, low: &mut i32, high: &mut i32) {
        if value < *low {
            *low = value;
        } else if value > *high {
            *high = value;
        }
    }
    pub fn delete(&self) {
        let common_field = self.common_field.borrow_mut().take();
        if let Some(common_field) = common_field {
            common_field.release();
        }
        let material = self.material.borrow_mut().take();
        drop(material);
        *self.vertices.borrow_mut() = None;
        *self.indices.borrow_mut() = None;
        AsteroidRendering::release(&mut self.vertex_buffer.borrow_mut());
        self.shapes.unload();
        self.release_groups();
        *self.exclusions.borrow_mut() = None;

        self.billboards.delete();
        self.band.delete();
        let cubes: Vec<Rc<ClientAsteroidAsteroidCube>> =
            self.cubes.borrow().values().rev().cloned().collect();
        for cube in cubes {
            cube.delete();
        }
    }
    pub fn load(&self, file: Option<&str>) {
        let mut ini = IniReader::new();
        let path = DataFolder::path(file.unwrap_or(""));
        self.cube_size.set(250);
        self.empty_cube_frequency.set(0.0);
        let mut lod = 0;
        self.max_alpha.set(1.0);
        self.has_band.set(false);
        self.has_billboards.set(false);
        self.has_exclusion_bands.set(false);
        self.test_placement.set(false);
        let zone = self.zone.borrow().clone();
        if zone.is_none() {
            Log::error(&format!(
                "Asteroid field ({}) must be hooked up to a zone",
                file.unwrap_or("")
            ));
        }
        self.release_groups();

        if ini.open(&path) {
            self.loaded.set(true);
            let file_start = ini.position();
            while ini.read_header() {
                if ini.is_header("TexturePanels") {
                    while ini.read_value() {
                        if ini.is_value("file") {
                            self.shapes.load(&DataFolder::full_path(&ini.value()));
                        }
                    }
                } else if ini.is_header("Field") {
                    while ini.read_value() {
                        if ini.is_value("cube_size") {
                            self.cube_size
                                .set(FloatConversion::float_to_int(ini.get_float(0)));
                        } else if ini.is_value("fill_dist") {
                            self.fill_distance
                                .set(FloatConversion::float_to_int(ini.get_float(0)));
                        } else if ini.is_value("LOD") {
                            lod = FloatConversion::float_to_int(ini.get_float(0));
                        } else if ini.is_value("tint_field") {
                            let color = ini.get_vector() / 255.0;
                            self.diffuse_color.set(color);
                            self.ambient_color.set(color);
                        } else if ini.is_value("diffuse_color") {
                            self.diffuse_color.set(ini.get_vector() / 255.0);
                        } else if ini.is_value("ambient_color") {
                            self.ambient_color.set(ini.get_vector() / 255.0);
                        } else if ini.is_value("ambient_increase") {
                            self.ambient_increase.set(Rgb {
                                r: FloatConversion::float_to_int(ini.get_float(0)) as u8,
                                g: FloatConversion::float_to_int(ini.get_float(1)) as u8,
                                b: FloatConversion::float_to_int(ini.get_float(2)) as u8,
                            });
                        } else if ini.is_value("empty_cube_frequency") {
                            self.empty_cube_frequency.set(ini.get_float(0));
                        } else if ini.is_value("max_alpha") {
                            self.max_alpha.set(ini.get_float(0));
                        } else if ini.is_value("test_asteroid_placement") {
                            self.test_placement.set(true);
                        } else if ini.is_value("contains_fog_zone") {
                            self.contains_fog.set(true);
                        }
                    }
                } else if ini.is_header("Band") {
                    self.has_band.set(true);
                    self.band.load(&mut ini, &self.shapes);
                    self.band
                        .set_lighting(self.diffuse_color.get(), self.ambient_color.get());
                    self.band.set_color(self.ambient_increase_color());
                } else if ini.is_header("ExclusionBand") {
                    let state = ini.position();
                    let group = PieceGroup::new();
                    self.exclusion_bands.borrow_mut().push(group.clone());
                    group.load(&mut ini, &self.shapes);
                    ini.set_position(state);
                    while ini.read_value() {
                        if ini.is_value("zone") {
                            let name = ini.value();
                            let band_zone = Universe::get_zone_nickname(Some(&name));
                            if band_zone.is_none() {
                                Log::error(&format!(
                                    "Exband (exclusion zone band) linked to missing Zone ({name})"
                                ));
                            } else {
                                group.set_zone(band_zone);
                            }
                        }
                    }
                } else if ini.is_header("AsteroidBillboards") {
                    self.has_billboards.set(true);
                    self.billboards
                        .set_intensity(AsteroidFields::static_detail());
                    self.billboards.load(&mut ini, &self.shapes);
                    self.billboards
                        .set_lighting(self.diffuse_color.get(), self.ambient_color.get());
                } else if ini.is_header("DynamicAsteroids") {
                    let state = ini.position();
                    let manager = DynamicAsteroidManager::new(self.common_field.borrow().clone());
                    self.managers.borrow_mut().push(manager.clone());
                    manager.density.set(
                        (1.0 - AsteroidFields::static_detail()) * 0.5
                            + AsteroidFields::static_detail(),
                    );
                    manager.inverse_density.set(1.0 / manager.density.get());
                    manager.load(&mut ini);
                    ini.set_position(state);
                    let mut has_zone = false;
                    while ini.read_value() {
                        if ini.is_value("zone") {
                            let name = ini.value();
                            let manager_zone = Universe::get_zone_nickname(Some(&name));
                            if manager_zone.is_none() {
                                Log::error(&format!(
                                    "DynamicAsteroids, linked to missing Zone ({name})"
                                ));
                            } else {
                                *manager.zone.borrow_mut() = manager_zone;
                                has_zone = true;
                            }
                        }
                    }
                    if !has_zone && zone.is_some() {
                        *manager.zone.borrow_mut() = zone.clone();
                    }
                    manager.set_lighting(self.diffuse_color.get(), self.ambient_color.get());
                }
            }

            let common_field = self.common_field.borrow().clone();
            if let Some(common_field) = common_field {
                ini.set_position(file_start);
                common_field.load(&mut ini, self.cube_size.get());
                common_field
                    .fill_distance
                    .set(FloatConversion::float_to_int(self.scaled_fill_distance()));
                common_field
                    .empty_frequency
                    .set(self.empty_cube_frequency.get());
                let exclusions = common_field.exclusion_manager.borrow().clone();
                *self.exclusions.borrow_mut() = exclusions;
            } else {
                Log::error(&format!(
                    "client asteroid field ({}) must be connected to common asteroid field before calling load",
                    file.unwrap_or("")
                ));
            }

            if self.has_billboards.get() {
                let full_density_count = self.billboards.full_density_count.get();
                let exclusions = self.exclusions.borrow().clone();
                if let Some(exclusions) = exclusions {
                    let mut count = full_density_count;
                    let maximum = exclusions.get_max_billboard_count();
                    if count < maximum {
                        count = maximum;
                    }
                    self.billboards
                        .field_share
                        .set(full_density_count as f32 / count as f32);
                    self.billboards.full_density_count.set(count);
                    exclusions.normalize_billboard_density(count);
                } else {
                    self.billboards.field_share.set(1.0);
                }
            }
        } else {
            Log::error(&format!(
                "asteroid field ini file ({}) could not be opened",
                file.unwrap_or("")
            ));
        }

        let mut next_piece_number = 0;
        if self.has_band.get() {
            self.band.set_zone(zone.clone());
            self.band.build();
            next_piece_number = self.band.piece_count.get();
        }
        self.exclusion_band_piece_count.set(0);
        let exclusion_bands = self.exclusion_bands.borrow().clone();
        if !exclusion_bands.is_empty() {
            self.has_exclusion_bands.set(true);
            for group in &exclusion_bands {
                group.set_lighting(self.diffuse_color.get(), self.ambient_color.get());
                group.set_color(self.ambient_increase_color());
                group.build();
                group.first_piece.set(next_piece_number);
                next_piece_number += group.piece_count.get();
                self.exclusion_band_piece_count
                    .set(self.exclusion_band_piece_count.get() + group.piece_count.get());
            }
        }
        if self.has_billboards.get() {
            *self.billboards.zone.borrow_mut() = zone;
            self.billboards.build();
            let closest = self.scaled_fill_distance();
            self.billboards
                .set_range(closest, self.cube_size.get() as f32 * 1.25 + closest);
        }
        let exclusions = self.exclusions.borrow().clone();
        if let Some(exclusions) = exclusions {
            exclusions
                .set_max_client_asteroid_exclusion_distance(self.scaled_fill_distance() * 1.25);
            exclusions.set_max_dynamic_asteroid_exclusion_distance(100.0);
        }

        let mut vertices: Vec<FieldVertex> = Vec::new();
        let mut indices: Vec<u16> = Vec::new();
        let common_field = self.common_field.borrow().clone();
        if let Some(common_field) = common_field {
            let renderer = RenderHost::renderer();
            let asteroids = common_field.cube_arrangement.asteroids.borrow().clone();
            for asteroid in &asteroids {
                let archetype = asteroid.required_archetype();
                let index = archetype.engine_archetype();
                let Some(mesh) = renderer
                    .part(index.as_ref())
                    .and_then(|part| part.as_mesh())
                else {
                    Log::error(&format!(
                        "no mesh for asteroid archetype ({})",
                        archetype.archetype_root_base().nickname.get().get_string()
                    ));
                    continue;
                };

                let face_group = mesh.face_group(0);
                if self.material.borrow().is_none() {
                    *self.material.borrow_mut() = face_group.material.clone();
                }
                self.primitive_type.set(face_group.primitive_type);

                let lod_count = renderer.lod_count(index.as_ref());
                if lod + 1 > lod_count {
                    lod = lod_count - 1;
                }
                if lod < 0 {
                    lod = 0;
                }
                renderer.set_archetype_lod(index.as_ref(), lod);

                let Some(renderable) = renderer
                    .part(index.as_ref())
                    .and_then(|part| part.as_mesh())
                else {
                    Log::error(&format!(
                        "no renderable mesh for asteroid archetype ({})",
                        archetype.archetype_root_base().nickname.get().get_string()
                    ));
                    continue;
                };

                let base_vertex = vertices.len();
                let vertex_count = renderable.vertex_count();
                let mut mesh_vertices = vec![FieldVertex::default(); vertex_count as usize];
                renderable.copy_vertices(
                    bytemuck::cast_slice_mut(&mut mesh_vertices),
                    FieldVertex::FORMAT,
                    0,
                    vertex_count,
                );
                let mut mesh_indices = vec![0u16; renderable.index_count() as usize];
                renderable.copy_indices(&mut mesh_indices);
                let orientation = asteroid.orientation.get();
                for vertex in &mut mesh_vertices {
                    vertex.position = orientation * vertex.position;
                    vertex.normal = orientation * vertex.normal;
                    vertex.position += asteroid.position.get();
                }
                vertices.extend(mesh_vertices);
                indices.extend(
                    mesh_indices
                        .iter()
                        .map(|index| (usize::from(*index) + base_vertex) as u16),
                );
            }
        }
        if self.material.borrow().is_none() {
            Log::warning(&format!(
                "no material found for asteroids in field ({})",
                file.unwrap_or("")
            ));
        }

        AsteroidRendering::release(&mut self.vertex_buffer.borrow_mut());
        let vertex_count = vertices.len() as u16;
        FieldVertex::describe(
            &mut self.vertex_description.borrow_mut(),
            &mut vertices,
            vertex_count,
        );
        self.index_count.set(indices.len() as u32);
        *self.vertices.borrow_mut() = Some(vertices);
        *self.indices.borrow_mut() = Some(indices);
    }
    fn release_groups(&self) {
        let exclusion_bands = std::mem::take(&mut *self.exclusion_bands.borrow_mut());
        for group in exclusion_bands {
            group.delete();
        }
        let managers = std::mem::take(&mut *self.managers.borrow_mut());
        for manager in managers {
            manager.delete();
        }
    }
    fn ambient_increase_color(&self) -> Vector {
        let increase = self.ambient_increase.get();
        Vector::new(
            f32::from(increase.r) / 255.0,
            f32::from(increase.g) / 255.0,
            f32::from(increase.b) / 255.0,
        )
    }
    fn scaled_fill_distance(&self) -> f32 {
        self.fill_distance.get() as f32 * self.detail_scale.get()
    }
    fn group_of(&self, piece: i32) -> Option<Rc<PieceGroup>> {
        self.exclusion_bands
            .borrow()
            .iter()
            .find(|group| {
                piece >= group.first_piece.get()
                    && piece < group.first_piece.get() + group.piece_count.get()
            })
            .cloned()
    }
    fn cube_frequency(
        &self,
        exclusions: Option<&Rc<ExclusionAsteroidExclusionZoneManager>>,
        center: Vector,
    ) -> (bool, f32) {
        let mut allowed = true;
        let mut frequency = self.empty_cube_frequency.get();
        if let Some(exclusions) = exclusions {
            let mut exclusion_frequency = -1.0f32;
            allowed = !exclusions.is_excluded_density(
                center,
                ExclusionExcludeObjectType::ClientAsteroids,
                &mut exclusion_frequency,
            );
            if allowed && exclusion_frequency >= 0.0 {
                frequency = exclusion_frequency;
            }
        }
        (allowed, frequency)
    }
    fn start_cubes(&self) -> bool {
        let vertex_count = self.vertex_description.borrow().vertex_count;
        if !AsteroidRendering::prepare_vertex_buffer(
            &mut self.vertex_buffer.borrow_mut(),
            self.vertices.borrow().as_deref(),
            vertex_count,
        ) {
            Log::warning("Vertex buffer copy in asteroid field failed");
            return false;
        }
        let applied = self.material.borrow().clone();
        if let Some(applied) = applied.filter(|applied| !applied.is_batched()) {
            applied.apply(None);
        }
        RenderHost::pipeline().borrow_mut().states().color_vertex = false;
        AsteroidRendering::set_lit_states(self.max_alpha.get() < 1.0);
        true
    }
    fn draw_cube(&self, material: &Material) {
        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        pipeline.set_material(material);
        pipeline.draw_indexed_vertex_buffer(
            self.primitive_type.get(),
            &self.vertex_buffer.borrow(),
            0,
            self.vertex_description.borrow().vertex_count as u32,
            self.indices.borrow().as_deref().unwrap_or(&[]),
            self.index_count.get(),
        );
    }
    pub fn update(&self, camera: &Rc<dyn IRenderCamera>, delta_time: f32) {
        let zone = self.zone.borrow().clone();
        if let Some(zone) = zone.filter(|_| self.nebula_lookup_pending.get()) {
            let nebula = CurrentSystem::find_nebula(zone.get_position(), None).0;
            *self.nebula.borrow_mut() = nebula;
        }
        self.nebula_lookup_pending.set(false);

        let position = camera.position();
        if !ClientConfig::is_option_on(ConfigOption::Asteroids) {
            return;
        }

        let exclusions = self.exclusions.borrow().clone();
        self.exclusion_timer
            .set(self.exclusion_timer.get() + delta_time);
        if self.exclusion_timer.get() > Self::EXCLUSION_INTERVAL
            || EngineCameraBase::from_render_camera(camera)
                .engine_camera_base()
                .cut
                .get()
        {
            self.exclusion_timer.set(0.0);
            if let Some(exclusions) = &exclusions {
                exclusions.sort(position);
            }
        }

        let common_field = self.common_field.borrow().clone();
        if let Some(common_field) = common_field
            .as_ref()
            .filter(|_| ClientConfig::is_option_on(ConfigOption::Objects))
        {
            let mut marker = common_field.get_changes();
            while let Some(current) = marker {
                let cube_id = current.cube_id.get();
                let known = self.cubes.borrow().get(&cube_id).cloned();
                let cube = known.unwrap_or_else(|| {
                    let cube = ClientAsteroidAsteroidCube::new();
                    self.cubes.borrow_mut().insert(cube_id, cube.clone());
                    if common_field.find_cube(cube_id).is_none() {
                        Log::warning("no common asteroid cube found");
                    }
                    cube
                });
                cube.update(&current);
                marker = current.next.borrow().clone();
            }

            let empty_cubes: Vec<u32> = self
                .cubes
                .borrow()
                .iter()
                .filter(|(_, cube)| cube.asteroids.borrow().is_empty())
                .map(|(cube_id, _)| *cube_id)
                .collect();
            for cube_id in &empty_cubes {
                let cube = self.cubes.borrow_mut().shift_remove(cube_id);
                if let Some(cube) = cube {
                    cube.delete();
                }
            }

            let managers = self.managers.borrow().clone();
            for manager in &managers {
                manager.update(camera, exclusions.as_ref());
            }
        }

        let terrain = ClientConfig::get_option(ConfigOption::AsteroidExt);
        if let Some(common_field) = common_field.filter(|_| {
            ClientConfig::is_option_on(ConfigOption::Effects) && terrain > 0 && terrain < 3
        }) {
            if self.has_band.get() {
                self.band.update(position);
            }
            if self.has_exclusion_bands.get() {
                let fraction = common_field.near_field_fraction(position, 1000.0);
                let exclusion_bands = self.exclusion_bands.borrow().clone();
                for group in &exclusion_bands {
                    group.near_fraction.set(fraction);
                    group.update(position);
                }
            }
        }
    }
    pub fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        let mut lit = false;
        let position = camera.position();
        if self.has_billboards.get()
            && ClientConfig::get_option(ConfigOption::AsteroidExt) > 1
            && ClientConfig::is_option_on(ConfigOption::Effects)
            && self.billboards.in_range(position)
        {
            self.set_lights(camera, 100.0);
            lit = true;
            let exclusions = self.exclusions.borrow().clone();
            self.billboards.draw(
                camera,
                exclusions.as_ref(),
                ExclusionExcludeObjectType::Billboards,
            );
        }
        let common_field = self.common_field.borrow().clone();
        if ClientConfig::is_option_on(ConfigOption::Asteroids)
            && ClientConfig::is_option_on(ConfigOption::Objects)
            && common_field.is_some_and(|common_field| common_field.near_field(position))
        {
            if !lit {
                self.set_lights(camera, 100.0);
                lit = true;
            }
            self.draw_cubes(camera);
            if self.max_alpha.get() < 1.0 {
                lit = false;
            }
        }
        let managers = self.managers.borrow().clone();
        for manager in &managers {
            manager.draw(Some(camera), &mut lit, &self.rc());
        }
    }
    pub fn set_lights(&self, camera: &Rc<dyn IRenderCamera>, distance: f32) {
        let offset = camera.orientation().get_k() * distance;
        let mut fog_amount = 1.0f32;
        if self.contains_fog.get() {
            let current = CameraNebula::with_current(|current| current.borrow().clone())
                .filter(|_| CameraNebula::state() != NebulaView::None);
            if let Some(current) = &current {
                fog_amount = current.fog_amount.get();
            }
            *self.nebula.borrow_mut() = current;
        }
        let nebula = self.nebula.borrow().clone();
        CurrentSystem::light_object(
            offset + camera.position(),
            250.0,
            Some(camera),
            nebula.as_ref(),
            fog_amount,
            true,
        );

        let mut ambient = [0u8; 3];
        EngineLightBase::get_ambient(&mut ambient);
        let increase = self.ambient_increase.get();
        EngineLightBase::set_ambient(Rgb {
            r: increase.r.saturating_add(ambient[0]),
            g: increase.g.saturating_add(ambient[1]),
            b: increase.b.saturating_add(ambient[2]),
        });
    }
    pub fn draw_piece(&self, camera: &Rc<dyn IRenderCamera>, piece: i32) {
        let terrain = ClientConfig::get_option(ConfigOption::AsteroidExt);
        if !(self.has_band.get() || self.has_exclusion_bands.get())
            || terrain == 0
            || !ClientConfig::is_option_on(ConfigOption::Effects)
            || terrain >= 3
            || !self.pieces_enabled
        {
            return;
        }

        let engine_camera = EngineCameraBase::from_render_camera(camera);
        let near_clip = camera.z_near();
        let far_clip = camera.z_far();
        engine_camera.set_clip(near_clip, CameraDistances::MAX_Z_FAR);
        OpenGl::disable(GlCapability::Lighting);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::depth_mask(false);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::set_camera(Some(camera));
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        let alpha_reference = std::mem::replace(
            &mut RenderHost::pipeline().borrow_mut().states().alpha_reference,
            5,
        );
        if piece < self.band.first_piece.get() + self.band.piece_count.get() {
            self.band.draw_piece(piece);
        } else if let Some(group) = self.group_of(piece) {
            group.draw_piece(piece);
        }
        OpenGl::disable(GlCapability::Blend);
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::depth_mask(true);
        OpenGl::enable(GlCapability::CullFace);
        RenderHost::pipeline().borrow_mut().states().alpha_reference = alpha_reference;
        engine_camera.set_clip(near_clip, far_clip);
        OpenGl::set_camera(Some(camera));
    }
    pub fn draw_cubes(&self, camera: &Rc<dyn IRenderCamera>) {
        let common_field = self.common_field.borrow().clone();
        let Some(common_field) = common_field.filter(|_| !self.test_placement.get()) else {
            return;
        };

        let pi = MathConstants::PI;
        let cube_size = self.cube_size.get();
        let max_alpha = self.max_alpha.get();
        let view = camera.inverse_transform();
        let fov_x = camera.fov_x() * pi / 180.0;
        let fov_y = camera.fov_y() * pi / 180.0;
        let sine_x = (pi / 2.0 - fov_x).sin();
        let cosine_x = (pi / 2.0 - fov_x).cos();
        let sine_y = (pi / 2.0 - fov_y).sin();
        let cosine_y = (pi / 2.0 - fov_y).cos();
        let mut orientation = camera.orientation();
        let position = camera.position();

        let axis_x = orientation.get_i();
        let axis_y = orientation.get_j();
        let axis_z = orientation.get_k();

        let left = axis_x * -sine_x - axis_z * cosine_x;
        let right = axis_x * sine_x - axis_z * cosine_x;
        let bottom = axis_y * -sine_y - axis_z * cosine_y;
        let top = axis_y * sine_y - axis_z * cosine_y;

        let reach = cube_size as f32 * 1.25;
        let behind = position + axis_z * reach;
        let tangent_x = fov_x.tan();
        let tangent_y = fov_y.tan();
        let distance = f64::from(self.scaled_fill_distance());
        let half_width = FloatConversion::double_to_int(f64::from(tangent_x) * distance);
        let half_height = FloatConversion::double_to_int(f64::from(tangent_y) * distance);
        let closest = common_field.closest_cube_position(position + axis_z * cube_size as f32);
        let mut min_x = Self::cube_coordinate(closest.x);
        let mut max_x = min_x;
        let mut min_y = Self::cube_coordinate(closest.y);
        let mut max_y = min_y;
        let mut min_z = Self::cube_coordinate(closest.z);
        let mut max_z = min_z;
        let ahead = -axis_z * self.scaled_fill_distance();
        let across = axis_x * half_width as f32;
        let upward = axis_y * half_height as f32;
        let far_center = ahead + position;
        let corners = [
            far_center + across + upward,
            far_center + across - upward,
            far_center - across - upward,
            far_center - across + upward,
        ];
        for corner in corners {
            let cube = common_field.closest_cube_position(corner);
            Self::widen(Self::cube_coordinate(cube.x), &mut min_x, &mut max_x);
            Self::widen(Self::cube_coordinate(cube.y), &mut min_y, &mut max_y);
            Self::widen(Self::cube_coordinate(cube.z), &mut min_z, &mut max_z);
        }

        let pipeline = RenderHost::pipeline();
        let (alpha_reference, depth_write) = {
            let mut pipeline = pipeline.borrow_mut();
            (
                pipeline.states().alpha_reference,
                pipeline.states().z_write_enable,
            )
        };
        let translucent = max_alpha < 1.0;
        let mut blending = translucent;
        if translucent {
            pipeline.borrow_mut().states().z_write_enable = false;
            EngineLightBase::disable_all();
            EngineLightBase::set_ambient(Rgb {
                r: 255,
                g: 255,
                b: 255,
            });
        }

        let mut material = Material::default();
        let diffuse_color = self.diffuse_color.get();
        material.diffuse.x = diffuse_color.x;
        material.diffuse.y = diffuse_color.y;
        material.diffuse.z = diffuse_color.z;
        if ClientConfig::is_option_on(ConfigOption::Lighting) && !translucent {
            let ambient_color = self.ambient_color.get();
            material.ambient.x = ambient_color.x;
            material.ambient.y = ambient_color.y;
            material.ambient.z = ambient_color.z;
        } else {
            material.ambient = material.diffuse;
        }

        let half_cube = cube_size as f32 * 0.5;
        let fade_end = self.scaled_fill_distance() + reach;
        let fade_start = fade_end - half_cube;
        let camera_cube =
            CommonAsteroids::compute_cube_id(common_field.closest_cube_position(position));
        let rotations = common_field.get_axis_rotations();
        let exclusions = self.exclusions.borrow().clone();
        let mut camera_cube_drawn = false;
        let mut vertex_buffer_pending = true;

        let mut cube_x = min_x;
        while cube_x <= max_x {
            let mut cube_y = min_y;
            while cube_y <= max_y {
                let mut next_z = min_z;
                while next_z <= max_z {
                    let cube_z = next_z;
                    next_z += cube_size;
                    let center = common_field.closest_cube_position(Vector::new(
                        cube_x as f32,
                        cube_y as f32,
                        cube_z as f32,
                    ));
                    let offset = center - behind;
                    let depth = f64::from(Vector::dot(offset, -axis_z).abs());
                    if depth > f64::from(fade_end) {
                        continue;
                    }
                    let inverse_depth = 1.0 / depth;
                    let horizontal =
                        (f64::from(Vector::dot(offset, axis_x)) * inverse_depth) as f32;
                    if horizontal
                        .abs()
                        .partial_cmp(&tangent_x)
                        .is_none_or(Ordering::is_gt)
                        && Vector::dot(if horizontal > 0.0 { left } else { right }, offset) < 0.0
                    {
                        continue;
                    }
                    let vertical = (f64::from(Vector::dot(offset, axis_y)) * inverse_depth) as f32;
                    if vertical
                        .abs()
                        .partial_cmp(&tangent_y)
                        .is_none_or(Ordering::is_gt)
                        && Vector::dot(if vertical > 0.0 { bottom } else { top }, offset) < 0.0
                    {
                        continue;
                    }
                    if self
                        .required_zone()
                        .get_immersion(center)
                        .partial_cmp(&0.001)
                        .is_none_or(Ordering::is_le)
                    {
                        continue;
                    }
                    let (allowed, frequency) = self.cube_frequency(exclusions.as_ref(), center);
                    let cube_id = CommonAsteroids::compute_cube_id(center);
                    if cube_id == 0 || !allowed {
                        continue;
                    }
                    if cube_id == camera_cube {
                        camera_cube_drawn = true;
                    }
                    orientation = Matrix3::identity();
                    if !CommonAsteroids::compute_cube_orientation(
                        cube_id,
                        &mut orientation,
                        &rotations,
                        frequency,
                    ) {
                        continue;
                    }

                    if vertex_buffer_pending {
                        vertex_buffer_pending = false;
                        if !self.start_cubes() {
                            return;
                        }
                    }

                    pipeline.borrow_mut().set_object_transform(
                        &view,
                        &Transform::new(orientation, center),
                        true,
                        None,
                    );

                    if f64::from(fade_start) < depth {
                        let mut alpha = ((f64::from(fade_end) - depth) / f64::from(half_cube)
                            * f64::from(max_alpha)) as f32;
                        if alpha > max_alpha {
                            alpha = max_alpha;
                        } else if alpha < 0.0 {
                            alpha = 0.0;
                        }
                        material.diffuse.w = alpha;
                        if material.diffuse.w <= 0.001 {
                            continue;
                        }
                    } else {
                        material.diffuse.w = max_alpha;
                    }

                    if 1.0 > material.diffuse.w {
                        if !blending {
                            AsteroidRendering::set_lit_states(true);
                            blending = true;
                        }
                    } else {
                        AsteroidRendering::set_lit_states(false);
                        blending = false;
                    }
                    self.draw_cube(&material);
                }
                cube_y += cube_size;
            }
            cube_x += cube_size;
        }

        if !camera_cube_drawn && camera_cube != 0 {
            let center = common_field.closest_cube_position(position);
            let mut allowed = self.required_zone().get_immersion(center) > 0.001;
            let mut frequency = self.empty_cube_frequency.get();
            if allowed {
                (allowed, frequency) = self.cube_frequency(exclusions.as_ref(), center);
            }
            orientation = Matrix3::identity();
            if allowed
                && CommonAsteroids::compute_cube_orientation(
                    camera_cube,
                    &mut orientation,
                    &rotations,
                    frequency,
                )
            {
                if vertex_buffer_pending && !self.start_cubes() {
                    return;
                }

                pipeline.borrow_mut().set_object_transform(
                    &view,
                    &Transform::new(orientation, center),
                    true,
                    None,
                );

                material.diffuse.w = max_alpha;
                if 1.0 > material.diffuse.w {
                    if !blending {
                        AsteroidRendering::set_lit_states(true);
                    }
                } else {
                    AsteroidRendering::set_lit_states(false);
                }
                self.draw_cube(&material);
            }
        }
        let mut pipeline = pipeline.borrow_mut();
        pipeline.states().alpha_reference = alpha_reference;
        pipeline.states().z_write_enable = depth_write;
    }
    pub fn get_piece_count(&self) -> i32 {
        self.exclusion_band_piece_count.get() + self.band.piece_count.get()
    }
    pub fn get_piece_position(&self, piece: i32) -> Vector {
        if piece < self.band.piece_count.get() && piece >= 0 {
            return self.band.get_piece_position(piece);
        }
        if let Some(group) = self.group_of(piece) {
            return group.get_piece_position(piece);
        }
        Log::warning("bad piece number supplied to AsteroidField.GetPiecePosition");
        Vector::new(0.0, 0.0, 0.0)
    }
    pub fn get_piece_radius(&self, piece: i32) -> f32 {
        if piece < self.band.piece_count.get() && piece >= 0 {
            return self.band.get_piece_radius(piece);
        }
        if let Some(group) = self.group_of(piece) {
            return group.get_piece_radius(piece);
        }
        Log::warning("bad piece number supplied to AsteroidField.GetPieceRadius");
        1.0
    }
    pub fn set_detail(&self, detail: f32) {
        self.detail_scale.set((1.0 - detail) * 0.65 + detail);
        let common_field = self.common_field.borrow().clone();
        if let Some(common_field) = common_field.filter(|_| self.loaded.get()) {
            common_field
                .fill_distance
                .set(FloatConversion::float_to_int(self.scaled_fill_distance()));
            if self.has_billboards.get() {
                let closest = self.scaled_fill_distance();
                self.billboards
                    .set_range(closest, self.cube_size.get() as f32 * 1.25 + closest);
                self.billboards.set_intensity(detail);
            }
            let exclusions = self.exclusions.borrow().clone();
            if let Some(exclusions) = exclusions {
                exclusions
                    .set_max_client_asteroid_exclusion_distance(self.scaled_fill_distance() * 1.25);
            }
            let managers = self.managers.borrow().clone();
            for manager in &managers {
                manager.set_detail(detail);
            }
        }
    }
}
