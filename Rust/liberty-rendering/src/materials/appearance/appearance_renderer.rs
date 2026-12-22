use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::{Transform, Vector};
use liberty_engine::scene::{ComponentSlot, EngineInstance, EngineInstanceRef};
use liberty_graphics::{
    CompareFunction, CullMode, PipelineTexture, RenderPipelineRef, ScopedState,
};
use liberty_platform::{DacomCrc, FloatConversion, Log, PrimitiveType};

use crate::PipelineExtensions;
use crate::materials::appearance::shadow_vertex::ShadowVertex;
use crate::materials::appearance::{
    AppearanceInstance, AppearanceMaterial, AppearanceValue, BackdropCamera, ShadowTexture,
};
use crate::materials::{
    AppearanceColor, AppearanceColorSlot, MaterialRef, MaterialServices, MaterialStates,
};
use crate::meshes::{IMesh, LodMode, RenderManager, RenderOptions, VMeshWire, VMeshWireframe};

const MATERIAL_NAMES: [&str; 9] = [
    "ColorizeMaterial",
    "WireMaterial",
    "WireMaterial2",
    "CloakMaterial",
    "EnvMapMaterial",
    "BackdropMaterial",
    "StarsphereMaterial",
    "ShadowMaterial",
    "VisibleCounterMaterial",
];

const SHADOW_MAX_HEIGHT: f32 = 50.0;

const SHADOW_ALPHA: f32 = 0.6;

const SHADOW_FADE_START: f32 = 0.8;

const SHADOW_GROW_FACTOR: f32 = 4.0;

const SHADOW_GROW_BASE: f64 = 0.8;

const SHADOW_DEFAULT_OFFSET: f32 = -0.1;

const SHADOW_DEFAULT_X: f32 = 0.28;

const SHADOW_DEFAULT_Z: f32 = 0.24;

const SHADOW_DEFAULT_BOTTOM: f32 = 0.05;

const VERTICES_PER_QUAD: usize = 6;

const CORNER_MAP_COORDINATES: [(f32, f32); 4] = [(0.0, 0.0), (0.0, 1.0), (1.0, 1.0), (1.0, 0.0)];

const QUAD_CORNERS: [usize; 6] = [0, 1, 2, 3, 0, 2];

static VALUES: ComponentSlot<AppearanceValue> = ComponentSlot::new();

pub struct AppearanceRenderer {
    services: Rc<MaterialServices>,
    renderer: Rc<RenderManager>,
    wires: Option<Rc<VMeshWire>>,
    materials: RefCell<Vec<Option<MaterialRef>>>,
    shadow_vertices: RefCell<Vec<ShadowVertex>>,
}

impl AppearanceRenderer {
    pub fn new(
        services: &Rc<MaterialServices>,
        renderer: &Rc<RenderManager>,
        wires: Option<&Rc<VMeshWire>>,
    ) -> Rc<AppearanceRenderer> {
        Rc::new(AppearanceRenderer {
            services: services.clone(),
            renderer: renderer.clone(),
            wires: wires.cloned(),
            materials: RefCell::new(vec![None; MATERIAL_NAMES.len()]),
            shadow_vertices: RefCell::new(Vec::new()),
        })
    }

    fn pipeline(&self) -> &RenderPipelineRef {
        self.services.pipeline()
    }

    pub fn initialize(self: &Rc<Self>) {
        self.services.set_instances(Some(self));
        let library = self.services.library();
        for (index, name) in MATERIAL_NAMES.iter().enumerate() {
            let material = library.create_material(name, name);
            let missing = material.is_none();
            self.materials.borrow_mut()[index] = material;
            if missing {
                Log::error(&format!(
                    "FLMaterials: couldnt create override material {name}"
                ));
            } else {
                library.remove_material(DacomCrc::compute_str(name));
            }
        }
    }

    pub fn set_value(&self, instance: Option<&EngineInstanceRef>, value: AppearanceValue) {
        let Some(instance) = instance else {
            return;
        };
        instance.set(&VALUES, value);
    }

    pub fn get_value(&self, instance: Option<&EngineInstanceRef>) -> Option<AppearanceValue> {
        EngineInstance::live(instance)?.try_get(&VALUES)
    }

    pub fn restore(&self, instance: Option<&EngineInstanceRef>) {
        let Some(instance) = instance else {
            return;
        };
        instance.clear(&VALUES);
    }

