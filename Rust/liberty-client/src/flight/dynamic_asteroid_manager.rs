use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::Required;
use crate::flight::AsteroidField;
use crate::flight::AsteroidRendering;
use crate::flight::ClientAsteroidDynamicAsteroid;
use crate::flight::ClientGameObject;
use crate::flight::ColorMath;
use crate::flight::CurrentSystem;
use crate::flight::FieldVertex;
use crate::flight::MeshBuffers;
use crate::flight::ObjectDatabase;
use crate::flight::Space;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::CommonAsteroidsAsteroidField;
use liberty_game::common::DynamicAsteroid;
use liberty_game::common::DynamicAsteroidCreateParameters;
use liberty_game::common::ExclusionAsteroidExclusionZoneManager;
use liberty_game::common::ExclusionExcludeObjectType;
use liberty_game::common::ExclusionExclusionZoneManager;
use liberty_game::common::IdString;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::RandomPoints;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::Ship;
use liberty_game::common::UniverseZone;
use liberty_graphics::Material;
use liberty_graphics::PipelineVertexBuffer;
use liberty_graphics::VertexBufferDescription;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::PrimitiveType;
use liberty_rendering::PipelineExtensions;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialBase;
use liberty_rendering::materials::MaterialStates;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct DynamicAsteroidManager {
    pub this: Weak<Self>,
    pub zone: RefCell<Option<Rc<dyn UniverseZone>>>,
    pub common_field: Option<Rc<CommonAsteroidsAsteroidField>>,
    pub asteroid_archetype: RefCell<Option<Rc<dyn ArchetypeRoot>>>,
    pub asteroids: RefCell<Option<Vec<Option<Rc<ClientAsteroidDynamicAsteroid>>>>>,
    pub full_density_count: Cell<i32>,
    pub slot_count: Cell<i32>,
    pub max_velocity: Cell<f32>,
    pub max_angular_velocity: Cell<f32>,
    pub placement_radius: Cell<f32>,
    pub placement_offset: Cell<f32>,
    pub camera_position: Cell<Vector>,
    pub active: Cell<bool>,
    pub any_visible: Cell<bool>,
    pub vertex_description: RefCell<VertexBufferDescription>,
    vertex_buffer: RefCell<PipelineVertexBuffer>,
    pub material: RefCell<Option<Rc<dyn MaterialBase>>>,
    pub primitive_type: Cell<PrimitiveType>,
    pub buffers: RefCell<Option<Rc<MeshBuffers>>>,
    pub vertex_count: Cell<i32>,
    pub diffuse: Cell<Vector>,
    pub ambient: Cell<Vector>,
    pub color_shift: Cell<Vector>,
    pub density: Cell<f32>,
    pub inverse_density: Cell<f32>,
}

