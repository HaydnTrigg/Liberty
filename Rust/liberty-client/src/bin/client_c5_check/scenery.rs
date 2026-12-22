use crate::Setup;
use bytemuck::Pod;
use liberty_client::ClientConfig;
use liberty_client::ConfigOption;
use liberty_client::PerformanceOptions;
use liberty_client::common::ArchetypeClientFactory;
use liberty_client::common::ArchetypeClientIniSound;
use liberty_client::common::CameraDistances;
use liberty_client::common::DisplayManager;
use liberty_client::common::EffectArchetype;
use liberty_client::common::EngineCamera;
use liberty_client::common::EngineCameraBase;
use liberty_client::common::EngineLightBase;
use liberty_client::common::GlCapability;
use liberty_client::common::GraphLibrary;
use liberty_client::common::ModelLibraryRegister;
use liberty_client::common::OpenGl;
use liberty_client::common::PrimitiveMode;
use liberty_client::common::Rgb;
use liberty_client::common::Shape;
use liberty_client::flight::*;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IEngineComponent;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::profile::ProfileFile;
use liberty_files::profile::ProfileSection;
use liberty_game::GameRandom;
use liberty_game::common::ArchetypeIClientObjectFactory;
use liberty_game::common::CommonAsteroids;
use liberty_game::common::DataConfig;
use liberty_game::common::GameMode;
use liberty_game::common::GameObjectBase;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::Solar;
use liberty_game::common::StringId;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystem;
use liberty_graphics::BuffersInfo;
use liberty_graphics::ColorDepth;
use liberty_graphics::CullMode;
use liberty_graphics::DrawTrace;
use liberty_graphics::RenderPipeline;
use liberty_graphics::RenderPipelineRef;
use liberty_graphics::textures::TextureLibrary;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::IAppearanceColor;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

const WIDTH: i32 = 640;
const HEIGHT: i32 = 480;
const DETAILED: [&str; 6] = ["li01", "br04", "rh02", "ku07", "ew03", "st03"];
const HASH_START: u64 = 14695981039346656037;
const HASH_FACTOR: u64 = 1099511628211;

#[derive(Default)]
struct Numbers {
    values: Vec<u32>,
}

impl Numbers {
    fn add(&mut self, values: &[f32]) -> &mut Self {
        self.values.extend(values.iter().map(|value| {
            if value.is_nan() {
                0x7FC00000
            } else {
                value.to_bits()
            }
        }));
        self
    }

    fn int(&mut self, values: &[i32]) -> &mut Self {
        self.values.extend(values.iter().map(|value| *value as u32));
        self
    }

    fn flag(&mut self, values: &[bool]) -> &mut Self {
        self.values
            .extend(values.iter().map(|value| u32::from(*value)));
        self
    }

    fn vector(&mut self, values: &[Vector]) -> &mut Self {
        for value in values {
            self.add(&[value.x, value.y, value.z]);
        }
        self
    }

    fn color(&mut self, value: Rgb) -> &mut Self {
        self.int(&[i32::from(value.r), i32::from(value.g), i32::from(value.b)])
    }

    fn shape(&mut self, shape: &Option<Rc<Shape>>) -> &mut Self {
        self.flag(&[shape.is_some()]);
        if let Some(shape) = shape {
            self.add(&[
                shape.u0.get(),
                shape.v0.get(),
                shape.u1.get(),
                shape.v1.get(),
            ])
            .int(&[shape.width.get(), shape.height.get()]);
        }
        self
    }

    fn split(&mut self, value: u64) -> &mut Self {
        self.int(&[value as i32, (value >> 32) as i32])
    }

    fn hash(&self) -> u64 {
        self.values.iter().fold(HASH_START, |hash, value| {
            (hash ^ u64::from(*value)).wrapping_mul(HASH_FACTOR)
        })
    }
}

type Fill = Box<dyn Fn(&mut Numbers)>;

struct Check {
    out: RefCell<String>,
    trace: Rc<RefCell<DrawTrace>>,
    camera: Rc<GameCameraBase>,
    render_camera: Rc<dyn IRenderCamera>,
    verbose: bool,
    full: Cell<bool>,
}

fn bytes<T: Pod>(items: &[T]) -> u64 {
    bytemuck::cast_slice::<T, u8>(items)
        .iter()
        .fold(HASH_START, |hash, value| {
            (hash ^ u64::from(*value)).wrapping_mul(HASH_FACTOR)
        })
}

fn floats(values: &[f32]) -> String {
    values
        .iter()
        .map(|value| format!("{:08X}", value.to_bits()))
        .collect::<Vec<_>>()
        .join(",")
}

fn cloud_numbers(numbers: &mut Numbers, cloud: &RingClouds) {
    numbers
        .int(&[
            cloud.puff_count.get(),
            cloud.built_puff_count.get(),
            cloud.target_shown_count.get(),
            cloud.shown_count.get(),
            cloud.shape_count.get(),
        ])
        .add(&[
            cloud.density.get(),
            cloud.lightning_gap.get(),
            cloud.lightning_duration.get(),
            cloud.puff_radius.get(),
            cloud.radius_scale.get(),
            cloud.puff_drift.get(),
            cloud.puff_max_alpha.get(),
            cloud.center_distance.get(),
            cloud.edge_distance.get(),
            cloud.max_distance.get(),
            cloud.light_range.get(),
            cloud.lightning_intensity.get(),
            cloud.fog_fade.get(),
            cloud.spread.get(),
            cloud.full_alpha_fog_amount.get(),
            cloud.all_puffs_fog_amount.get(),
            cloud.spawn_anywhere_fog_amount.get(),
        ]);
    numbers
        .vector(&[
            cloud.up_axis.get(),
            cloud.lightning_color.get(),
            cloud.center.get(),
        ])
        .vector(&cloud.colors.borrow())
        .add(&cloud.near_fade_distances.borrow());
    numbers
        .add(&cloud.shape_weights.borrow())
        .flag(&[cloud.loaded.get(), cloud.disable_lightning_flash.get()]);
    for shape in cloud.puff_shapes.borrow().iter() {
        numbers.shape(shape);
    }
    for puff in cloud.puffs.borrow().iter() {
        numbers.vector(&[
            puff.position.get(),
            puff.color.get(),
            puff.flash_position.get(),
            puff.flash_up.get(),
            puff.drift.get(),
        ]);
        numbers
            .add(&[
                puff.size.get(),
                puff.flash_time.get(),
                puff.flash_brightness.get(),
                puff.depth.get(),
            ])
            .int(&[puff.shape.get()])
            .flag(&[puff.placed.get(), puff.hidden.get()]);
    }
}

