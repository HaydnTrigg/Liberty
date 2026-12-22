use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::DepthStates;
use crate::common::Required;
use crate::common::Rgba;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Transform;
use liberty_engine::scene::EngineInstance;
use liberty_graphics::numerics::Vector4;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialBase;
use liberty_rendering::materials::appearance::AppearanceMaterial;
use liberty_rendering::materials::freelancer::ColorizeMaterial;
use liberty_rendering::materials::freelancer::wire_material_base;
use liberty_rendering::meshes::RenderOptions;
use std::rc::Rc;

pub struct Wireframe;

impl Wireframe {
    pub fn draw_solid(
        camera: Option<&Rc<dyn IRenderCamera>>,
        instance: Option<&Rc<EngineInstance>>,
        children: bool,
        color: Rgba,
        depth_test: bool,
        scale: f32,
        own_texture: bool,
    ) -> Visibility {
        let Some(instance) = instance else {
            return Visibility::NotVisible;
        };

        let mut material: Option<Rc<dyn MaterialBase>> = None;
        if !Wireframe::get_appearance_material(AppearanceMaterial::Colorize, &mut material) {
            return Visibility::NotVisible;
        }
        let material = material.expect("The material is set.");

        let states = DepthStates::new_depth_test(depth_test);
        Wireframe::set_color(&material, color);
        if let Some(colorize) = material.downcast_ref::<ColorizeMaterial>() {
            colorize.set_uses_own_texture(own_texture);
        }

        let result = Wireframe::draw_scaled(
            &Required::require(camera),
            Some(instance),
            scale,
            RenderOptions {
                skip_culling: true,
                skip_children: !children,
                ..Default::default()
            },
            Some(&material),
        );
        states.dispose();
        result
    }
    pub fn draw(
        camera: Option<&Rc<dyn IRenderCamera>>,
        instance: Option<&Rc<EngineInstance>>,
        children: bool,
        color: Rgba,
        depth_test: bool,
        scale: f32,
    ) {
        Wireframe::draw_appearance(
            camera,
            instance,
            AppearanceMaterial::Wire,
            RenderOptions {
                no_vertex_buffer: true,
                skip_children: !children,
                ..Default::default()
            },
            color,
            depth_test,
            scale,
        );
    }
    pub fn draw_hidden_line(
        camera: Option<&Rc<dyn IRenderCamera>>,
        instance: Option<&Rc<EngineInstance>>,
        children: bool,
        color: Rgba,
        scale: f32,
    ) {
        let black = Rgba::new_u8_u8_u8_u8(0, 0, 0, 0);
        Wireframe::draw_solid(camera, instance, children, black, false, scale, false);
        let options = RenderOptions {
            no_vertex_buffer: true,
            skip_culling: true,
            skip_children: !children,
            ..Default::default()
        };
        Wireframe::draw_appearance(
            camera,
            instance,
            AppearanceMaterial::Wire,
            options,
            color,
            true,
            scale,
        );
    }
    pub fn get_appearance_material(
        kind: AppearanceMaterial,
        material: &mut Option<Rc<dyn MaterialBase>>,
    ) -> bool {
        if RenderHost::started() {
            *material = RenderHost::appearance().get_material(kind);
            return material.is_some();
        }
        false
    }
    pub fn set_color(material: &Rc<dyn MaterialBase>, color: Rgba) {
        let value = Vector4::new(
            (f64::from(color.r) * (1.0 / 255.0)) as f32,
            (f64::from(color.g) * (1.0 / 255.0)) as f32,
            (f64::from(color.b) * (1.0 / 255.0)) as f32,
            (f64::from(color.a) * (1.0 / 255.0)) as f32,
        );
        if let Some(colorize) = material.downcast_ref::<ColorizeMaterial>() {
            colorize.set_color(value);
        } else if let Some(wire) = wire_material_base(material.as_ref()) {
            wire.set_color(value);
        }
    }
    pub fn draw_scaled(
        camera: &Rc<dyn IRenderCamera>,
        instance: Option<&Rc<EngineInstance>>,
        scale: f32,
        options: RenderOptions,
        material: Option<&Rc<dyn MaterialBase>>,
    ) -> Visibility {
        if scale != 1.0 {
            let mut transform = Transform::identity();
            transform.orientation.scale(scale);
            return RenderHost::renderer().render_instance(
                camera.as_ref(),
                instance,
                1.0,
                RenderOptions {
                    local_scale: true,
                    ..options
                },
                Some(transform),
                material,
            );
        }
        RenderHost::renderer().render_instance(
            camera.as_ref(),
            instance,
            1.0,
            options,
            None,
            material,
        )
    }
    pub fn draw_appearance(
        camera: Option<&Rc<dyn IRenderCamera>>,
        instance: Option<&Rc<EngineInstance>>,
        kind: AppearanceMaterial,
        options: RenderOptions,
        color: Rgba,
        depth_test: bool,
        scale: f32,
    ) {
        if !ClientConfig::is_option_on(ConfigOption::ShipWires) || instance.is_none() {
            return;
        }

        let mut material: Option<Rc<dyn MaterialBase>> = None;
        if !Wireframe::get_appearance_material(kind, &mut material) {
            return;
        }
        let material = material.expect("The material is set.");

        let states = DepthStates::new_depth_test(depth_test);
        Wireframe::set_color(&material, color);
        Wireframe::draw_scaled(
            &Required::require(camera),
            instance,
            scale,
            options,
            Some(&material),
        );
        states.dispose();
    }
}
