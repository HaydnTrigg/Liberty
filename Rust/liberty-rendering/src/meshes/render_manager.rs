use std::cell::{Cell, RefCell};
use std::cmp::Ordering;
use std::rc::Rc;

use liberty_engine::cameras::{IRenderCamera, Visibility};
use liberty_engine::mathematics::{Transform, Vector};
use liberty_engine::scene::{
    ComponentSlot, EngineArchetypeRef, EngineInstance, EngineInstanceRef, IEngineComponent,
};
use liberty_files::utf::UtfEntry;
use liberty_graphics::RenderPipelineRef;

use crate::materials::MaterialRef;
use crate::meshes::{IMesh, LodMode, MeshPartRef, RenderOptions, TriangleMeshArchetype};

const MULTI_LEVEL_DIRECTORY: &str = "MultiLevel";
const SWITCH_DISTANCE_FILE: &str = "Switch2";
const LEVEL_DIRECTORY_PREFIX: &str = "Level";

const SIMPLE_NEAR_DISTANCE: f32 = 0.0;
const SIMPLE_FAR_DISTANCE: f32 = 1000000.0;

pub type MeshLoader = Box<dyn Fn(&UtfEntry) -> Option<MeshPartRef>>;

static ARCHETYPES: ComponentSlot<Rc<RenderArchetype>> = ComponentSlot::new();

pub struct RenderManager {
    pipeline: RenderPipelineRef,
    loaders: Vec<MeshLoader>,
}

impl RenderManager {
    pub const BOX_MAX_Z: i32 = 4;

    pub const NO_LEVEL: i32 = -1;

    pub fn new(pipeline: &RenderPipelineRef, loaders: Vec<MeshLoader>) -> Rc<RenderManager> {
        Rc::new(RenderManager {
            pipeline: pipeline.clone(),
            loaders,
        })
    }

    pub fn part(&self, archetype: Option<&EngineArchetypeRef>) -> Option<MeshPartRef> {
        Self::find(archetype).and_then(|render_archetype| render_archetype.current())
    }

    pub fn instance_mesh(&self, instance: Option<&EngineInstanceRef>) -> Option<Rc<dyn IMesh>> {
        let (part, live) = Self::instance_part(instance)?;
        part.instance_mesh(&live)
    }

    pub fn hook_up(&self, instance: Option<&EngineInstanceRef>) {
        if let Some((part, live)) = Self::instance_part(instance) {
            part.hook_up_instance(&live);
        }
    }