fn nebula_numbers(numbers: &mut Numbers, nebula: &NebulaeNebula) {
    numbers.add(&[
        nebula.frame_time.get(),
        nebula.age.get(),
        nebula.sort_timer.get(),
        nebula.turn_timer.get(),
        nebula.bit_radius.get(),
        nebula.opacity.get(),
        nebula.detail_opacity.get(),
        nebula.min_radius_scale.get(),
        nebula.max_radius_scale.get(),
        nebula.equator_bias.get(),
        nebula.move_bit_percent.get(),
        nebula.fog_flash_gap.get(),
        nebula.fog_flash_duration.get(),
        nebula.fog_flash_timer.get(),
        nebula.fog_flash_intensity.get(),
        nebula.light_gap.get(),
        nebula.light_duration.get(),
        nebula.light_timer.get(),
        nebula.light_intensity.get(),
        nebula.light_flash_bonus.get(),
        nebula.fog_amount.get(),
        nebula.fog_distance.get(),
        nebula.fog_near.get(),
        nebula.fog_start.get(),
        nebula.fade_distance.get(),
        nebula.min_far_clip,
        nebula.sun_burnthrough_intensity.get(),
        nebula.sun_burnthrough_scaler.get(),
    ]);
    numbers.int(&[
        nebula.shape_count.get(),
        nebula.plane_slices.get(),
        nebula.min_bits.get(),
        nebula.max_bits.get(),
        nebula.puff_count.get(),
    ]);
    numbers.flag(&[
        nebula.edge_fade,
        nebula.fog_flashing.get(),
        nebula.fog_drawn_full.get(),
        nebula.loaded.get(),
        nebula.has_ambient.get(),
    ]);
    numbers
        .vector(&[
            nebula.exterior_color.get(),
            nebula.fog_flash_tint.get(),
            nebula.light_color.get(),
            nebula.fog_color.get(),
        ])
        .color(nebula.ambient.get());
    numbers
        .shape(&nebula.fill_shape.borrow())
        .add(&nebula.puff_shape_weights.borrow());
    for shape in nebula.puff_shapes.borrow().iter() {
        numbers.shape(shape);
    }
    for puff in nebula.puffs.borrow().iter() {
        numbers
            .vector(&[puff.position.get(), puff.up_direction.get()])
            .add(&[puff.radius.get()])
            .shape(&puff.shape.borrow());
    }
    let shell = &nebula.zone_shell;
    numbers
        .flag(&[shell.zone.borrow().is_some(), shell.has_model.get()])
        .add(&[shell.immersion.get()]);
    for (id, model) in nebula.shell_models.borrow().iter() {
        numbers
            .int(&[*id as i32])
            .vector(&[model.color.get(), model.base_color.get()])
            .add(&[model.alpha.get(), model.scale.get(), model.base_alpha.get()])
            .flag(&[model.handle.is_valid()]);
        let appearance = model.appearance_color();
        numbers.add(&[
            appearance.color.x,
            appearance.color.y,
            appearance.color.z,
            appearance.color.w,
            appearance.opacity,
        ]);
    }
    let lightning = &nebula.lightning;
    numbers
        .flag(&[lightning.active.get()])
        .add(&[lightning.timer.get(), lightning.gap.get()])
        .vector(&[lightning.color.get()]);
    let light = nebula.lightning_light.borrow().clone();
    numbers.flag(&[light.is_some()]);
    if let Some(light) = light {
        let base = light.engine_light_base();
        numbers
            .flag(&[base.enabled.get(), base.active.get()])
            .vector(&[
                base.color.get(),
                light.get_direction(),
                base.transform.get().translation,
            ])
            .add(&[base.light.get().range]);
    }
    for cloud in nebula.clouds.borrow().iter() {
        cloud_numbers(numbers, cloud);
    }
}

fn piece_numbers(numbers: &mut Numbers, group: &PieceGroup) {
    numbers.shape(&group.shape.borrow()).add(&[
        group.ambient_intensity.get(),
        group.texture_aspect.get(),
        group.height.get(),
        group.near_fraction.get(),
        group.fade_near_out.get(),
        group.fade_near_in.get(),
        group.fade_far_in.get(),
        group.fade_far_out.get(),
        group.offset.get(),
    ]);
    numbers.vector(&[
        group.diffuse.get(),
        group.ambient.get(),
        group.color_shift.get(),
        group.color.get(),
    ]);
    numbers.int(&[
        group.cell_count.get(),
        group.vertex_increase.get(),
        group.cull_mode.get().0,
        group.piece_count.get(),
        group.first_piece.get(),
        group.unlit_frames.get(),
    ]);
    numbers.flag(&[group.offset_percent.get(), group.lit.get()]);
    for cell in group.cells.borrow().iter() {
        numbers
            .vector(&[
                cell.position.get(),
                cell.normal.get(),
                cell.front_color.get(),
                cell.back_color.get(),
            ])
            .add(&[cell.half_height.get(), cell.fade.get()])
            .flag(&[cell.facing.get()]);
    }
    for piece in group.pieces.borrow().iter() {
        numbers
            .int(&[piece.start.get(), piece.end.get()])
            .vector(&[piece.position.get()])
            .add(&[piece.radius.get()]);
    }
}

