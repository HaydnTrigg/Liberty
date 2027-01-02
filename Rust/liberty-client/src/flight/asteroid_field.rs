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
use crate::flight::AsteroidBlock;
use crate::flight::AsteroidBlocks;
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
use glam::{Affine3, Mat3, Quat, Vec3};
use indexmap::IndexMap;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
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
use liberty_graphics::Instance;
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
    blocks: RefCell<AsteroidBlocks>,
    /** How far the asteroids of a block reach from its center. */
    block_radius: Cell<f32>,
    pub indices: RefCell<Option<Vec<u16>>>,
    pub index_count: Cell<u32>,
    pub primitive_type: Cell<PrimitiveType>,
    pub diffuse_color: Cell<Vec3>,
    pub ambient_color: Cell<Vec3>,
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
            blocks: RefCell::new(AsteroidBlocks::default()),
            block_radius: Cell::new(0.0),
            indices: RefCell::new(None),
            index_count: Cell::new(0),
            primitive_type: Cell::new(PrimitiveType::default()),
            diffuse_color: Cell::new(Vec3::new(1.0, 1.0, 1.0)),
            ambient_color: Cell::new(Vec3::new(1.0, 1.0, 1.0)),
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
        self.blocks.borrow_mut().clear();
        self.block_radius.set(
            vertices
                .iter()
                .map(|vertex| vertex.position.length())
                .fold(0.0, f32::max),
        );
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
    fn ambient_increase_color(&self) -> Vec3 {
        let increase = self.ambient_increase.get();
        Vec3::new(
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
        let offset = camera.orientation().z_axis * distance;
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
    /** The block at a position, or nothing if it is empty or outside the field. */
    fn find_block(
        &self,
        common_field: &CommonAsteroidsAsteroidField,
        position: Vec3,
    ) -> Option<AsteroidBlock> {
        let center = common_field.closest_cube_position(position);
        let cube_id = CommonAsteroids::compute_cube_id(center);
        let is_inside = self.required_zone().get_immersion(center) > 0.001;
        if !is_inside || cube_id == 0 {
            return None;
        }
        let mut frequency = -1.0;
        if let Some(exclusions) = &*self.exclusions.borrow()
            && exclusions.is_excluded_density(
                center,
                CommonAsteroids::ASTEROID_EXCLUSION_TEST,
                &mut frequency,
            )
        {
            return None;
        }
        if frequency < 0.0 {
            frequency = self.empty_cube_frequency.get();
        }
        let mut orientation = Mat3::IDENTITY;
        CommonAsteroids::compute_cube_orientation(
            cube_id,
            &mut orientation,
            &common_field.get_axis_rotations(),
            frequency,
        )
        .then(|| AsteroidBlock {
            center,
            rotation: Quat::from_mat3(&orientation),
        })
    }
    pub fn draw_cubes(&self, camera: &Rc<dyn IRenderCamera>) {
        let common_field = self.common_field.borrow().clone();
        let Some(common_field) = common_field.filter(|_| !self.test_placement.get()) else {
            return;
        };

        let position = camera.position();
        let view = camera.inverse_transform();
        let block_size = self.cube_size.get() as f32;
        let block_radius = self.block_radius.get();
        let farthest = self.scaled_fill_distance();
        // The fill distance is measured along the view direction, so the corners of the screen are further away.
        let reach = farthest * camera.view_tangents().extend(1.0).length();
        let is_seen = |center: Vec3, radius: f32| {
            let seen = view.transform_point3(center);
            -seen.z - radius < farthest
                && camera.object_visibility(seen, radius) != Visibility::NotVisible
        };
        let mut blocks = self.blocks.borrow_mut();
        blocks.follow(
            position,
            reach,
            block_size,
            block_radius,
            is_seen,
            |position| self.find_block(&common_field, position),
        );
        let (mut solid, mut fading) = (Vec::new(), Vec::new());
        for block in blocks.seen(position, block_size, block_radius, is_seen) {
            let left = farthest + view.transform_point3(block.center).z;
            if left <= 0.0 || !is_seen(block.center, block_radius) {
                continue;
            }
            let alpha = (left / (block_size * 0.5)).min(1.0);
            let instance = Instance {
                position: block.center - position,
                rotation: block.rotation,
                alpha,
            };
            if alpha < 1.0 {
                fading.push(instance);
            } else {
                solid.push(instance);
            }
        }
        fading.reverse();
        if solid.is_empty() && fading.is_empty() {
            return;
        }

        let pipeline = RenderHost::pipeline();
        let (alpha_reference, depth_write) = {
            let mut pipeline = pipeline.borrow_mut();
            (
                pipeline.states().alpha_reference,
                pipeline.states().z_write_enable,
            )
        };
        let max_alpha = self.max_alpha.get();
        let translucent = max_alpha < 1.0;
        if translucent {
            pipeline.borrow_mut().states().z_write_enable = false;
            EngineLightBase::disable_all();
            EngineLightBase::set_ambient(Rgb {
                r: 255,
                g: 255,
                b: 255,
            });
        }

        let diffuse = self.diffuse_color.get();
        let ambient = if ClientConfig::is_option_on(ConfigOption::Lighting) && !translucent {
            self.ambient_color.get()
        } else {
            diffuse
        };
        let mut material = Material::default();
        material.diffuse = diffuse.extend(max_alpha);
        material.ambient = ambient.extend(material.ambient.w);

        if self.start_cubes() {
            for (instances, blends) in [(&solid, translucent), (&fading, true)] {
                AsteroidRendering::set_lit_states(blends);
                let mut pipeline = pipeline.borrow_mut();
                pipeline.set_object_transform(
                    &view,
                    &Affine3::from_translation(position),
                    true,
                    None,
                );
                pipeline.set_material(&material);
                pipeline.draw_instanced(
                    self.primitive_type.get(),
                    &self.vertex_buffer.borrow(),
                    self.vertex_description.borrow().vertex_count as u32,
                    self.indices.borrow().as_deref().unwrap_or(&[]),
                    instances,
                );
            }
        }
        let mut pipeline = pipeline.borrow_mut();
        pipeline.states().alpha_reference = alpha_reference;
        pipeline.states().z_write_enable = depth_write;
    }
    pub fn get_piece_count(&self) -> i32 {
        self.exclusion_band_piece_count.get() + self.band.piece_count.get()
    }
    pub fn get_piece_position(&self, piece: i32) -> Vec3 {
        if piece < self.band.piece_count.get() && piece >= 0 {
            return self.band.get_piece_position(piece);
        }
        if let Some(group) = self.group_of(piece) {
            return group.get_piece_position(piece);
        }
        Log::warning("bad piece number supplied to AsteroidField.GetPiecePosition");
        Vec3::new(0.0, 0.0, 0.0)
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
            let managers = self.managers.borrow().clone();
            for manager in &managers {
                manager.set_detail(detail);
            }
        }
    }
}