    pub fn get_bounding_box(
        &self,
        archetype: Option<&EngineArchetypeRef>,
        lod_fraction: f32,
        r#box: &mut [f32],
    ) -> bool {
        let Some(level) = Self::find(archetype)
            .and_then(|render_archetype| render_archetype.at_distance(lod_fraction))
        else {
            return false;
        };
        level.get_bounding_box(r#box);
        true
    }

    pub fn get_centroid(
        &self,
        archetype: Option<&EngineArchetypeRef>,
        lod_fraction: f32,
    ) -> Option<Vector> {
        let level = Self::find(archetype)
            .and_then(|render_archetype| render_archetype.at_distance(lod_fraction))?;
        Some(level.centroid())
    }

    pub fn render_instance(
        &self,
        camera: &dyn IRenderCamera,
        instance: Option<&EngineInstanceRef>,
        lod_fraction: f32,
        options: RenderOptions,
        modifier: Option<Transform>,
        material: Option<&MaterialRef>,
    ) -> Visibility {
        if lod_fraction < 0.0 {
            return Visibility::NotVisible;
        }

        let live = EngineInstance::live(instance);
        let mut world_adjust = modifier;
        if let Some(mut adjust) = modifier
            && options.local_scale
        {
            let instance_transform = live
                .as_ref()
                .map(|live| live.transform())
                .unwrap_or(Transform::identity());
            adjust = Transform::new(adjust.orientation, adjust.rotate(adjust.translation));
            world_adjust = Some(instance_transform * adjust * instance_transform.inverse());
        }
        self.draw(
            camera,
            live.as_ref(),
            lod_fraction,
            options,
            modifier,
            world_adjust,
            material,
        )
    }

    #[allow(clippy::too_many_arguments)]
    fn draw(
        &self,
        camera: &dyn IRenderCamera,
        instance: Option<&EngineInstanceRef>,
        lod_fraction: f32,
        options: RenderOptions,
        scaling: Option<Transform>,
        world_adjust: Option<Transform>,
        material: Option<&MaterialRef>,
    ) -> Visibility {
        let instance_transform = instance
            .map(|instance| instance.transform())
            .unwrap_or(Transform::identity());
        let max_scale = match scaling {
            Some(scaled) => Self::max(
                Self::max(
                    scaled.orientation.get_i().magnitude(),
                    scaled.orientation.get_j().magnitude(),
                ),
                scaled.orientation.get_k().magnitude(),
            ),
            None => 1.0,
        };

        let mut radius = -1.0f32;
        let mut center = Vector::default();
        if let Some(instance) = instance {
            (radius, center) = instance.get_bounding_sphere(false);
        }
        if (radius as f64) < 0.001 {
            radius = 1.0;
        }
        let world_position = instance_transform * center;
        let view_position = camera.inverse_transform() * world_position;
        let depth = if view_position.z < 0.0 {
            -view_position.z
        } else {
            view_position.z
        };

        let mut visibility = if options.skip_culling {
            Visibility::FullyVisible
        } else {
            camera.object_visibility(view_position, radius * max_scale)
        };

        if visibility >= Visibility::PartiallyVisible
            && let Some(instance) = instance
            && let Some(render_archetype) = Self::find(Some(instance.archetype()))
        {
            let level_count = render_archetype.levels.borrow().len() as i32;
            let mut lod = -1;
            if options.lod == LodMode::Current {
                if render_archetype.current_lod.get() < level_count {
                    lod = render_archetype.current_lod.get();
                }
            } else if options.lod == LodMode::Relative {
                let pane = camera.pane();
                let half_width = ((pane.right - pane.left + 1) / 2) as f32;
                let horizontal_projection_constant = camera.horizontal_projection_constant();
                let z_near = camera.z_near();
                let zoom_corrected_distance =
                    half_width / (z_near * horizontal_projection_constant) / max_scale
                        * depth
                        * lod_fraction;
                lod = render_archetype.level_at(zoom_corrected_distance);
            } else if level_count > 0 {
                lod = 0;
            }

            if lod >= 0 {
                let level = render_archetype.levels.borrow()[lod as usize].clone();
                render_archetype.current_lod.set(lod);
                level.clone().select(instance);
                level.render(
                    &self.pipeline,
                    camera,
                    instance,
                    options,
                    world_adjust,
                    material,
                );
            } else {
                render_archetype.current_lod.set(level_count);
                visibility = Visibility::NotVisible;
            }
        }

        if !options.skip_children
            && let Some(instance) = instance
        {
            for child in instance.children() {
                let child_visibility = self.draw(
                    camera,
                    Some(&child),
                    lod_fraction,
                    options,
                    world_adjust,
                    world_adjust,
                    material,
                );
                if visibility != child_visibility {
                    visibility = Self::visibility_of(
                        (visibility as i32)
                            .max(child_visibility as i32)
                            .min(Visibility::PartiallyVisible as i32),
                    );
                }
            }
        }
        visibility
    }

    fn visibility_of(value: i32) -> Visibility {
        match value {
            0 => Visibility::Undetermined,
            1 => Visibility::NotVisible,
            2 => Visibility::SubPixel,
            3 => Visibility::PartiallyVisible,
            _ => Visibility::FullyVisible,
        }
    }

    pub fn lod_count_instance(&self, instance: Option<&EngineInstanceRef>) -> i32 {
        Self::instance_archetype(instance)
            .map(|render_archetype| render_archetype.levels.borrow().len() as i32)
            .unwrap_or(0)
    }

    pub fn lod_count(&self, archetype: Option<&EngineArchetypeRef>) -> i32 {
        Self::find(archetype)
            .map(|render_archetype| render_archetype.levels.borrow().len() as i32)
            .unwrap_or(0)
    }

    pub fn instance_lod(&self, instance: Option<&EngineInstanceRef>) -> i32 {
        Self::instance_archetype(instance)
            .map(|render_archetype| render_archetype.current_lod.get())
            .unwrap_or(Self::NO_LEVEL)
    }

    pub fn set_instance_lod(&self, instance: Option<&EngineInstanceRef>, lod: i32) {
        let Some(live) = EngineInstance::live(instance) else {
            return;
        };
        let Some(render_archetype) = Self::find(Some(live.archetype())) else {
            return;
        };
        let level_count = render_archetype.levels.borrow().len() as i32;
        if lod >= 0 && lod < level_count {
            let level = render_archetype.levels.borrow()[lod as usize].clone();
            if level.select(&live) {
                render_archetype.current_lod.set(lod);
            }
        } else if lod == level_count {
            render_archetype.current_lod.set(lod);
        }
    }

    pub fn set_archetype_lod(&self, archetype: Option<&EngineArchetypeRef>, lod: i32) {
        let Some(render_archetype) = Self::find(archetype) else {
            return;
        };
        if lod > render_archetype.levels.borrow().len() as i32 {
            return;
        }
        render_archetype.current_lod.set(lod);
    }

    pub fn set_archetype_lod_range(
        &self,
        archetype: Option<&EngineArchetypeRef>,
        lod: i32,
        minimum_distance: f32,
        maximum_distance: f32,
    ) {
        if minimum_distance
            .partial_cmp(&maximum_distance)
            .is_none_or(Ordering::is_gt)
        {
            return;
        }
        let Some(render_archetype) = Self::find(archetype) else {
            return;
        };
        if lod < 0 || lod >= render_archetype.levels.borrow().len() as i32 {
            return;
        }
        let mut switch_distances = render_archetype.switch_distances.borrow_mut();
        switch_distances[lod as usize] = minimum_distance;
        switch_distances[lod as usize + 1] = maximum_distance;
    }

    fn create_multi_level_archetype(
        &self,
        render_archetype: &RenderArchetype,
        directory: &UtfEntry,
    ) -> bool {
        let Some(lod_directory) = directory.directory(MULTI_LEVEL_DIRECTORY) else {
            return false;
        };

        let switch_file = lod_directory.read_all(SWITCH_DISTANCE_FILE);
        let switch_distances: Vec<f32> = match switch_file {
            None => Vec::new(),
            Some(bytes) => bytes
                .as_chunks()
                .0
                .iter()
                .copied()
                .map(f32::from_le_bytes)
                .collect(),
        };
        if !switch_distances.is_empty() {
            render_archetype.set_level_count(switch_distances.len() as i32 - 1);

            if render_archetype.level_count() > 0 {
                *render_archetype.switch_distances.borrow_mut() = switch_distances;
            }
        } else {
            render_archetype.set_level_count(1);
        }

        let level_count = render_archetype.level_count();
        let mut levels: Vec<MeshPartRef> = Vec::new();
        for lod in 0..level_count {
            let level = lod_directory
                .directory(&format!("{LEVEL_DIRECTORY_PREFIX}{lod}"))
                .and_then(|level_directory| self.create_level(&level_directory));
            let Some(level) = level else {
                for created in levels.iter().rev() {
                    created.destroy();
                }
                render_archetype.set_level_count(0);
                return false;
            };
            levels.push(level);
        }
        *render_archetype.levels.borrow_mut() = levels;
        true
    }

    fn create_simple_archetype(
        &self,
        render_archetype: &RenderArchetype,
        directory: &UtfEntry,
    ) -> bool {
        let Some(level) = self.create_level(directory) else {
            return false;
        };
        render_archetype.set_level_count(1);
        {
            let mut switch_distances = render_archetype.switch_distances.borrow_mut();
            switch_distances[0] = SIMPLE_NEAR_DISTANCE;
            switch_distances[1] = SIMPLE_FAR_DISTANCE;
        }
        *render_archetype.levels.borrow_mut() = vec![level];
        true
    }

    fn create_level(&self, directory: &UtfEntry) -> Option<MeshPartRef> {
        for loader in self.loaders.iter() {
            if let Some(part) = loader(directory) {
                return Some(part);
            }
        }
        None
    }

    fn find(archetype: Option<&EngineArchetypeRef>) -> Option<Rc<RenderArchetype>> {
        archetype.and_then(|archetype| archetype.try_get(&ARCHETYPES))
    }

    fn instance_archetype(instance: Option<&EngineInstanceRef>) -> Option<Rc<RenderArchetype>> {
        let live = EngineInstance::live(instance)?;
        Self::find(Some(live.archetype()))
    }

    fn instance_part(
        instance: Option<&EngineInstanceRef>,
    ) -> Option<(MeshPartRef, EngineInstanceRef)> {
        let live = EngineInstance::live(instance)?;
        let part = Self::find(Some(live.archetype()))?.current()?;
        Some((part, live))
    }

    fn max(first: f32, second: f32) -> f32 {
        if first < second { second } else { first }
    }
}

impl IEngineComponent for RenderManager {
    fn create_archetype(&self, archetype: &EngineArchetypeRef, directory: &UtfEntry) {
        if archetype.try_get(&ARCHETYPES).is_some() {
            return;
        }
        let render_archetype = Rc::new(RenderArchetype::new());
        if self.create_multi_level_archetype(&render_archetype, directory)
            || self.create_simple_archetype(&render_archetype, directory)
        {
            archetype.set(&ARCHETYPES, render_archetype);
        }
    }