fn billboard_numbers(numbers: &mut Numbers, billboards: &AsteroidBillboards) {
    numbers.add(&[
        billboards.sphere_radius.get(),
        billboards.sphere_distance.get(),
        billboards.start_distance.get(),
        billboards.field_share.get(),
        billboards.min_size.get(),
        billboards.max_size.get(),
        billboards.fade_distance.get(),
        billboards.fade_percent.get(),
        billboards.full_alpha_depth.get(),
        billboards.zero_alpha_depth.get(),
        billboards.ambient_intensity.get(),
        billboards.density.get(),
        billboards.distance_scale.get(),
    ]);
    numbers
        .int(&[
            billboards.full_density_count.get(),
            billboards.rock_count.get(),
            billboards.max_suns,
        ])
        .shape(&billboards.shape.borrow());
    numbers
        .vector(&[
            billboards.up_axis.get(),
            billboards.diffuse.get(),
            billboards.ambient.get(),
            billboards.color_shift.get(),
        ])
        .flag(&[billboards.loaded.get()]);
    for rock in billboards.rocks.borrow().iter() {
        numbers
            .vector(&[rock.position.get()])
            .add(&[rock.size.get(), rock.alpha.get(), rock.index_fraction.get()])
            .flag(&[rock.shown.get()])
            .flag(&rock.flips.borrow());
    }
}

fn manager_numbers(numbers: &mut Numbers, manager: &DynamicAsteroidManager) {
    numbers
        .int(&[
            manager.full_density_count.get(),
            manager.slot_count.get(),
            manager.vertex_count.get(),
            manager.primitive_type.get().0 as i32,
        ])
        .add(&[
            manager.max_velocity.get(),
            manager.max_angular_velocity.get(),
            manager.placement_radius.get(),
            manager.placement_offset.get(),
            manager.density.get(),
            manager.inverse_density.get(),
        ]);
    numbers.vector(&[
        manager.camera_position.get(),
        manager.diffuse.get(),
        manager.ambient.get(),
        manager.color_shift.get(),
    ]);
    let buffers = manager.buffers.borrow().clone();
    let asteroids = manager.asteroids.borrow().clone();
    numbers.flag(&[
        manager.active.get(),
        manager.any_visible.get(),
        manager.zone.borrow().is_some(),
        manager.material.borrow().is_some(),
        buffers.is_some(),
        asteroids.is_some(),
    ]);
    if let Some(buffers) = buffers {
        numbers
            .int(&[
                buffers.vertex_count.get() as i32,
                buffers.index_count.get() as i32,
            ])
            .split(bytes(&buffers.vertices.borrow()))
            .split(bytes(&buffers.indices.borrow()));
    }
    for asteroid in asteroids.unwrap_or_default() {
        numbers.flag(&[asteroid.is_some()]);
        if let Some(asteroid) = asteroid {
            let transform = asteroid.get_transform();
            numbers
                .flag(&[asteroid.alive.get(), asteroid.has_position.get()])
                .add(&[asteroid.alpha.get()]);
            numbers.vector(&[
                transform.translation,
                transform.orientation.get_i(),
                transform.orientation.get_k(),
            ]);
        }
    }
}

fn field_numbers(numbers: &mut Numbers, field: &AsteroidField) {
    numbers.int(&[
        field.cube_size.get(),
        field.fill_distance.get(),
        field.index_count.get() as i32,
        field.primitive_type.get().0 as i32,
        field.exclusion_band_piece_count.get(),
        field.managers.borrow().len() as i32,
        field.cubes.borrow().len() as i32,
        field.get_piece_count(),
    ]);
    numbers.add(&[
        field.empty_cube_frequency.get(),
        field.max_alpha.get(),
        field.exclusion_timer.get(),
        field.detail_scale.get(),
    ]);
    numbers
        .vector(&[field.diffuse_color.get(), field.ambient_color.get()])
        .color(field.ambient_increase.get());
    let nebula = field.nebula.borrow().clone();
    numbers.flag(&[
        field.test_placement.get(),
        field.loaded.get(),
        field.contains_fog.get(),
        field.has_band.get(),
        field.has_exclusion_bands.get(),
        field.has_billboards.get(),
        field.nebula_lookup_pending.get(),
        field.pieces_enabled,
        nebula.is_some(),
        field.exclusions.borrow().is_some(),
        field.material.borrow().is_some(),
        field.zone.borrow().is_some(),
        field.common_field.borrow().is_some(),
    ]);
    let index = CurrentSystem::get_nebulae()
        .iter()
        .position(|item| {
            nebula
                .as_ref()
                .is_some_and(|nebula| Rc::ptr_eq(nebula, item))
        })
        .map_or(-1, |index| index as i32);
    numbers.int(&[field.vertex_description.borrow().vertex_count, index]);
    numbers
        .split(bytes(field.vertices.borrow().as_deref().unwrap_or(&[])))
        .split(bytes(field.indices.borrow().as_deref().unwrap_or(&[])));
    let cubes = field.cubes.borrow();
    let mut sorted: Vec<_> = cubes.iter().collect();
    sorted.sort_by_key(|(id, _)| **id);
    for (id, cube) in sorted {
        numbers.int(&[*id as i32, cube.asteroids.borrow().len() as i32]);
        for (asteroid_id, asteroid) in cube.asteroids.borrow().iter() {
            numbers
                .int(&[*asteroid_id as i32])
                .vector(&[asteroid.get_position()]);
        }
    }
    for piece in 0..field.get_piece_count() {
        numbers
            .vector(&[field.get_piece_position(piece)])
            .add(&[field.get_piece_radius(piece)]);
    }
}