impl DynamicAsteroidManager {
    pub const FADE_RANGE: f32 = 0.35;
    pub fn new(common_field: Option<Rc<CommonAsteroidsAsteroidField>>) -> Rc<Self> {
        if common_field.is_none() {
            Log::error("NULL common field passed to dynamic asteroid manager");
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            zone: RefCell::new(None),
            common_field,
            asteroid_archetype: RefCell::new(None),
            asteroids: RefCell::new(None),
            full_density_count: Cell::new(10),
            slot_count: Cell::new(0),
            max_velocity: Cell::new(50.0),
            max_angular_velocity: Cell::new(5.0),
            placement_radius: Cell::new(150.0),
            placement_offset: Cell::new(75.0),
            camera_position: Cell::new(Vector::default()),
            active: Cell::new(false),
            any_visible: Cell::new(false),
            vertex_description: RefCell::new(VertexBufferDescription::default()),
            vertex_buffer: RefCell::new(PipelineVertexBuffer::none()),
            material: RefCell::new(None),
            primitive_type: Cell::new(PrimitiveType::default()),
            buffers: RefCell::new(None),
            vertex_count: Cell::new(0),
            diffuse: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            ambient: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            color_shift: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            density: Cell::new(1.0),
            inverse_density: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn make_asteroids(&self) {
        self.slot_count.set(FloatConversion::float_to_int(
            self.full_density_count.get() as f32 * self.density.get() + 0.5,
        ));
        *self.asteroids.borrow_mut() = Some(vec![None; self.slot_count.get() as usize]);
    }
    pub fn release_asteroid(&self, index: i32) {
        self.occupant(index).set_vanished(true);
        self.set_slot(index, None);
    }
    pub fn set_detail(&self, detail: f32) {
        self.release_asteroids();
        *self.asteroids.borrow_mut() = None;
        self.density.set((1.0 - detail) * 0.5 + detail);
        self.inverse_density.set(1.0 / self.density.get());
        self.make_asteroids();
    }
    pub fn set_lighting(&self, diffuse_color: Vector, ambient_color: Vector) {
        let mut diffuse = ColorMath::modulate(self.color_shift.get(), diffuse_color);
        let mut ambient = ColorMath::modulate(self.color_shift.get(), ambient_color);
        ColorMath::saturate(&mut diffuse);
        ColorMath::saturate(&mut ambient);
        self.diffuse.set(diffuse);
        self.ambient.set(ambient);
    }
    fn slot(&self, index: i32) -> Option<Rc<ClientAsteroidDynamicAsteroid>> {
        self.asteroids
            .borrow()
            .as_ref()
            .expect("There is no DynamicAsteroid[] where one is needed.")[index as usize]
            .clone()
    }
    fn set_slot(&self, index: i32, asteroid: Option<Rc<ClientAsteroidDynamicAsteroid>>) {
        self.asteroids
            .borrow_mut()
            .as_mut()
            .expect("There is no DynamicAsteroid[] where one is needed.")[index as usize] =
            asteroid;
    }
    fn required_archetype(&self) -> Rc<dyn ArchetypeRoot> {
        Required::require(self.asteroid_archetype.borrow().as_ref())
    }
    fn occupant(&self, index: i32) -> Rc<ClientAsteroidDynamicAsteroid> {
        Required::require(self.slot(index).as_ref())
    }
    pub fn delete(&self) {
        let asteroid_archetype = self.asteroid_archetype.borrow().clone();
        if let Some(asteroid_archetype) = asteroid_archetype {
            asteroid_archetype.release();
        }
        self.release_asteroids();
        *self.asteroids.borrow_mut() = None;
        let material = self.material.borrow_mut().take();
        drop(material);
        let buffers = self.buffers.borrow().clone();
        if let Some(buffers) = buffers {
            buffers.delete();
        }
        AsteroidRendering::release(&mut self.vertex_buffer.borrow_mut());
    }
    pub fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("asteroid") {
                let name = ini.get_string(0);
                let asteroid_archetype = Archetype::get_dynamic_asteroid(
                    Archetype::get_dynamic_asteroid_id(IdString::new_name(Some(&name))),
                );
                *self.asteroid_archetype.borrow_mut() = asteroid_archetype
                    .clone()
                    .map(|asteroid_archetype| asteroid_archetype as Rc<dyn ArchetypeRoot>);
                if let Some(asteroid_archetype) = asteroid_archetype {
                    asteroid_archetype.load();
                    let client_object = asteroid_archetype
                        .archetype_root_base()
                        .client_object
                        .borrow()
                        .clone();
                    if let Some(client_object) = client_object {
                        client_object.load();
                    }
                } else {
                    Log::warning(&format!("dynamic asteroid archetype ({name}) not found"));
                }
            } else if ini.is_value("count") {
                self.full_density_count
                    .set(FloatConversion::float_to_int(ini.get_float(0)));
            } else if ini.is_value("placement_radius") {
                self.placement_radius.set(ini.get_float(0));
                self.placement_offset
                    .set((f64::from(self.placement_radius.get()) * 0.7) as f32);
            } else if ini.is_value("max_velocity") {
                self.max_velocity.set(ini.get_float(0));
            } else if ini.is_value("max_angular_velocity") {
                self.max_angular_velocity.set(ini.get_float(0));
            } else if ini.is_value("color_shift") {
                self.color_shift.set(ini.get_vector());
            }
        }

        self.release_asteroids();
        *self.asteroids.borrow_mut() = None;
        self.make_asteroids();

        let material = self.material.borrow_mut().take();
        drop(material);
        let buffers = self.buffers.borrow_mut().take();
        if let Some(buffers) = buffers {
            buffers.delete();
        }
        AsteroidRendering::release(&mut self.vertex_buffer.borrow_mut());
        self.vertex_count.set(0);
        let Some(asteroid_archetype) = self.asteroid_archetype.borrow().clone() else {
            return;
        };
        let renderer = RenderHost::renderer();
        let index = asteroid_archetype.engine_archetype();
        let Some(mesh) = renderer
            .part(index.as_ref())
            .and_then(|part| part.as_mesh())
        else {
            return;
        };
        let face_group = mesh.face_group(0);
        *self.material.borrow_mut() = face_group.material.clone();
        self.primitive_type.set(face_group.primitive_type);
        renderer.set_archetype_lod(index.as_ref(), 0);

        let Some(renderable) = renderer
            .part(index.as_ref())
            .and_then(|part| part.as_mesh())
        else {
            return;
        };
        let buffers = MeshBuffers::new();
        let vertex_count = renderable.vertex_count();
        let mut vertices = vec![FieldVertex::default(); vertex_count as usize];
        self.vertex_count.set(vertex_count);
        renderable.copy_vertices(
            bytemuck::cast_slice_mut(&mut vertices),
            FieldVertex::FORMAT,
            0,
            vertex_count,
        );
        let mut indices = vec![0u16; renderable.index_count() as usize];
        renderable.copy_indices(&mut indices);
        FieldVertex::describe(
            &mut self.vertex_description.borrow_mut(),
            &mut vertices,
            vertex_count as u16,
        );
        buffers.vertex_count.set(vertex_count as u32);
        buffers.index_count.set(indices.len() as u32);
        *buffers.vertices.borrow_mut() = vertices;
        *buffers.indices.borrow_mut() = indices;
        *self.buffers.borrow_mut() = Some(buffers);
    }
    pub fn release_asteroids(&self) {
        if self.asteroids.borrow().is_some() {
            for asteroid_index in 0..self.slot_count.get() {
                if self.slot(asteroid_index).is_some() {
                    self.release_asteroid(asteroid_index);
                }
            }
        }
    }
    pub fn update(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        exclusions: Option<&Rc<ExclusionAsteroidExclusionZoneManager>>,
    ) {
        if !ClientConfig::is_option_on(ConfigOption::DynamicAsteroids) {
            self.release_asteroids();
            *self.asteroids.borrow_mut() = None;
            return;
        }

        if self.asteroids.borrow().is_none() {
            self.make_asteroids();
        }

        let center =
            camera.position() + camera.orientation().get_k() * -self.placement_offset.get();

        let ship = Space::get_player()
            .and_then(|player| Ship::cast_game_object_2(player.common_object().as_ref()));
        let zone = self.zone.borrow().clone();
        let has_buffers = self.buffers.borrow().is_some();
        if ship.is_some_and(|ship| ship.is_using_tradelane()) {
            self.active.set(false);
        } else {
            self.active
                .set(has_buffers && zone.is_none_or(|zone| zone.get_immersion(center) > 0.001));
        }
        if let Some(exclusions) = exclusions.filter(|_| self.active.get()) {
            self.active
                .set(!exclusions.is_excluded(center, ExclusionExcludeObjectType::DynamicAsteroids));
        }

        let radius_squared = self.placement_radius.get() * self.placement_radius.get();
        let outer_squared = f64::from(1.05 * radius_squared);
        let fade_squared = f64::from(radius_squared * Self::FADE_RANGE);
        let inner_squared = outer_squared - fade_squared;
        self.any_visible.set(false);

        for asteroid_index in 0..self.slot_count.get() {
            let asteroid = self.slot(asteroid_index);
            if let Some(asteroid) = asteroid
                .as_ref()
                .filter(|asteroid| asteroid.has_position.get())
            {
                let distance_squared =
                    f64::from((asteroid.get_position() - center).magnitude_squared());
                if distance_squared > outer_squared {
                    asteroid.has_position.set(false);
                } else {
                    if asteroid.alive.get() {
                        let mut alpha = 1.0f32;
                        if distance_squared > inner_squared {
                            alpha = ((outer_squared - distance_squared) / fade_squared) as f32;
                        }
                        asteroid.alpha.set(alpha);
                        if alpha > 0.005 {
                            self.any_visible.set(true);
                        }
                    }
                    continue;
                }
            }

            if self.active.get() {
                let asteroid = asteroid.unwrap_or_else(|| {
                    let asteroid = self.create_asteroid();
                    self.set_slot(asteroid_index, Some(asteroid.clone()));
                    asteroid
                });
                if asteroid.has_position.get() {
                    Log::warning("dynamic asteroid should not have a valid position");
                }

                let position =
                    center + RandomPoints::on_unit_sphere() * self.placement_radius.get();
                asteroid
                    .client_game_object_base()
                    .effects
                    .remove(&asteroid.effect);
                asteroid.set_collisions(false);
                asteroid.place(
                    position,
                    self.max_velocity.get(),
                    self.max_angular_velocity.get(),
                );
                asteroid.set_collisions(true);
                asteroid.start_effect(&self.required_archetype());
                asteroid.has_position.set(true);
                asteroid.alive.set(true);
                asteroid
                    .alpha
                    .set(((outer_squared - f64::from(radius_squared)) / fade_squared) as f32);
                self.any_visible.set(true);
            } else if asteroid.is_some() {
                self.release_asteroid(asteroid_index);
            }
        }
    }
    pub fn draw(
        &self,
        camera: Option<&Rc<dyn IRenderCamera>>,
        lit: &mut bool,
        owner: &Rc<AsteroidField>,
    ) {
        let Some(camera) = camera.filter(|_| {
            ClientConfig::is_option_on(ConfigOption::DynamicAsteroids)
                && self.asteroids.borrow().is_some()
        }) else {
            return;
        };
        self.camera_position.set(camera.position());
        if !self.any_visible.get() {
            return;
        }

        let buffers = self.buffers.borrow().clone();
        let vertex_count = self.vertex_description.borrow().vertex_count;
        let prepared = {
            let vertices = buffers.as_ref().map(|buffers| buffers.vertices.borrow());
            AsteroidRendering::prepare_vertex_buffer(
                &mut self.vertex_buffer.borrow_mut(),
                vertices.as_ref().map(|vertices| vertices.as_slice()),
                vertex_count,
            )
        };
        if !prepared {
            Log::warning("could not lock the vertex buffer for dynamic asteroids");
            return;
        }

        let applied = self.material.borrow().clone();
        if let Some(applied) = applied.filter(|applied| !applied.is_batched()) {
            applied.apply(None);
        }
        let pipeline = RenderHost::pipeline();
        let alpha_reference = {
            let mut pipeline = pipeline.borrow_mut();
            MaterialStates::lit(pipeline.states(), false);
            std::mem::replace(&mut pipeline.states().alpha_reference, 5)
        };

        let mut translucent = false;
        let mut material = Material::default();
        let diffuse = self.diffuse.get();
        material.diffuse.x = diffuse.x;
        material.diffuse.y = diffuse.y;
        material.diffuse.z = diffuse.z;
        if ClientConfig::is_option_on(ConfigOption::Lighting) {
            let ambient = self.ambient.get();
            material.ambient.x = ambient.x;
            material.ambient.y = ambient.y;
            material.ambient.z = ambient.z;
        } else {
            material.ambient = material.diffuse;
        }

        let view = camera.inverse_transform();
        for asteroid_index in 0..self.slot_count.get() {
            let Some(asteroid) = self.slot(asteroid_index).filter(|asteroid| {
                asteroid.alive.get()
                    && asteroid
                        .alpha
                        .get()
                        .partial_cmp(&0.005)
                        .is_none_or(Ordering::is_gt)
            }) else {
                continue;
            };

            if !*lit {
                owner.set_lights(camera, 100.0);
                *lit = true;
            }

            let transform = asteroid.get_transform();
            pipeline
                .borrow_mut()
                .set_object_transform(&view, &transform, true, None);

            material.diffuse.w = asteroid.alpha.get();
            if 1.0 > material.diffuse.w {
                if !translucent {
                    AsteroidRendering::set_lit_states(true);
                    translucent = true;
                }
            } else {
                AsteroidRendering::set_lit_states(false);
                translucent = false;
            }
            let buffers = Required::require(buffers.as_ref());
            {
                let mut pipeline = pipeline.borrow_mut();
                pipeline.set_material(&material);
                pipeline.draw_indexed_vertex_buffer(
                    self.primitive_type.get(),
                    &self.vertex_buffer.borrow(),
                    0,
                    vertex_count as u32,
                    &buffers.indices.borrow(),
                    buffers.index_count.get(),
                );
            }
            asteroid.set_strength(material.diffuse.w);
            asteroid.client_game_object_base().effects.purge();
        }
        let mut pipeline = pipeline.borrow_mut();
        pipeline.states().alpha_reference = alpha_reference;
        MaterialStates::lit(pipeline.states(), false);
    }
    pub fn create_asteroid(&self) -> Rc<ClientAsteroidDynamicAsteroid> {
        let asteroid = ClientAsteroidDynamicAsteroid::new(Some(self.rc()));
        asteroid.make_common_object(&self.required_archetype());
        let parameters = Rc::new_cyclic(|this| DynamicAsteroidCreateParameters {
            this: this.clone(),
            system: CurrentSystem::get_id(),
        });
        DynamicAsteroid::cast(Some(&asteroid.required_common_object()))
            .expect("Specified cast is not valid.")
            .initialize(&parameters);
        asteroid.set_collisions(false);
        asteroid.on_created();
        ObjectDatabase::add(&asteroid.client_game_object_rc());
        asteroid.alive.set(false);
        asteroid.has_position.set(false);
        asteroid
    }
}
