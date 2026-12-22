use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::EngineLightList;
use crate::common::FrameTiming;
use crate::common::Graph;
use crate::common::GraphLibrary;
use crate::common::GraphRange;
use crate::common::Required;
use crate::common::Rgb;
use crate::common::Rgba;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::IniText;
use liberty_graphics::PipelineLight;
use liberty_platform::LightType;
use liberty_platform::Log;
use liberty_platform::MessageBox;
use liberty_platform::MessageBoxStyle;
use liberty_platform::eq_ignore_case;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::pipeline_extensions::pipeline_values;
use liberty_thorn::D3DLight;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ENGINE_LIGHT_ACTIVE_LIGHTS: Rc<EngineLightList> = EngineLightBase::initial_active_lights();
}

pub struct EngineLightBase {
    pub this: Weak<Self>,
    pub pipeline_light: PipelineLight,
    pub next_active: RefCell<Option<Rc<dyn EngineLight>>>,
    pub previous_active: RefCell<Option<Rc<dyn EngineLight>>>,
    pub light: Cell<D3DLight>,
    pub transform: Cell<Transform>,
    pub color: Cell<Vector>,
    pub r#type: Cell<LightType>,
    pub effect_owned: Cell<bool>,
    pub animated: Cell<bool>,
    pub added_to_pipeline: Cell<bool>,
    pub enabled: Cell<bool>,
    pub active: Cell<bool>,
    pub has_fixed_values: Cell<bool>,
    pub ambient_curve: RefCell<Option<Rc<dyn Graph>>>,
    pub attenuation_curve: RefCell<Option<Rc<dyn Graph>>>,
    pub color_curve: RefCell<Option<Rc<dyn Graph>>>,
    pub color_period: Cell<f32>,
}