fn ring_numbers(numbers: &mut Numbers, ring: &PlanetaryRingsPlanetRing) {
    numbers.int(&[
        ring.segment_count.get(),
        ring.vertex_count.get(),
        ring.piece_count.get(),
        ring.detail_tile_u.get(),
        ring.clouds.borrow().len() as i32,
    ]);
    numbers
        .add(&[
            ring.transition_distance.get(),
            ring.opacity.get(),
            ring.detail_tile_v.get(),
            ring.camera_immersion.get(),
        ])
        .vector(&[ring.color.get()]);
    numbers
        .shape(&ring.shape.borrow())
        .shape(&ring.detail_shape.borrow())
        .flag(&[ring.loaded.get(), ring.zone.borrow().is_some()])
        .vector(&ring.vertices.borrow());
    for piece in ring.pieces.borrow().iter() {
        numbers
            .int(&[piece.first_segment.get(), piece.last_segment.get()])
            .vector(&[piece.center.get()])
            .add(&[piece.radius.get()]);
    }
    for cloud in ring.clouds.borrow().iter() {
        cloud_numbers(numbers, cloud);
    }
}

fn star_part_numbers(numbers: &mut Numbers, part: Option<&Rc<StarPart>>) {
    numbers.flag(&[part.is_some()]);
    if let Some(part) = part {
        numbers
            .int(&[part.shape_name.borrow().len() as i32])
            .add(&[part.radius.get()])
            .vector(&[part.inner_color.get(), part.outer_color.get()]);
        numbers
            .shape(&part.shape.borrow())
            .flag(&[part.texture_alpha.get()]);
    }
}

fn star_numbers(numbers: &mut Numbers, star: &Rc<StarEffectsStar>) {
    numbers.add(&[
        star.scale.get(),
        star.intensity_fade_in.get(),
        star.intensity_fade_out.get(),
        star.occlusion_fade_in.get(),
        star.occlusion_fade_out.get(),
        star.occlusion_fade.get(),
        star.glow_hidden.get(),
        star.frame_time.get(),
        star.visibility.get(),
        star.screen_depth.get(),
        star.screen_radius.get(),
        star.get_radius(),
    ]);
    numbers.vector(&[
        star.view_position.get(),
        star.screen_point.get(),
        star.get_center(),
    ]);
    star_part_numbers(numbers, Some(&star.glow_part));
    star_part_numbers(numbers, star.center_part.borrow().as_ref());
    let glow = &star.lens_glow;
    for entry in glow.ring.iter().chain(&glow.inner_ring) {
        numbers.add(&[
            entry.x.get(),
            entry.y.get(),
            entry.u.get(),
            entry.v.get(),
            entry.visibility.get(),
        ]);
    }
    numbers
        .int(&glow.diagonals.borrow())
        .vector(&[
            glow.inner_color.get(),
            glow.mixed_color.get(),
            glow.outer_color.get(),
        ])
        .add(&[
            glow.radius_scale.get(),
            glow.fade_in_seconds.get(),
            glow.fade_out_seconds.get(),
            glow.interior_tween.get(),
            glow.interior_ray_tween.get(),
            glow.get_value(),
        ]);
    numbers.int(&[
        glow.detail.get(),
        glow.max_detail.get(),
        glow.dropped_detail_levels.get(),
        glow.shape_name.borrow().len() as i32,
    ]);
    numbers
        .shape(&glow.shape.borrow())
        .flag(&[glow.texture_alpha.get()]);
    let flare = &star.lens_flare;
    numbers
        .int(&[flare.shape_name.borrow().len() as i32])
        .shape(&flare.shape.borrow())
        .add(&[flare.min_radius.get(), flare.max_radius.get()]);
    for bead in flare.beads.borrow().iter() {
        numbers.add(&[
            bead.position.get(),
            bead.size.get(),
            bead.r.get(),
            bead.g.get(),
            bead.b.get(),
            bead.a.get(),
        ]);
    }
    let spines = &star.spine_set;
    numbers
        .int(&[spines.shape_name.borrow().len() as i32])
        .shape(&spines.shape.borrow())
        .add(&[spines.min_radius.get(), spines.max_radius.get()]);
    let count = spines.spines.borrow().len() as i32;
    for (index, spine) in spines.spines.borrow().iter().enumerate() {
        numbers
            .add(&[
                spine.x.get(),
                spine.y.get(),
                spine.length.get(),
                spine.width.get(),
                spine.alpha.get(),
            ])
            .vector(&[spine.inner_color.get(), spine.outer_color.get()]);
        numbers.add(&[spines.get_spine_value(index as i32, count, star)]);
    }
}

fn each() -> Vec<(String, Fill)> {
    let mut items: Vec<(String, Fill)> = Vec::new();
    for (index, nebula) in CurrentSystem::get_nebulae().into_iter().enumerate() {
        items.push((
            format!("nebula {index}"),
            Box::new(move |numbers| nebula_numbers(numbers, &nebula)),
        ));
    }
    for (index, field) in AsteroidFields::all().into_iter().enumerate() {
        let band = field.band.clone();
        let billboards = field.billboards.clone();
        let exclusion_bands = field.exclusion_bands.borrow().clone();
        let managers = field.managers.borrow().clone();
        items.push((
            format!("field {index}"),
            Box::new(move |numbers| field_numbers(numbers, &field)),
        ));
        items.push((
            format!("field {index} band"),
            Box::new(move |numbers| piece_numbers(numbers, &band)),
        ));
        for group in exclusion_bands {
            items.push((
                format!("field {index} exclusion band"),
                Box::new(move |numbers| piece_numbers(numbers, &group)),
            ));
        }
        items.push((
            format!("field {index} billboards"),
            Box::new(move |numbers| billboard_numbers(numbers, &billboards)),
        ));
        for manager in managers {
            items.push((
                format!("field {index} manager"),
                Box::new(move |numbers| manager_numbers(numbers, &manager)),
            ));
        }
    }
    for (index, ring) in PlanetaryRings::rings().into_iter().enumerate() {
        items.push((
            format!("ring {index}"),
            Box::new(move |numbers| ring_numbers(numbers, &ring)),
        ));
    }
    for (index, star) in StarEffects::stars().into_iter().enumerate() {
        items.push((
            format!("star {index}"),
            Box::new(move |numbers| star_numbers(numbers, &star)),
        ));
    }
    items
}

