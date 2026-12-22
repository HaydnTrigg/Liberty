use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::EngineLight;
use crate::common::EngineLightBase;
use crate::common::Rgb;
use crate::common::Rgba;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Csys;
use liberty_game::common::OrientationMatrices;
use liberty_platform::LightType;
use liberty_thorn::D3DLight;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SceneLight {
    pub this: Weak<Self>,
    pub light: RefCell<Option<Rc<dyn EngineLight>>>,
    pub group: Cell<u8>,
}

impl SceneLight {
    pub const MAX_FOUND_LIGHTS: i32 = 64;
    pub const LIGHTS_PER_INSTANCE: i32 = 4;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            light: RefCell::new(Default::default()),
            group: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_ambient(red: f32, green: f32, blue: f32) {
        let rgb = if !ClientConfig::is_option_on(ConfigOption::Lighting) {
            Rgb {
                r: 0xFF,
                g: 0xFF,
                b: 0xFF,
            }
        } else {
            Rgb {
                r: Rgba::component_to_byte(red),
                g: Rgba::component_to_byte(green),
                b: Rgba::component_to_byte(blue),
            }
        };
        EngineLightBase::set_ambient(rgb);
    }
    pub fn create(
        frame: &Rc<Csys>,
        values: D3DLight,
        direction: Vector,
        group: u8,
    ) -> Rc<SceneLight> {
        let light = SceneLight::new();
        let engine_light: Rc<dyn EngineLight> = EngineLightBase::new_rc(LightType::Invalid);
        *light.light.borrow_mut() = Some(engine_light.clone());

        let mut d3d = values;
        if d3d.r#type == LightType::Point {
            d3d.theta = MathConstants::PI;
            d3d.phi = MathConstants::PI;
        }
        engine_light.set_light(d3d);
        engine_light.set_position(frame.position.get());
        engine_light.set_orientation(OrientationMatrices::look_y_up(
            frame.orientation.get() * direction,
        ));
        engine_light.enable();
        light.group.set(group);
        light
    }
    pub fn destroy(light: &mut Option<Rc<SceneLight>>) {
        if let Some(light) = light.take() {
            let engine_light = light.light.borrow().clone();
            if let Some(engine_light) = engine_light {
                engine_light.delete();
            }
        }
    }
    pub fn light_instance(
        lights: &mut [Option<Rc<SceneLight>>],
        count: i32,
        instance: Option<&Rc<EngineInstance>>,
        group: u8,
        camera: Option<&Rc<dyn IRenderCamera>>,
    ) {
        let mut found: Vec<Option<Rc<dyn EngineLight>>> =
            vec![None; Self::MAX_FOUND_LIGHTS as usize];
        let mut strengths = [0.0f32; Self::MAX_FOUND_LIGHTS as usize];
        let mut found_count = Self::MAX_FOUND_LIGHTS;
        let position = instance
            .map(|instance| instance.position())
            .unwrap_or_default();
        Self::select_lights(
            &lights[..count as usize],
            position,
            group,
            Self::LIGHTS_PER_INSTANCE,
            &mut found,
            &mut strengths,
            &mut found_count,
        );
        EngineLightBase::update_all(&mut found, found_count as u32, camera, None);
    }
    pub fn lights_off() {
        EngineLightBase::disable_all();
    }
    pub fn light_strength(
        light: D3DLight,
        position: Vector,
        direction: Vector,
        point: Vector,
        strength: &mut f32,
    ) -> bool {
        if light.r#type == LightType::Directional {
            *strength = 3.0;
            return true;
        }

        let range_squared = (light.range * light.range) as f64;
        if range_squared as f32 == 0.0 {
            *strength = 0.0;
            return false;
        }

        let offset = point - position;
        let distance_squared = offset.magnitude_squared();
        let mut scale = 2.0f32;
        if light.r#type != LightType::Point && distance_squared as f64 >= 0.00001 {
            let cosine =
                (Vector::dot(direction, offset) as f64 / (distance_squared as f64).sqrt()) as f32;
            if ((light.phi * 0.5) as f64).cos() >= cosine as f64 {
                scale = cosine;
            }
        }
        *strength = (scale as f64 - distance_squared as f64 / range_squared) as f32;
        true
    }
    pub fn select_lights(
        lights: &[Option<Rc<SceneLight>>],
        point: Vector,
        group: u8,
        max: i32,
        found: &mut [Option<Rc<dyn EngineLight>>],
        strengths: &mut [f32],
        found_count: &mut i32,
    ) {
        let size = *found_count;
        for found_index in 0..size as usize {
            found[found_index] = None;
            strengths[found_index] = 0.0;
        }
        *found_count = 0;

        for light in lights {
            let Some(light) = light.clone() else {
                continue;
            };
            let Some(engine_light) = light.light.borrow().clone() else {
                continue;
            };
            if light.group.get() != group {
                continue;
            }

            let mut strength = 0.0f32;
            let base = engine_light.engine_light_base();
            if !Self::light_strength(
                base.light.get(),
                base.transform.get().translation,
                engine_light.get_direction(),
                point,
                &mut strength,
            ) {
                continue;
            }

            let mut place = 0;
            while place < *found_count && strength < strengths[place as usize] {
                place += 1;
            }
            if place == size {
                continue;
            }
            if *found_count < size {
                *found_count += 1;
            }
            let mut slot = *found_count - 1;
            while slot > place {
                found[slot as usize] = found[slot as usize - 1].clone();
                strengths[slot as usize] = strengths[slot as usize - 1];
                slot -= 1;
            }
            found[place as usize] = Some(engine_light);
            strengths[place as usize] = strength;
        }

        if *found_count > max {
            *found_count = max;
        }
    }
}