impl EngineLightBase {
    fn initial_active_lights() -> Rc<EngineLightList> {
        EngineLightList::new()
    }
    pub fn active_lights() -> Rc<EngineLightList> {
        ENGINE_LIGHT_ACTIVE_LIGHTS.with(Clone::clone)
    }
    pub fn new(light_type: LightType) -> Self {
        let pipeline_light = RenderHost::pipeline().borrow_mut().create_light();
        let value = Self {
            this: Weak::new(),
            pipeline_light,
            next_active: RefCell::new(None),
            previous_active: RefCell::new(None),
            light: Cell::new(D3DLight::default()),
            transform: Cell::new(Transform::identity()),
            color: Cell::new(Vector::default()),
            r#type: Cell::new(LightType::default()),
            effect_owned: Cell::new(false),
            animated: Cell::new(false),
            added_to_pipeline: Cell::new(false),
            enabled: Cell::new(false),
            active: Cell::new(false),
            has_fixed_values: Cell::new(false),
            ambient_curve: RefCell::new(None),
            attenuation_curve: RefCell::new(None),
            color_curve: RefCell::new(None),
            color_period: Cell::new(0.0),
        };
        value.modify_light(|light| light.linear_attenuation = 1.0);
        value.set_type(light_type, false);
        value.color.set(Vector::new(1.0, 1.0, 1.0));
        *value.ambient_curve.borrow_mut() = None;
        *value.attenuation_curve.borrow_mut() = None;
        *value.color_curve.borrow_mut() = None;
        value.color_period.set(0.0);
        value
    }
    pub fn new_rc(light_type: LightType) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(light_type);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn modify_light(&self, modify: impl FnOnce(&mut D3DLight)) {
        let mut light = self.light.get();
        modify(&mut light);
        self.light.set(light);
    }
    pub fn disable_all() {
        let active_lights = Self::active_lights();
        let mut light = active_lights.first.borrow().clone();
        while let Some(current) = light {
            let base = current.engine_light_base();
            base.pipeline_light.set_enabled(false);
            base.active.set(false);
            light = base.next_active.borrow().clone();
        }
        *active_lights.first.borrow_mut() = None;
        *active_lights.last.borrow_mut() = None;
    }
    pub fn set_ambient(color: Rgb) {
        RenderHost::pipeline().borrow_mut().states().ambient = 0xFF000000u32
            | (u32::from(color.r) << 16)
            | (u32::from(color.g) << 8)
            | u32::from(color.b);
    }
    pub fn get_ambient(color: &mut [u8]) {
        let ambient = RenderHost::pipeline().borrow_mut().states().ambient;
        color[0] = (ambient >> 16) as u8;
        color[1] = (ambient >> 8) as u8;
        color[2] = ambient as u8;
    }
    pub fn update_all(
        lights: &mut [Option<Rc<dyn EngineLight>>],
        count: u32,
        camera: Option<&Rc<dyn IRenderCamera>>,
        viewer: Option<Vector>,
    ) {
        if !ClientConfig::is_option_on(ConfigOption::Lighting) {
            Self::disable_all();
            RenderHost::pipeline().borrow_mut().states().lighting = false;
            return;
        }

        let mut rgb = [0u8; 3];
        Self::get_ambient(&mut rgb);
        let mut ambient = Rgba::new_u8_u8_u8_u8(rgb[0], rgb[1], rgb[2], 255).get_vector();

        Self::disable_all();
        for light_index in 0..count {
            Required::require(lights[light_index as usize].as_ref()).update_for_view(
                camera,
                viewer,
                &mut ambient,
            );
        }

        let mut color = Rgba::new();
        color.set(ambient.x, ambient.y, ambient.z, 1.0);
        Self::set_ambient(Rgb::from(color));
    }
    pub fn type_from_name(name: Option<&str>) -> LightType {
        let is = |key: &str| name.is_some_and(|name| eq_ignore_case(name, key));
        if is("AMBIENT") {
            return LightType::Ambient;
        }
        if is("POINT") {
            return LightType::Point;
        }
        if is("CONE") {
            return LightType::Spot;
        }
        if is("DIRECTIONAL") {
            return LightType::Directional;
        }
        Log::error(&format!(
            "invalid [LightSource] type = '{}'",
            name.unwrap_or("")
        ));
        LightType::Invalid
    }
    pub fn is_black(color: Vector) -> bool {
        color.x + color.y + color.z < 1.0 / 255.0
    }
    pub fn set_pipeline_vector(destination: &mut Vector, source: Vector) {
        destination.x = source.x;
        destination.y = source.y;
        destination.z = -source.z;
    }
    pub fn parse_vector(value: &str) -> Vector {
        Vector::new(
            IniText::field_number(value, 0) as f32,
            IniText::field_number(value, 1) as f32,
            IniText::field_number(value, 2) as f32,
        )
    }
    pub fn find_curve(
        curve: &mut Option<Rc<dyn Graph>>,
        name: Option<&str>,
    ) -> Option<Rc<dyn Graph>> {
        if let Some(current) = curve.take() {
            current.release();
        }
        let graph = GraphLibrary::find(name);
        if graph.is_none() {
            MessageBox::show(
                0,
                name,
                Some("Error: unknown graph name"),
                MessageBoxStyle::Ok,
            );
        }
        graph
    }
}