fn direction_of(index: usize) -> Vector {
    let angle = 0.7 + index as f32 * 1.3;
    let mut direction = Vector::new(angle.cos(), 0.15 - (index % 3) as f32 * 0.1, angle.sin());
    direction.normalize();
    direction
}

fn planetary(object: &Rc<dyn ClientGameObject>) -> bool {
    Solar::cast_game_object_2(ReadOnlySpaceObject::get_common_object(&**object).as_ref())
        .expect("a solar")
        .is_planetary()
}

impl Check {
    fn text(&self, text: &str) {
        let mut out = self.out.borrow_mut();
        out.push_str(text);
        out.push('\n');
    }

    fn line(&self, name: &str, numbers: &Numbers) {
        let mut text = format!("{name} {} {:016x}", numbers.values.len(), numbers.hash());
        if self.verbose || numbers.values.len() <= 48 {
            for value in &numbers.values {
                text.push_str(&format!(" {value:08x}"));
            }
        }
        self.text(&text);
    }

    fn flush(&self, name: &str) {
        let lines = std::mem::take(self.trace.borrow_mut().lines_mut());
        let hash = lines
            .iter()
            .flat_map(|line| line.chars())
            .fold(HASH_START, |hash, character| {
                (hash ^ u64::from(character)).wrapping_mul(HASH_FACTOR)
            });
        self.text(&format!("  {name} draws {} {hash:016x}", lines.len()));
        if self.full.get() {
            for line in &lines {
                self.text(&format!("    {line}"));
            }
        }
    }

    fn vertices(&self, name: &str) {
        let state = OpenGl::state();
        let count = state.vertex_count.get();
        let hash = bytes(&state.vertices.borrow()[..count as usize]);
        self.text(&format!("  {name} gl {count} {hash:016x}"));
        self.flush(name);
    }

    fn clouds(&self, name: &str) {
        self.text(&format!(
            "  {name} clouds {:016x}",
            bytes(&RingClouds::drawn_vertices())
        ));
        self.flush(name);
    }

    fn state(&self, name: &str, separate: bool) {
        if separate || self.verbose {
            for (item, fill) in each() {
                let mut numbers = Numbers::default();
                fill(&mut numbers);
                self.line(&format!("{name} {item}"), &numbers);
            }
            return;
        }
        let mut all = Numbers::default();
        for (_, fill) in each() {
            fill(&mut all);
        }
        self.text(&format!("  state {} {:016x}", all.values.len(), all.hash()));
    }

    fn update(&self, delta: f32) {
        let camera = &self.camera;
        let system = CurrentSystem::get_id();
        ObjectDatabase::update(delta);
        PhysicsSystem::update(system, delta);
        GameLightBase::update_lights(delta);
        GameLightBase::build_tree();
        GameCamera::update(&**camera, delta);
        if let Some(asteroids) = CommonAsteroids::find(system) {
            let fields = asteroids.fields.borrow().clone();
            for field in &fields {
                field.flush_changes();
                if field.near_field(camera.position()) {
                    field.populate_asteroids(camera.position(), -camera.orientation().get_k());
                }
                field.update(delta);
            }
        }
        CurrentSystem::update(delta);
        ModelLibraryRegister::update(delta);
    }

    fn draw(&self, direct: Option<&dyn Fn(&Check)>) {
        let camera = &self.camera;
        let engine_camera = camera.engine_camera_rc();
        liberty_graphics::testing::set_detailed_trace(self.full.get());
        let pipeline = RenderHost::pipeline();
        {
            let mut pipeline = pipeline.borrow_mut();
            pipeline.begin_scene();
            pipeline.clear(true, true, None);
        }
        OpenGl::set_viewport_to_camera(Some(&self.render_camera));
        OpenGl::set_camera(Some(&self.render_camera));

        let lists = DepthSort::lists();
        lists.clear();
        camera.find_nebulae();
        if CameraNebula::state() != NebulaView::Inside {
            camera.set_clip(camera.z_near(), CameraDistances::MAX_Z_FAR);
            camera.find_asteroid_fields();
            camera.find_planet_rings();
        }
        let mut far_clip = CameraDistances::static_far_distance();
        if CameraNebula::state() == NebulaView::Inside {
            far_clip = far_clip.min(CameraNebula::required_current().get_far_clip());
        }
        camera.set_clip(camera.z_near(), far_clip);
        lists.far_distance.set(far_clip);
        let objects = LargeObjects::new();
        let mut item = objects.first();
        while let Some(object) = item {
            if planetary(&object) {
                lists.add_object(&object, &engine_camera);
            }
            item = objects.next();
        }
        lists.sort();
        let counts = DepthSort::with_static_lists(|lists| {
            lists
                .borrow()
                .iter()
                .map(|list| list.len().to_string())
                .collect::<Vec<_>>()
                .join(",")
        });
        self.text(&format!(
            "  view {:?} {} lists {counts}",
            CameraNebula::state(),
            floats(&[far_clip, CameraNebula::fade_distance_squared()])
        ));
        pipeline.borrow_mut().states().cull_mode = CullMode::Clockwise;
        if CameraNebula::state() != NebulaView::Inside {
            CurrentSystem::draw_background(Some(&self.render_camera));
        }
        self.flush("background");
        lists.draw_far(&engine_camera);
        self.flush("far");
        lists.draw(&engine_camera);
        self.flush("near");
        EngineLightBase::disable_all();
        pipeline.borrow_mut().states().lighting = false;
        OpenGl::disable(GlCapability::Fog);
        camera.draw_stars();
        self.flush("stars");
        pipeline.borrow_mut().states().ambient = 0xFFFFFFFF;
        let mut clear = [0u8; 3];
        CurrentSystem::get_clear_color(camera.position(), &mut clear);
        self.text(&format!("  clear {} {} {}", clear[0], clear[1], clear[2]));
        let current = CameraNebula::with_current(|current| current.borrow().clone());
        if let Some(current) = current {
            let fog = current.get_flashing_fog_color();
            let position = camera.position();
            self.text(&format!(
                "  fog {}",
                floats(&[
                    fog.x,
                    fog.y,
                    fog.z,
                    current.get_fog_end(position),
                    current.get_far_clip(),
                    current.get_immersion(position)
                ])
            ));
        }
        if let Some(direct) = direct {
            direct(self);
        }
        camera.engine_camera_base().cut.set(false);
        let mut pipeline = pipeline.borrow_mut();
        pipeline.end_scene();
        pipeline.present();
    }