    fn destroy_archetype(&self, archetype: &EngineArchetypeRef) {
        if let Some(render_archetype) = archetype.try_get(&ARCHETYPES) {
            archetype.clear(&ARCHETYPES);
            let levels = render_archetype.levels.borrow().clone();
            for level in levels {
                level.destroy();
            }
        }
    }

    fn create_instance(&self, instance: &EngineInstanceRef) {
        if let Some(render_archetype) = Self::find(Some(instance.archetype())) {
            let levels = render_archetype.levels.borrow().clone();
            for level in levels {
                level.clone().create_instance(instance);
            }
        }
    }

    fn destroy_instance(&self, instance: &EngineInstanceRef) {
        if let Some(render_archetype) = Self::instance_archetype(Some(instance)) {
            let levels = render_archetype.levels.borrow().clone();
            for level in levels {
                level.destroy_instance(instance);
            }
        }
    }

    fn update_instance(&self, instance: &EngineInstanceRef, seconds: f32) {
        TriangleMeshArchetype::update_instance(instance, seconds);
    }
}

struct RenderArchetype {
    levels: RefCell<Vec<MeshPartRef>>,
    level_count: Cell<i32>,
    switch_distances: RefCell<Vec<f32>>,
    current_lod: Cell<i32>,
}

impl RenderArchetype {
    fn new() -> RenderArchetype {
        RenderArchetype {
            levels: RefCell::new(Vec::new()),
            level_count: Cell::new(0),
            switch_distances: RefCell::new(Vec::new()),
            current_lod: Cell::new(0),
        }
    }