    pub fn get_material(&self, r#type: AppearanceMaterial) -> Option<MaterialRef> {
        self.materials
            .borrow()
            .get(r#type as usize)
            .cloned()
            .flatten()
    }

    pub fn render_backdrop(
        &self,
        camera: &dyn IRenderCamera,
        instance: Option<&EngineInstanceRef>,
    ) {
        let mut camera_proxy = BackdropCamera::new();
        camera_proxy.begin(camera, true, false, &mut self.pipeline().borrow_mut());
        let material = self.get_material(AppearanceMaterial::Backdrop);
        self.renderer.render_instance(
            &camera_proxy,
            instance,
            1.0,
            RenderOptions::default(),
            None,
            material.as_ref(),
        );
        camera_proxy.end(&mut self.pipeline().borrow_mut());
    }

    pub fn render_starsphere(
        &self,
        camera: &dyn IRenderCamera,
        instance: Option<&EngineInstanceRef>,
    ) {
        let _ambient =
            ScopedState::new(self.pipeline(), |states| &mut states.ambient, 0xFFFFFFFFu32);
        let mut camera_proxy = BackdropCamera::new();
        camera_proxy.begin(camera, false, true, &mut self.pipeline().borrow_mut());
        let material = self.get_material(AppearanceMaterial::Starsphere);
        self.renderer.render_instance(
            &camera_proxy,
            instance,
            1.0,
            RenderOptions {
                lod: LodMode::Current,
                ..RenderOptions::default()
            },
            None,
            material.as_ref(),
        );
        camera_proxy.end(&mut self.pipeline().borrow_mut());
    }

    pub fn render_object_shadows(
        &self,
        camera: &dyn IRenderCamera,
        instances: &[AppearanceInstance],
    ) {
        self.draw_shadows(camera, instances, true, false, true, true);
    }

    pub fn render_character_shadows(
        &self,
        camera: &dyn IRenderCamera,
        instances: &[AppearanceInstance],
    ) {
        self.draw_shadows(camera, instances, false, true, false, false);
    }

    pub fn try_get_root_value(
        &self,
        instance: Option<&EngineInstanceRef>,
    ) -> Option<AppearanceValue> {
        let root = EngineInstance::live(instance).map(|live| live.root());
        self.get_value(root.as_ref())
    }

    pub fn try_get_appearance_color(
        &self,
        instance: Option<&EngineInstanceRef>,
    ) -> Option<AppearanceColor> {
        let source = EngineInstance::live(instance)?.color_source()?;
        Some(source.appearance_color())
    }

    pub fn find_wireframe(
        &self,
        instance: Option<&EngineInstanceRef>,
    ) -> Option<Rc<VMeshWireframe>> {
        self.wires.as_ref()?.query_instance(instance)
    }

    pub fn find_mesh(&self, instance: Option<&EngineInstanceRef>) -> Option<Rc<dyn IMesh>> {
        self.renderer.instance_mesh(instance)
    }

    fn draw_shadows(
        &self,
        camera: &dyn IRenderCamera,
        instances: &[AppearanceInstance],
        use_bounds: bool,
        lift: bool,
        grow: bool,
        fade: bool,
    ) {
        let pipeline = self.pipeline();
        if !pipeline.borrow().abilities().depth_bias() || instances.is_empty() {
            return;
        }

        let mut shadow = ShadowTexture::new();
        shadow.initialize(Some(self.services.textures()));
        if *shadow.texture() == PipelineTexture::none() {
            shadow.release();
            return;
        }

        {
            let mut borrowed = pipeline.borrow_mut();
            MaterialStates::unlit(borrowed.states(), true);
            borrowed.set_model_view_transform(&camera.inverse_transform());
        }

        {
            let _z_function = ScopedState::new(
                pipeline,
                |states| &mut states.z_function,
                CompareFunction::LessEqual,
            );
            let _cull_mode =
                ScopedState::new(pipeline, |states| &mut states.cull_mode, CullMode::None);
            let _z_bias = ScopedState::new(pipeline, |states| &mut states.z_bias, 4u32);
            let _z_write_enable =
                ScopedState::new(pipeline, |states| &mut states.z_write_enable, false);

            {
                let mut borrowed = pipeline.borrow_mut();
                borrowed.stage(0).texture_coordinate_index = 0;
                borrowed.set_texture(0, shadow.texture());
                MaterialStates::modulate_current(borrowed.stage(0));
                MaterialStates::disable(borrowed.stage(1));
            }
            self.draw_shadow_quads(pipeline, instances, use_bounds, lift, grow, fade);
        }
        shadow.release();
    }

    fn draw_shadow_quads(
        &self,
        pipeline: &RenderPipelineRef,
        instances: &[AppearanceInstance],
        use_bounds: bool,
        lift: bool,
        grow: bool,
        fade: bool,
    ) {
        let mut shadow_vertices = self.shadow_vertices.borrow_mut();
        if shadow_vertices.len() < instances.len() * VERTICES_PER_QUAD {
            *shadow_vertices = vec![ShadowVertex::default(); instances.len() * VERTICES_PER_QUAD];
        }
        let mut written = 0usize;
        let mut r#box = [0.0f32; 6];
        let mut corners = [Vector::default(); 4];

        for shadow in instances {
            let instance = EngineInstance::live(shadow.instance.as_ref());
            let transform = instance
                .as_ref()
                .map(|instance| instance.transform())
                .unwrap_or(Transform::identity());
            let mut center = transform.translation;

            if !use_bounds
                || instance.is_none()
                || !self.renderer.get_bounding_box(
                    instance.as_ref().map(|instance| instance.archetype()),
                    1.0,
                    &mut r#box,
                )
            {
                r#box[0] = SHADOW_DEFAULT_X;
                r#box[1] = -SHADOW_DEFAULT_X;
                r#box[2] = 0.0;
                r#box[3] = SHADOW_DEFAULT_BOTTOM;
                r#box[4] = SHADOW_DEFAULT_Z;
                r#box[5] = -SHADOW_DEFAULT_Z;
                center += transform.orientation.get_k() * SHADOW_DEFAULT_OFFSET;
            }

            let mut height = shadow.floor_height;
            if lift {
                height += r#box[3];
            }
            let mut depth = center.y - height;
            if depth < 0.0 {
                depth = 0.0;
            }
            if depth > SHADOW_MAX_HEIGHT {
                continue;
            }

            let depth_fraction = depth / SHADOW_MAX_HEIGHT;
            let scale = if grow {
                ((depth_fraction * depth_fraction * SHADOW_GROW_FACTOR) as f64 + SHADOW_GROW_BASE)
                    as f32
            } else {
                1.0
            };
            let mut alpha = SHADOW_ALPHA;
            if fade {
                alpha = SHADOW_FADE_START - depth_fraction;
                if alpha < 0.0 {
                    continue;
                }
                if alpha > 1.0 {
                    alpha = 1.0;
                }
            }
            if alpha.partial_cmp(&0.0) != Some(Ordering::Greater) {
                continue;
            }

            let color = ((FloatConversion::float_to_int(alpha * alpha * 255.0) as u32) & 0xFF)
                << 24
                | 0x00FFFFFF;

            let forward = transform.orientation.get_k();
            let angle = forward.x.atan2(forward.z) as f64;
            let scaled_sine = (angle.sin() * scale as f64) as f32;
            let scaled_cosine = (angle.cos() * scale as f64) as f32;

            let width = r#box[0] - r#box[1];
            let length = r#box[4] - r#box[5];
            let center_x = center.x + (0.5 * width as f64 + r#box[1] as f64) as f32;
            let center_z = center.z + (length as f64 * 0.5 + r#box[5] as f64) as f32;
            let width_cosine = width * scaled_cosine;
            let width_sine = width * scaled_sine;
            let length_cosine = length * scaled_cosine;
            let length_sine = length * scaled_sine;

            corners[0] = Vector::new(
                center_x - width_cosine + length_sine,
                height,
                center_z + (width_sine + length_cosine),
            );
            corners[1] = Vector::new(
                center_x - width_cosine - length_sine,
                height,
                (center_z + width_sine) - length_cosine,
            );
            corners[2] = Vector::new(
                center_x + width_cosine - length_sine,
                height,
                (center_z - width_sine) - length_cosine,
            );
            corners[3] = Vector::new(
                center_x + width_cosine + length_sine,
                height,
                (center_z - width_sine) + length_cosine,
            );
            for &corner in QUAD_CORNERS.iter() {
                shadow_vertices[written] = ShadowVertex::new(
                    corners[corner],
                    color,
                    CORNER_MAP_COORDINATES[corner].0,
                    CORNER_MAP_COORDINATES[corner].1,
                );
                written += 1;
            }
        }

        pipeline.borrow_mut().draw::<ShadowVertex>(
            PrimitiveType::TriangleList,
            ShadowVertex::FORMAT,
            &shadow_vertices,
            written as u32,
        );
    }
}