    fn direct_nebula(&self, nebula: &NebulaeNebula) {
        let camera = &self.render_camera;
        nebula.draw_exterior(camera);
        self.vertices("exterior");
        nebula.draw_interior(camera);
        self.vertices("interior");
        nebula.draw_fog(camera);
        self.vertices("fog");
        nebula.draw_zone_shell(camera);
        self.flush("shell");
        nebula.draw_clouds(camera);
        self.clouds("clouds");
        if let Some(shape) = nebula.fill_shape.borrow().clone() {
            let center = nebula.required_zone().get_position();
            let bolt = Rc::new_cyclic(|this| LightningBolt {
                this: this.clone(),
                start: center,
                end: center + Vector::new(100.0, 300.0, -50.0),
                shape: Some(shape),
            });
            OpenGl::begin(PrimitiveMode::Quads);
            nebula.lightning.draw_bolt(&bolt, self.camera.position());
            OpenGl::end();
            self.vertices("bolt");
        }
    }

    fn direct_field(&self, field: &AsteroidField) {
        let camera = &self.render_camera;
        for piece in 0..field.get_piece_count() {
            field.draw_piece(camera, piece);
            self.vertices(&format!("piece {piece}"));
        }
        field.draw(camera);
        let rocks = AsteroidBillboards::rock_batch().written_vertices();
        self.text(&format!("  rocks {} {:016x}", rocks.len(), bytes(&rocks)));
        self.flush("field");
    }

    fn direct_ring(&self, ring: &PlanetaryRingsPlanetRing) {
        let camera = &self.render_camera;
        let builder = PlanetaryRingsPlanetRing::builder();
        for piece in 0..ring.piece_count.get() {
            ring.draw_piece(camera, piece);
            let count = builder.base.current_vertex.get();
            let hash = bytes(
                &builder
                    .base
                    .vertex_buffer
                    .borrow()
                    .as_deref()
                    .unwrap_or(&[])[..count as usize],
            );
            self.text(&format!("  piece {count} {hash:016x}"));
        }
        self.flush("pieces");
        ring.draw_clouds(camera);
        self.clouds("clouds");
    }

    fn direct_star(&self, star: &Rc<StarEffectsStar>) {
        let camera = &self.render_camera;
        star.draw(camera);
        self.vertices("parts");
        star.draw_parts(camera, 0.4, 1.75);
        self.vertices("burnthrough");
        star.draw_first(camera);
        self.vertices("first");
        star.spine_set.draw(star, 0.8);
        self.vertices("spines");
        star.lens_glow.draw(star, 0.7);
        self.vertices("glow");
        star.draw_second(camera, 0.9);
        self.vertices("second");
        let center = star.get_center();
        let objects = LargeObjects::new();
        let mut item = objects.first();
        let mut blocked = String::new();
        while let Some(object) = item {
            let position = object.get_position();
            let mut away = position - center;
            away.normalize();
            let start = position + away * 20000.0;
            blocked.push(if StarLensGlow::is_blocked(star, start, center, camera) {
                '1'
            } else {
                '0'
            });
            blocked.push(
                if StarLensGlow::hidden_at(
                    star,
                    camera,
                    camera.position(),
                    (position - camera.position()).magnitude() * 1.5,
                    star.screen_point.get(),
                ) > 0.0
                {
                    '1'
                } else {
                    '0'
                },
            );
            item = objects.next();
        }
        self.text(&format!("  blocked {blocked}"));
    }

    fn visit(&self, name: &str, position: Vector, target: Vector, direct: Option<&dyn Fn(&Check)>) {
        self.text(&format!(
            " at {name} {}",
            floats(&[position.x, position.y, position.z])
        ));
        let mut ahead = target - position;
        ahead.normalize();
        let mut side = Vector::cross(ahead, Vector::new(0.1, 0.9, 0.2));
        side.normalize();
        let moves = [
            (0.0f32, 0.0f32, 0.0f32, 0.1f32),
            (60.0, 20.0, 0.05, 0.1),
            (120.0, 500.0, 0.3, 0.35),
            (-900.0, 700.0, 1.1, 0.6),
        ];
        for (index, (sideways, forward, turn, delta)) in moves.into_iter().enumerate() {
            let place = position + side * sideways + ahead * forward;
            let look = target + side * (turn * 1000.0);
            self.camera.set_transform(Transform::new(
                OrientationMatrices::look(place - look),
                place,
            ));
            if index == 0 {
                self.camera.engine_camera_base().cut.set(true);
            }
            self.update(delta);
            self.draw(if index == 0 || index == 2 {
                direct
            } else {
                None
            });
            self.state(&format!("  {index}"), false);
        }
    }