pub trait EngineLight: Any {
    fn engine_light_base(&self) -> &EngineLightBase;
    fn engine_light_rc(&self) -> Rc<dyn EngineLight>;
    fn get_range(&self) -> f32 {
        self.engine_light_base().light.get().range
    }
    fn set_active(&self, active: bool) {
        let base = self.engine_light_base();
        base.active.set(active);
        let active_lights = EngineLightBase::active_lights();
        if base.active.get() {
            let this = self.engine_light_rc();
            let last = active_lights.last.borrow().clone();
            *active_lights.last.borrow_mut() = Some(this.clone());
            match &last {
                None => *active_lights.first.borrow_mut() = Some(this),
                Some(last) => *last.engine_light_base().next_active.borrow_mut() = Some(this),
            }
            *base.previous_active.borrow_mut() = last;
            *base.next_active.borrow_mut() = None;
            base.pipeline_light.set_enabled(true);
        } else {
            let previous_active = base.previous_active.borrow().clone();
            let next_active = base.next_active.borrow().clone();
            match &previous_active {
                None => *active_lights.first.borrow_mut() = next_active.clone(),
                Some(previous) => {
                    *previous.engine_light_base().next_active.borrow_mut() = next_active.clone()
                }
            }
            match &next_active {
                None => *active_lights.last.borrow_mut() = previous_active,
                Some(next) => {
                    *next.engine_light_base().previous_active.borrow_mut() = previous_active
                }
            }
            base.pipeline_light.set_enabled(false);
        }
    }
    fn add_ambient_share(&self, ambient: &mut Vector, color: Vector, distance: f32) {
        let base = self.engine_light_base();
        let mut share = 1.0f32;
        let ambient_curve = base.ambient_curve.borrow().clone();
        if let Some(ambient_curve) = ambient_curve {
            let range = GraphRange::new(true, 0.0, base.light.get().range);
            share = ambient_curve.get_value(distance, Some(&range));
        }
        *ambient += color * share;
    }
    fn update_for_view(
        &self,
        camera: Option<&Rc<dyn IRenderCamera>>,
        viewer: Option<Vector>,
        ambient: &mut Vector,
    ) {
        let base = self.engine_light_base();
        let mut lit = false;

        if base.enabled.get() {
            let direction;
            if base.has_fixed_values.get() {
                direction = self.get_direction();
                lit = true;
            } else {
                let mut distance = -1.0f32;
                direction = self.get_direction_point_distance(viewer, &mut distance);
                let r#type = base.r#type.get();
                if base.animated.get()
                    && (r#type == LightType::Directional || r#type == LightType::Spot)
                {
                    self.set_direction(direction);
                }

                let mut color = Vector::default();
                if self.get_color(distance, &mut color) {
                    base.modify_light(|light| {
                        light.diffuse.r = color.x;
                        light.diffuse.g = color.y;
                        light.diffuse.b = color.z;
                        light.diffuse.a = 1.0;
                    });
                    self.update_light();
                }
                if base.r#type.get() == LightType::Ambient {
                    self.add_ambient_share(ambient, color, distance);
                }
                lit = !EngineLightBase::is_black(color);
            }

            if RenderHost::pipeline().borrow().view_space_lights() {
                if base.r#type.get() != LightType::Directional {
                    let position = Required::require(camera)
                        .inverse_transform()
                        .rotate_translate(base.transform.get().translation);
                    base.modify_light(|light| {
                        EngineLightBase::set_pipeline_vector(&mut light.position, position)
                    });
                }
                if base.r#type.get() != LightType::Point {
                    let rotated = Required::require(camera)
                        .inverse_transform()
                        .rotate(direction);
                    base.modify_light(|light| {
                        EngineLightBase::set_pipeline_vector(&mut light.direction, rotated)
                    });
                }
                base.pipeline_light
                    .set_values(pipeline_values(&base.light.get()));
            }
        }

        if base.active.get() != lit {
            self.set_active(lit);
        }
    }
    fn get_color(&self, distance: f32, color: &mut Vector) -> bool {
        let base = self.engine_light_base();
        let mut changed = false;

        *color = base.color.get();
        let color_curve = base.color_curve.borrow().clone();
        if let Some(color_curve) = color_curve {
            let range = GraphRange::new(false, 0.0, base.color_period.get());
            let time = FrameTiming::total_time() as f32;
            let curve_color = color_curve.get_packed(time, Some(&range));
            color.x *= (f64::from((curve_color >> 16) as u8) * (1.0 / 255.0)) as f32;
            color.y *= (f64::from((curve_color >> 8) as u8) * (1.0 / 255.0)) as f32;
            color.z *= (f64::from(curve_color as u8) * (1.0 / 255.0)) as f32;
            changed = true;
        }
        let attenuation_curve = base.attenuation_curve.borrow().clone();
        if let Some(attenuation_curve) = attenuation_curve {
            let range = GraphRange::new(true, 0.0, base.light.get().range);
            let attenuation = attenuation_curve.get_value(distance, Some(&range));
            color.x *= attenuation;
            color.y *= attenuation;
            color.z *= attenuation;
            return true;
        }
        changed
    }
    fn illuminate(
        &self,
        point: Vector,
        direction: &mut Vector,
        ambient: &mut Vector,
        color: &mut Vector,
    ) {
        let base = self.engine_light_base();
        if !base.enabled.get() {
            return;
        }

        let mut distance = 0.0f32;
        *direction = self.get_direction_point_distance(Some(point), &mut distance);
        self.get_color(distance, color);
        if base.r#type.get() == LightType::Ambient {
            self.add_ambient_share(ambient, *color, distance);
        }
    }
    fn reaches(&self, point: Vector, radius: f32) -> bool {
        let base = self.engine_light_base();
        if !base.enabled.get() {
            return false;
        }
        if base.r#type.get() == LightType::Directional && !base.animated.get() {
            return true;
        }

        let offset = point - base.transform.get().translation;
        let reach = base.light.get().range + radius;
        offset.magnitude_squared() < reach * reach
    }
    fn delete(&self) {
        engine_light_delete(self)
    }
    fn enable(&self) -> bool {
        engine_light_enable(self)
    }
    fn disable(&self) {
        engine_light_disable(self)
    }
    fn update_light(&self) {
        let base = self.engine_light_base();
        if !RenderHost::pipeline().borrow().view_space_lights()
            && base.added_to_pipeline.get()
            && base.pipeline_light.is_live()
        {
            base.pipeline_light
                .set_values(pipeline_values(&base.light.get()));
        }
    }
    fn set_position(&self, position: Vector) {
        let base = self.engine_light_base();
        let mut transform = base.transform.get();
        transform.translation = position;
        base.transform.set(transform);
        if base.r#type.get() != LightType::Directional {
            base.modify_light(|light| {
                EngineLightBase::set_pipeline_vector(&mut light.position, transform.translation)
            });
        }
        self.update_light();
    }
    fn set_orientation(&self, orientation: Matrix3) {
        let base = self.engine_light_base();
        let mut transform = base.transform.get();
        transform.orientation = orientation;
        base.transform.set(transform);
        if base.r#type.get() != LightType::Point {
            let direction = self.get_direction();
            base.modify_light(|light| {
                EngineLightBase::set_pipeline_vector(&mut light.direction, direction)
            });
        }
        self.update_light();
    }
    fn set_transform(&self, transform: Transform) {
        self.set_position(transform.translation);
        self.set_orientation(transform.orientation);
    }
    fn set_type(&self, light_type: LightType, effect_owned: bool) {
        let base = self.engine_light_base();
        base.effect_owned.set(effect_owned);
        match light_type {
            LightType::Point | LightType::Spot | LightType::Directional => {
                base.modify_light(|light| light.r#type = light_type);
                base.r#type.set(light_type);
            }
            LightType::Ambient => base.r#type.set(light_type),
            _ => base.r#type.set(LightType::Invalid),
        }
    }
    fn set_light(&self, values: D3DLight) {
        let base = self.engine_light_base();
        base.has_fixed_values.set(true);
        if !base.added_to_pipeline.get() {
            self.set_type(values.r#type, false);
        }
        base.modify_light(|light| {
            light.diffuse = values.diffuse;
            light.specular = values.specular;
            light.ambient = values.ambient;
            light.range = values.range;
            light.falloff = values.falloff;
            light.constant_attenuation = values.constant_attenuation;
            light.linear_attenuation = values.linear_attenuation;
            light.quadratic_attenuation = values.quadratic_attenuation;
            light.theta = values.theta;
            light.phi = values.phi;
        });
        let light = base.light.get();
        let mut color = base.color.get();
        color.x = light.diffuse.r;
        color.y = light.diffuse.g;
        color.z = light.diffuse.b;
        base.color.set(color);
        if light.r#type != LightType::Directional {
            if light.phi > MathConstants::PI {
                Log::warning("invalid light detected: phi > pi");
                base.modify_light(|light| light.phi = MathConstants::PI);
            }
            let light = base.light.get();
            if light.constant_attenuation <= 0.0
                && light.linear_attenuation <= 0.0
                && light.quadratic_attenuation <= 0.0
            {
                Log::warning("invalid light detected: atten all zero");
                base.modify_light(|light| light.constant_attenuation = 0.1);
            }
        }
        self.update_light();
    }
    fn set_range(&self, range: f32) {
        self.engine_light_base()
            .modify_light(|light| light.range = range);
    }
    fn set_attenuation(&self, constant: f32, linear: f32, quadratic: f32) {
        self.engine_light_base().modify_light(|light| {
            light.constant_attenuation = constant;
            light.linear_attenuation = linear;
            light.quadratic_attenuation = quadratic;
        });
    }
    fn set_falloff(&self, range: f32) {
        self.engine_light_base().modify_light(|light| {
            light.range = range;
            light.constant_attenuation = 1.0;
            light.linear_attenuation = 0.0;
            light.quadratic_attenuation = 16.0 / (range * range);
        });
        self.update_light();
    }
    fn get_direction_point_distance(&self, point: Option<Vector>, distance: &mut f32) -> Vector {
        let base = self.engine_light_base();
        let r#type = base.r#type.get();
        let positional = r#type == LightType::Point
            || (base.animated.get()
                && (r#type == LightType::Directional || r#type == LightType::Spot));

        if let Some(position) = point {
            let offset = position - base.transform.get().translation;
            let length = offset.magnitude();
            *distance = length;
            if positional {
                return offset * (1.0 / f64::from(length)) as f32;
            }
        }
        self.get_direction()
    }
    fn get_direction(&self) -> Vector {
        -self.engine_light_base().transform.get().orientation.get_k()
    }
    fn set_direction(&self, direction: Vector) {
        let base = self.engine_light_base();
        if base.r#type.get() != LightType::Point {
            base.modify_light(|light| {
                EngineLightBase::set_pipeline_vector(&mut light.direction, direction)
            });
        }
        let mut transform = base.transform.get();
        transform.orientation.set_k(-direction);
        base.transform.set(transform);
        self.update_light();
    }
    fn set_color(&self, color: Rgba) {
        let base = self.engine_light_base();
        base.color.set(color.get_vector());
        let color = base.color.get();
        base.modify_light(|light| {
            light.diffuse.r = color.x;
            light.diffuse.g = color.y;
            light.diffuse.b = color.z;
            light.diffuse.a = 1.0;
        });
        self.update_light();
    }
    fn set_color_color(&self, color: Rgb) {
        self.set_color(Rgba::new_u8_u8_u8_u8(color.r, color.g, color.b, 255));
    }
    fn set_cone(&self, angle: f32) {
        self.engine_light_base().modify_light(|light| {
            light.falloff = 1.0;
            light.phi = angle * MathConstants::DEGREES_TO_RADIANS;
            light.theta = light.phi * 0.5;
        });
    }
    fn read_value(&self, name: &str, value: &str) {
        if eq_ignore_case(name, "pos") {
            self.set_position(EngineLightBase::parse_vector(value));
        } else if eq_ignore_case(name, "range") {
            self.set_range(IniText::field_number(value, 0) as f32);
        } else if eq_ignore_case(name, "color") {
            self.set_color(Rgba::new_color(EngineLightBase::parse_vector(value)));
        } else if eq_ignore_case(name, "type") {
            self.set_type(EngineLightBase::type_from_name(Some(value)), false);
        } else if eq_ignore_case(name, "attenuation") {
            let attenuation = EngineLightBase::parse_vector(value);
            self.set_attenuation(attenuation.x, attenuation.y, attenuation.z);
        } else if eq_ignore_case(name, "direction") {
            let mut direction = EngineLightBase::parse_vector(value);
            direction.normalize();
            self.set_direction(direction);
        } else if eq_ignore_case(name, "ambient_curve") {
            self.set_ambient_curve(Some(value));
        } else if eq_ignore_case(name, "atten_curve") {
            let type_name = IniText::field(value, 1);
            if let Some(type_name) = type_name
                .as_deref()
                .filter(|type_name| !type_name.is_empty())
            {
                self.set_type(EngineLightBase::type_from_name(Some(type_name)), false);
            }
            self.set_curve(IniText::field(value, 0).as_deref());
        } else if eq_ignore_case(name, "color_curve") {
            let curve = IniText::field(value, 0);
            self.set_color_curve(curve.as_deref(), IniText::field_number(value, 1) as f32);
        }
    }
    fn set_ambient_curve(&self, name: Option<&str>) {
        let base = self.engine_light_base();
        let mut curve = base.ambient_curve.borrow_mut().take();
        let graph = EngineLightBase::find_curve(&mut curve, name);
        *base.ambient_curve.borrow_mut() = curve;
        if let Some(graph) = graph {
            *base.ambient_curve.borrow_mut() = Some(graph);
            base.animated.set(true);
        }
    }
    fn set_attenuation_curve(&self, name: Option<&str>) {
        let base = self.engine_light_base();
        let mut curve = base.attenuation_curve.borrow_mut().take();
        let graph = EngineLightBase::find_curve(&mut curve, name);
        *base.attenuation_curve.borrow_mut() = curve;
        if let Some(graph) = graph {
            let r#type = base.r#type.get();
            if r#type != LightType::Point
                && r#type != LightType::Spot
                && r#type != LightType::Directional
            {
                Log::error(&format!(
                    "Invalid dynamic light type ({})",
                    name.unwrap_or("")
                ));
            }
            *base.attenuation_curve.borrow_mut() = Some(graph);
            base.animated.set(true);
        }
    }
    fn set_curve(&self, name: Option<&str>) {
        if self.engine_light_base().r#type.get() == LightType::Ambient {
            self.set_ambient_curve(name);
        } else {
            self.set_attenuation_curve(name);
        }
    }
    fn set_color_curve(&self, name: Option<&str>, period: f32) {
        let base = self.engine_light_base();
        let mut curve = base.color_curve.borrow_mut().take();
        let graph = EngineLightBase::find_curve(&mut curve, name);
        *base.color_curve.borrow_mut() = curve;
        if let Some(graph) = graph {
            *base.color_curve.borrow_mut() = Some(graph);
            base.color_period.set(period);
            base.animated.set(true);
        }
    }
}

pub fn engine_light_delete<This: EngineLight + ?Sized>(this: &This) {
    let base = this.engine_light_base();
    if base.added_to_pipeline.get() {
        if base.active.get() {
            this.set_active(false);
        }
        base.pipeline_light.dispose();
        base.added_to_pipeline.set(false);
    }
}

pub fn engine_light_enable<This: EngineLight + ?Sized>(this: &This) -> bool {
    let base = this.engine_light_base();
    if !base.added_to_pipeline.get() {
        base.added_to_pipeline.set(true);
        if !RenderHost::pipeline().borrow().view_space_lights() {
            base.pipeline_light
                .set_values(pipeline_values(&base.light.get()));
        }
    }
    base.enabled.set(true);
    base.enabled.get()
}

pub fn engine_light_disable<This: EngineLight + ?Sized>(this: &This) {
    let base = this.engine_light_base();
    base.enabled.set(false);
    if base.active.get() {
        this.set_active(false);
    }
}

impl EngineLight for EngineLightBase {
    fn engine_light_base(&self) -> &EngineLightBase {
        self
    }
    fn engine_light_rc(&self) -> Rc<dyn EngineLight> {
        self.rc()
    }
}