    fn level_count(&self) -> i32 {
        self.level_count.get()
    }

    fn current(&self) -> Option<MeshPartRef> {
        let levels = self.levels.borrow();
        let current = self.current_lod.get();
        if (current as u32) < levels.len() as u32 {
            Some(levels[current as usize].clone())
        } else {
            None
        }
    }

    fn set_level_count(&self, count: i32) {
        if count < 0 {
            panic!("Arithmetic operation resulted in an overflow.");
        }
        self.level_count.set(count);
        self.levels.borrow_mut().clear();
        *self.switch_distances.borrow_mut() = if count != 0 {
            vec![0.0; count as usize + 1]
        } else {
            Vec::new()
        };
        self.current_lod.set(0);
    }

    fn level_at(&self, distance: f32) -> i32 {
        if distance < 0.0 {
            return -1;
        }
        let switch_distances = self.switch_distances.borrow();
        for lod in 0..self.levels.borrow().len() {
            if switch_distances[lod + 1] >= distance {
                return lod as i32;
            }
        }
        -1
    }

    fn at_distance(&self, distance: f32) -> Option<MeshPartRef> {
        let lod = self.level_at(distance);
        if lod >= 0 {
            Some(self.levels.borrow()[lod as usize].clone())
        } else {
            None
        }
    }
}