    fn system(&self, system: &Rc<dyn UniverseStarSystem>, limit: usize) {
        let id = system.get_id();
        let nickname = system.get_nickname().unwrap_or_default();
        self.text(&format!("[{nickname}]"));
        eprintln!("{nickname}");
        self.camera.set_transform(Transform::new(
            Matrix3::identity(),
            Vector::new(0.0, 0.0, 0.0),
        ));
        GameRandom::seed(1234);
        CurrentSystem::load(id);
        self.state("load", true);
        self.full
            .set(DETAILED.contains(&nickname.to_lowercase().as_str()));
        self.trace.borrow_mut().lines_mut().clear();

        GameRandom::seed(4321);
        self.visit(
            "origin",
            Vector::new(0.0, 2000.0, 0.0),
            Vector::new(0.0, 0.0, -10000.0),
            None,
        );

        for (index, nebula) in CurrentSystem::get_nebulae()
            .into_iter()
            .take(limit)
            .enumerate()
        {
            let zone = nebula.required_zone();
            let center = zone.get_position();
            let direction = direction_of(index);
            let edge = zone.get_edge_distance(direction);
            let direct: &dyn Fn(&Check) = &|check| check.direct_nebula(&nebula);
            let fog_distance = nebula.fog_distance.get();
            let places = [
                ("far", edge * 1.5 + 6000.0),
                ("outside", edge + 200.0),
                ("edge", edge - fog_distance * 0.3),
                ("inside", edge - fog_distance * 1.3 - nebula.fog_near.get()),
                ("middle", 90.0),
            ];
            for (name, distance) in places {
                self.visit(
                    &format!("nebula {index} {name}"),
                    center + direction * distance,
                    center,
                    Some(direct),
                );
            }
            let exclusions = nebula
                .exclusions
                .borrow()
                .as_ref()
                .map_or(Vec::new(), |exclusions| exclusions.zones.borrow().clone());
            for exclusion in exclusions.iter().take(2) {
                let middle = exclusion.zone.get_position();
                let radius = exclusion.zone.get_edge_distance(direction);
                self.visit(
                    &format!("nebula {index} exclusion"),
                    middle + direction * (radius * 0.4),
                    middle,
                    Some(direct),
                );
                self.visit(
                    &format!("nebula {index} exclusion edge"),
                    middle + direction * (radius * 0.95),
                    middle,
                    Some(direct),
                );
            }
        }

        for (index, field) in AsteroidFields::all().into_iter().take(limit).enumerate() {
            let zone = field.required_zone();
            let center = zone.get_position();
            let direction = direction_of(index + 1);
            let edge = zone.get_edge_distance(direction);
            let direct: &dyn Fn(&Check) = &|check| check.direct_field(&field);
            for (name, distance) in [
                ("far", edge + 9000.0),
                ("outside", edge + 700.0),
                ("edge", edge - 400.0),
                ("inside", edge * 0.7),
            ] {
                self.visit(
                    &format!("field {index} {name}"),
                    center + direction * distance,
                    center,
                    Some(direct),
                );
            }
            let exclusion_bands = field.exclusion_bands.borrow().clone();
            for group in exclusion_bands.iter().take(1) {
                let middle = group.zone().get_position();
                self.visit(
                    &format!("field {index} exclusion band"),
                    middle + direction * (group.zone().get_edge_distance(direction) * 0.8),
                    middle,
                    Some(direct),
                );
            }
        }

        for (index, ring) in PlanetaryRings::rings().into_iter().take(limit).enumerate() {
            let zone = ring.required_zone();
            let center = zone.get_position();
            let transform = zone.get_transform();
            let size = zone.get_size();
            let middle = (size.x + size.y) * 0.5;
            let direct: &dyn Fn(&Check) = &|check| check.direct_ring(&ring);
            self.visit(
                &format!("ring {index} far"),
                transform.rotate_translate(Vector::new(middle * 2.0, middle, 0.0)),
                center,
                Some(direct),
            );
            self.visit(
                &format!("ring {index} near"),
                transform.rotate_translate(Vector::new(
                    middle,
                    size.z + ring.transition_distance.get() * 0.5,
                    0.0,
                )),
                center,
                Some(direct),
            );
            self.visit(
                &format!("ring {index} inside"),
                transform.rotate_translate(Vector::new(0.0, 0.0, middle)),
                center,
                Some(direct),
            );
        }

        for (index, star) in StarEffects::stars().into_iter().take(limit).enumerate() {
            let center = star.get_center();
            let direction = direction_of(index + 2);
            let side = Vector::cross(direction, Vector::new(0.0, 1.0, 0.0));
            let scale = star.scale.get();
            let direct: &dyn Fn(&Check) = &|check| check.direct_star(&star);
            self.visit(
                &format!("star {index} near"),
                center + direction * (scale * 6.0),
                center,
                Some(direct),
            );
            self.visit(
                &format!("star {index} middle"),
                center + direction * (scale * 25.0),
                center,
                Some(direct),
            );
            self.visit(
                &format!("star {index} far"),
                center + direction * (scale * 120.0),
                center + side * (scale * 25.0),
                Some(direct),
            );
            self.visit(
                &format!("star {index} beside"),
                center + direction * (scale * 20.0),
                center + side * (scale * 14.0),
                Some(direct),
            );
            self.visit(
                &format!("star {index} behind"),
                center + direction * (scale * 20.0),
                center + direction * (scale * 40.0),
                Some(direct),
            );
        }

        if self.full.get() {
            for detail in [0.4, 0.0, 1.0] {
                GameRandom::seed(99);
                Nebulae::set_detail(detail);
                AsteroidFields::set_detail(detail);
                StarEffects::set_detail(detail);
                CurrentSystem::set_star_sphere_detail(detail);
                self.state(&format!("detail {}", floats(&[detail])), true);
                self.visit(
                    "origin",
                    Vector::new(0.0, 2000.0, 0.0),
                    Vector::new(0.0, 0.0, -10000.0),
                    None,
                );
            }
        }

        if self.full.get() {
            ClientConfig::current().debug_option_values.borrow_mut()
                [ConfigOption::Lighting as usize] = 0;
            for (index, field) in AsteroidFields::all().into_iter().take(3).enumerate() {
                let center = field.required_zone().get_position();
                self.visit(
                    &format!("field {index} unlit"),
                    center + direction_of(index) * 500.0,
                    center,
                    Some(&|check| check.direct_field(&field)),
                );
            }
            ClientConfig::current().debug_option_values.borrow_mut()
                [ConfigOption::Lighting as usize] = 1;
        }

        GameMode::set_multiplayer(true);
        CurrentSystem::unload(None);
        GameMode::set_multiplayer(false);
        GameObjectBase::release_all();
        DepthSort::shutdown();
        EffectSystem::remove_all();
        self.text(&format!(
            "unloaded {} {} {} {} {}",
            CurrentSystem::get_nebulae().len(),
            AsteroidFields::get_count(),
            PlanetaryRings::rings().len(),
            StarEffects::stars().len(),
            RenderHost::materials().material_count()
        ));
    }
}

#[cfg(not(target_arch = "wasm32"))]
fn create_pipeline(profile: &ProfileSection) -> Option<RenderPipelineRef> {
    RenderPipeline::create(profile)
}

#[cfg(target_arch = "wasm32")]
fn create_pipeline(_profile: &ProfileSection) -> Option<RenderPipelineRef> {
    None
}

pub fn dump(setup: &Setup, out: &mut String) {
    assert!(
        ProfileFile::open_dacom(&FileSystem::join(&setup.exe, "dacom.ini")),
        "dacom.ini opens"
    );
    let dacom = ProfileFile::dacom();
    let pipeline = create_pipeline(dacom.section("RenderPipeline")).expect("a graphics device");
    let textures = TextureLibrary::new(
        dacom.section("TextureLibrary"),
        dacom.section("TextureFormatMaps"),
        &pipeline,
    );
    RenderHost::start(&pipeline, &textures);
    let engine = SceneEngine::new();
    EngineHost::set_engine(engine.clone());
    engine.add_component(RenderHost::create_deformables(&engine) as Rc<dyn IEngineComponent>);
    engine.add_component(RenderHost::renderer() as Rc<dyn IEngineComponent>);
    engine.add_component(RenderHost::wires() as Rc<dyn IEngineComponent>);
    let requested = BuffersInfo {
        width: WIDTH as u32,
        height: HEIGHT as u32,
        color_depth: ColorDepth::Bits32,
        depth_bits: 24,
        stencil_bits: 8,
        presentation_interval: 0,
        buffer_count: 2,
        flip: true,
        ..Default::default()
    };
    let mut made = BuffersInfo::default();
    assert!(
        pipeline
            .borrow_mut()
            .create_buffers(0, &requested, &mut made),
        "the buffers are made"
    );
    DisplayManager::set_screen_width(WIDTH);
    DisplayManager::set_screen_height(HEIGHT);
    let low = std::env::var("C5_LOW").is_ok();
    PerformanceOptions::with_enum_values(|values| values.borrow_mut().fill(1.0));
    PerformanceOptions::find_callback_ids_name(StringId(1624))
        .expect("the texture detail option")
        .performance_options_callback_class_base()
        .applied
        .set(if low { 0.3 } else { 1.0 });
    {
        let config = ClientConfig::current();
        let mut options = config.debug_option_values.borrow_mut();
        options.fill(1);
        options[ConfigOption::LikePetal as usize] = 0;
        options[ConfigOption::AsteroidExt as usize] = 2;
        options[ConfigOption::Ambient as usize] = 0;
    }
    GameRandom::seed(1234);

    let factory = ArchetypeClientFactory::instance() as Rc<dyn ArchetypeIClientObjectFactory>;
    DataConfig::startup(
        &FileSystem::join(&setup.exe, "Liberty.ini"),
        Some(&factory),
        None,
    );
    for file in setup.values("sounds") {
        ArchetypeClientIniSound::load_file(&DataFolder::path(&file), false);
    }
    for file in setup.values("effects") {
        EffectArchetype::load(&DataFolder::path(&file), false);
    }
    for file in setup.values("effect_shapes") {
        EffectSystem::add_shape_file(Some(&DataFolder::path(&file)));
    }
    for file in setup.values("igraph") {
        GraphLibrary::load(&DataFolder::path(&file));
    }
    JumpEffect::load();
    StarEffects::load_shapes();
    LightAnimations::load_animations(&DataFolder::path("fx\\lightanim.ini"));
    let detail = if low { 0.55 } else { 1.0 };
    StarEffects::set_detail(detail);
    Nebulae::set_detail(detail);
    AsteroidFields::set_detail(detail);

    let trace = Rc::new(RefCell::new(DrawTrace::new()));
    pipeline.borrow_mut().set_trace(Some(trace.clone()));

    let camera = GameCameraBase::new_rc();
    camera.set_pane(ViewPane::new(0, 0, WIDTH - 1, HEIGHT - 1));
    camera.set_fov_x(35.0);
    EngineCameraBase::set_current(Some(camera.clone()));

    let systems = std::env::var("C5_SYSTEMS").unwrap_or_default();
    let wanted: Vec<&str> = systems.split(',').filter(|name| !name.is_empty()).collect();
    let limit = std::env::var("C5_LIMIT").map_or(100, |limit| limit.parse().expect("a number"));
    let check = Check {
        out: RefCell::new(String::new()),
        trace,
        render_camera: camera.clone(),
        camera,
        verbose: std::env::var("C5_VERBOSE").is_ok(),
        full: Cell::new(false),
    };
    let mut system = Universe::get_first_system();
    while let Some(current) = system {
        if wanted.is_empty()
            || wanted.contains(
                &current
                    .get_nickname()
                    .unwrap_or_default()
                    .to_lowercase()
                    .as_str(),
            )
        {
            check.system(&current, limit);
        }
        system = Universe::get_next_system();
    }

    pipeline.borrow_mut().set_trace(None);
    out.push_str(&check.out.borrow());
    EngineCameraBase::set_current(None);
    drop(check);
    RenderHost::stop();
    EngineHost::set_engine(SceneEngine::new());
    drop(engine);
    pipeline.borrow_mut().dispose();
}
