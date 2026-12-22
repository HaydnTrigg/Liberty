use crate::ClientConfig;
use crate::common::EngineLight;
use crate::common::GlCapability;
use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Rgb;
use crate::common::Rgba;
use crate::common::ShapeMapBase;
use crate::flight::ClientShip;
use crate::flight::GameLight;
use crate::flight::GameLightBase;
use crate::flight::GateTunnelLayer;
use crate::flight::GateTunnelSpline;
use crate::flight::GateTunnelState;
use crate::flight::SpaceRandom;
use crate::flight::SplineValues;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::GameObject;
use liberty_game::common::IdString;
use liberty_graphics::BlendFactor;
use liberty_graphics::TextureAddress;
use liberty_platform::FloatConversion;
use liberty_platform::LightType;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static GATE_TUNNEL_TUNNELS: RefCell<Vec<Rc<GateTunnel>>> = RefCell::new(Default::default());
}

pub struct GateTunnel {
    pub this: Weak<Self>,
    pub nickname: Cell<IdString>,
    pub layer_count: Cell<i32>,
    pub layers: Vec<Rc<GateTunnelLayer>>,
    pub write_depth_buffer: Cell<bool>,
    pub control_point_count: Cell<i32>,
    pub x_range: Cell<f32>,
    pub y_range: Cell<f32>,
    pub z_range: Cell<f32>,
    pub min_radius: Cell<f32>,
    pub max_radius: Cell<f32>,
    pub far_radius_factor: Cell<f32>,
    pub min_speed: Cell<f32>,
    pub max_speed: Cell<f32>,
    pub time_to_max_speed: Cell<f32>,
    pub length_steps: Cell<f32>,
    pub ring_steps: Cell<f32>,
    pub min_rotation: Cell<f32>,
    pub max_rotation: Cell<f32>,
    pub min_rgb: Cell<Vector>,
    pub max_rgb: Cell<Vector>,
    pub center_x: Rc<GateTunnelSpline>,
    pub center_y: Rc<GateTunnelSpline>,
    pub center_z: Rc<GateTunnelSpline>,
    pub radius: Rc<GateTunnelSpline>,
    pub rotation: Rc<GateTunnelSpline>,
    pub intensity: Rc<GateTunnelSpline>,
    pub red: Rc<GateTunnelSpline>,
    pub green: Rc<GateTunnelSpline>,
    pub blue: Rc<GateTunnelSpline>,
    pub transform: Cell<Transform>,
    pub ship: RefCell<Option<Rc<ClientShip>>>,
    pub time_in_tunnel: Cell<f32>,
    pub current_span: Cell<i32>,
    pub progress: Cell<f32>,
    pub ship_position: Cell<Vector>,
    pub ship_orientation: Cell<Matrix3>,
    pub state: Cell<GateTunnelState>,
    pub light: RefCell<Option<Rc<dyn GameLight>>>,
    pub light_direction: Cell<Vector>,
}

impl GateTunnel {
    pub const SPANS_BEHIND: i32 = 3;
    pub const SPANS_AHEAD: i32 = 3;
    pub const SPANS_EXTRA: i32 = 1;
    pub const LIGHT_DRIFT: f32 = 6.0;
    pub const MOVE_SHIP: bool = true;
    pub const LOOK_AHEAD: f32 = 0.02;
    pub const STRIP_GROWTH: f32 = 1.1;
    pub const ALPHA_AHEAD: f32 = 0.05;
    pub fn with_tunnels<R>(f: impl FnOnce(&RefCell<Vec<Rc<GateTunnel>>>) -> R) -> R {
        GATE_TUNNEL_TUNNELS.with(f)
    }
    pub fn new() -> Rc<Self> {
        let tunnel = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Cell::new(IdString::new_name(Some("default"))),
            layer_count: Cell::new(0),
            layers: (0..2).map(|_| GateTunnelLayer::new()).collect(),
            write_depth_buffer: Cell::new(true),
            control_point_count: Cell::new(11),
            x_range: Cell::new(0.0),
            y_range: Cell::new(0.0),
            z_range: Cell::new(0.0),
            min_radius: Cell::new(50.0),
            max_radius: Cell::new(50.0),
            far_radius_factor: Cell::new(1.0),
            min_speed: Cell::new(0.00003),
            max_speed: Cell::new(0.06),
            time_to_max_speed: Cell::new(8.0),
            length_steps: Cell::new(200.0),
            ring_steps: Cell::new(12.0),
            min_rotation: Cell::new(-MathConstants::PI),
            max_rotation: Cell::new(MathConstants::PI),
            min_rgb: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            max_rgb: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            center_x: GateTunnelSpline::new(),
            center_y: GateTunnelSpline::new(),
            center_z: GateTunnelSpline::new(),
            radius: GateTunnelSpline::new(),
            rotation: GateTunnelSpline::new(),
            intensity: GateTunnelSpline::new(),
            red: GateTunnelSpline::new(),
            green: GateTunnelSpline::new(),
            blue: GateTunnelSpline::new(),
            transform: Cell::new(Transform::identity()),
            ship: RefCell::new(None),
            time_in_tunnel: Cell::new(0.0),
            current_span: Cell::new(0),
            progress: Cell::new(0.0),
            ship_position: Cell::new(Vector::default()),
            ship_orientation: Cell::new(Matrix3::default()),
            state: Cell::new(GateTunnelState::JumpDone),
            light: RefCell::new(None),
            light_direction: Cell::new(Vector::new(0.0, 1.0, 0.0)),
        });
        tunnel.set_state(GateTunnelState::JumpDone);
        tunnel
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn point_at(&self, progress: f32) -> Vector {
        let z = self.center_z.evaluate(progress);
        let y = self.center_y.evaluate(progress);
        let x = self.center_x.evaluate(progress);
        self.transform.get() * Vector::new(x, y, z)
    }
    pub fn release_light(&self) {
        let light = self.light.borrow_mut().take();
        if let Some(light) = light {
            if light.engine_light_base().enabled.get() {
                light.disable();
            }
            light.release();
        }
    }
    pub fn unload_all() {
        let tunnels = Self::with_tunnels(|tunnels| tunnels.borrow().clone());
        for tunnel in &tunnels {
            tunnel.delete();
        }
        Self::with_tunnels(|tunnels| tunnels.borrow_mut().clear());
    }
    pub fn load_all(file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }

        let mut tunnel: Option<Rc<GateTunnel>> = None;
        while ini.read_header() {
            if ini.is_header("gate_tunnel") {
                let made = Self::new();
                Self::read(&mut ini, &made);
                Self::with_tunnels(|tunnels| tunnels.borrow_mut().push(made.clone()));
                tunnel = Some(made);
            } else if let Some(tunnel) = tunnel.as_ref().filter(|_| ini.is_header("layer")) {
                let layer_count = tunnel.layer_count.get();
                if layer_count < 2 {
                    tunnel.layer_count.set(layer_count + 1);
                    Self::read_layer(&mut ini, &tunnel.layers[layer_count as usize]);
                } else {
                    Log::warning(&format!(
                        "more than two layers specified in gate tunnel {}",
                        tunnel.nickname.get().get_string()
                    ));
                }
            }
        }
    }
    pub fn find(nickname: IdString) -> Option<Rc<GateTunnel>> {
        let found = Self::with_tunnels(|tunnels| {
            tunnels
                .borrow()
                .iter()
                .find(|tunnel| tunnel.nickname.get().id == nickname.id)
                .cloned()
        });
        if found.is_none() {
            Log::warning(&format!("GateTunnel {} not found", nickname.get_string()));
        }
        found
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        let load = Self::with_tunnels(|tunnels| tunnels.borrow().is_empty());
        if load {
            let path = DataFolder::path(&ClientConfig::current().gate_tunnels.borrow());
            Self::load_all(&path);
        }

        census.section(Some("client.gate_tunnel"));
        let tunnels = Self::with_tunnels(|tunnels| tunnels.borrow().clone());
        for (tunnel_index, tunnel) in tunnels.iter().enumerate() {
            let _scope = CensusScope::new(census.clone(), &format!("gate_tunnel[{tunnel_index}]"));
            census.hex(Some("nickname"), tunnel.nickname.get().id);
            census.flag(Some("write_depth_buffer"), tunnel.write_depth_buffer.get());
            census.integer(
                Some("num_spline_control_points"),
                i64::from(tunnel.control_point_count.get()),
            );
            census.real(Some("x_range"), tunnel.x_range.get());
            census.real(Some("y_range"), tunnel.y_range.get());
            census.real(Some("z_range"), tunnel.z_range.get());
            census.real(Some("min_radius"), tunnel.min_radius.get());
            census.real(Some("max_radius"), tunnel.max_radius.get());
            census.real(Some("far_radius_factor"), tunnel.far_radius_factor.get());
            census.real(Some("min_speed"), tunnel.min_speed.get());
            census.real(Some("max_speed"), tunnel.max_speed.get());
            census.real(Some("time_to_max_speed"), tunnel.time_to_max_speed.get());
            census.real(Some("num_t_steps"), tunnel.length_steps.get());
            census.real(Some("num_s_steps"), tunnel.ring_steps.get());
            census.real(Some("min_rotation"), tunnel.min_rotation.get());
            census.real(Some("max_rotation"), tunnel.max_rotation.get());
            census.vector(Some("min_rgb"), tunnel.min_rgb.get());
            census.vector(Some("max_rgb"), tunnel.max_rgb.get());
            census.integer(Some("layer.count"), i64::from(tunnel.layer_count.get()));
            for layer_index in 0..tunnel.layer_count.get() {
                let layer = &tunnel.layers[layer_index as usize];
                let _element = CensusScope::new(census.clone(), &format!("layer[{layer_index}]"));
                census.vector(Some("color"), layer.color.get());
                census.real(Some("near_alpha"), layer.near_alpha.get());
                census.real(Some("far_alpha"), layer.far_alpha.get());
                census.real(Some("radius_factor"), layer.radius_factor.get());
                census.real(Some("u_offset"), layer.u_offset.get());
                census.real(Some("v_offset"), layer.v_offset.get());
                census.real(Some("du"), layer.u_speed.get());
                census.real(Some("dv"), layer.v_speed.get());
                census.real(Some("v_scale"), layer.v_scale.get());
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "gate_tunnel");
            census.integer(Some("count"), tunnels.len() as i64);
        }

        if load {
            Self::unload_all();
        }
    }
    pub fn spans_kept() -> i32 {
        Self::SPANS_AHEAD + Self::SPANS_EXTRA + Self::SPANS_BEHIND + 1
    }
    pub fn read_color(ini: &mut IniReader) -> Vector {
        let z = ini.get_int(2) as f32 * (1.0 / 255.0);
        let y = ini.get_int(1) as f32 * (1.0 / 255.0);
        let x = ini.get_int(0) as f32 * (1.0 / 255.0);
        Vector::new(x, y, z)
    }
    pub fn read_layer(ini: &mut IniReader, layer: &Rc<GateTunnelLayer>) {
        layer.color.set(Vector::new(0.5, 0.5, 0.5));
        layer.near_alpha.set(1.0);
        layer.far_alpha.set(0.0);
        layer.radius_factor.set(1.0);
        layer.u_offset.set(0.0);
        layer.v_offset.set(0.0);
        layer.u_speed.set(0.09);
        layer.v_speed.set(0.07);
        layer.v_scale.set(10.0);

        while ini.read_value() {
            if ini.is_value("color") {
                layer.color.set(Self::read_color(ini));
            } else if ini.is_value("near_alpha") {
                layer.near_alpha.set(ini.get_float(0));
            } else if ini.is_value("far_alpha") {
                layer.far_alpha.set(ini.get_float(0));
            } else if ini.is_value("radius_factor") {
                layer.radius_factor.set(ini.get_float(0));
            } else if ini.is_value("u_offset") {
                layer.u_offset.set(ini.get_float(0));
            } else if ini.is_value("v_offset") {
                layer.v_offset.set(ini.get_float(0));
            } else if ini.is_value("du") {
                layer.u_speed.set(ini.get_float(0));
            } else if ini.is_value("dv") {
                layer.v_speed.set(ini.get_float(0));
            } else if ini.is_value("v_scale") {
                layer.v_scale.set(ini.get_float(0));
            } else if ini.is_value("texture") {
                if let Some(shape) = ShapeMapBase::effects().find_shape(Some(&ini.value())) {
                    layer.set(&shape.texture());
                } else {
                    Log::warning(&format!(
                        "Couldn't find Effect shape {} for the Gate Tunnel",
                        ini.value()
                    ));
                }
            }
        }
    }
    pub fn read(ini: &mut IniReader, tunnel: &Rc<GateTunnel>) {
        while ini.read_value() {
            if ini.is_value("nickname") {
                tunnel.nickname.set(IdString::new_name(Some(&ini.value())));
            } else if ini.is_value("write_depth_buffer") {
                tunnel.write_depth_buffer.set(ini.get_float(0) != 0.0);
            } else if ini.is_value("num_spline_control_points") {
                let requested_count = FloatConversion::float_to_int(ini.get_float(0));
                let minimum_count = Self::spans_kept() + 1;
                tunnel
                    .control_point_count
                    .set(if minimum_count < requested_count {
                        requested_count
                    } else {
                        minimum_count
                    });
            } else if ini.is_value("x_range") {
                tunnel.x_range.set(ini.get_float(0));
            } else if ini.is_value("y_range") {
                tunnel.y_range.set(ini.get_float(0));
            } else if ini.is_value("z_range") {
                tunnel.z_range.set(ini.get_float(0));
            } else if ini.is_value("min_radius") {
                tunnel.min_radius.set(ini.get_float(0));
            } else if ini.is_value("max_radius") {
                tunnel.max_radius.set(ini.get_float(0));
            } else if ini.is_value("far_radius_factor") {
                tunnel.far_radius_factor.set(ini.get_float(0));
            } else if ini.is_value("min_speed") {
                tunnel.min_speed.set(ini.get_float(0));
            } else if ini.is_value("max_speed") {
                tunnel.max_speed.set(ini.get_float(0));
            } else if ini.is_value("time_to_max_speed") {
                tunnel.time_to_max_speed.set(ini.get_float(0));
            } else if ini.is_value("num_t_steps") {
                tunnel.length_steps.set(ini.get_float(0));
            } else if ini.is_value("num_s_steps") {
                tunnel.ring_steps.set(ini.get_float(0));
            } else if ini.is_value("min_rotation") {
                tunnel.min_rotation.set(ini.get_float(0));
            } else if ini.is_value("max_rotation") {
                tunnel.max_rotation.set(ini.get_float(0));
            } else if ini.is_value("min_rgb") {
                tunnel.min_rgb.set(Self::read_color(ini));
            } else if ini.is_value("max_rgb") {
                tunnel.max_rgb.set(Self::read_color(ini));
            }
        }

        tunnel.make_center_line(0);
        tunnel.radius.init(
            tunnel.control_point_count.get(),
            tunnel.min_radius.get(),
            tunnel.max_radius.get(),
            0,
            0,
        );
        tunnel.rotation.init(
            tunnel.control_point_count.get(),
            tunnel.min_rotation.get(),
            tunnel.max_rotation.get(),
            3,
            0,
        );
        tunnel.make_colors(0);
        tunnel
            .intensity
            .init(tunnel.control_point_count.get(), 0.5, 1.0, 0, 0);
    }
    pub fn delete(&self) {
        for layer in self.layers.iter().take(self.layer_count.get() as usize) {
            layer.release();
        }
        self.release_light();
        for layer in self.layers.iter().rev() {
            layer.delete();
        }
    }
    pub fn set_state(&self, new_state: GateTunnelState) {
        self.state.set(new_state);
        match new_state {
            GateTunnelState::JumpDone => self.on_jump_done(),
            GateTunnelState::JumpOut => self.on_jump_out(),
            GateTunnelState::TunnelOut => self.on_tunnel_out(),
            GateTunnelState::TunnelIn => self.on_tunnel_in(),
        }
    }
    pub fn on_jump_done(&self) {
        self.state.set(GateTunnelState::JumpDone);
        self.current_span.set(0);
        self.progress.set(0.0);
        self.time_in_tunnel.set(0.0);
        *self.ship.borrow_mut() = None;
    }
    pub fn on_jump_out(&self) {
        let control_point_count = self.control_point_count.get();
        self.time_in_tunnel.set(0.0);
        self.make_center_line(0);
        self.radius.init(
            control_point_count,
            self.min_radius.get(),
            self.max_radius.get(),
            0,
            0,
        );
        self.rotation.init(
            control_point_count,
            self.min_rotation.get(),
            self.max_rotation.get(),
            3,
            0,
        );
        self.make_colors(0);
        self.intensity.init(control_point_count, 0.5, 1.0, 0, 0);

        self.release_light();
        let light = GameLightBase::new_rc();
        *self.light.borrow_mut() = Some(light.clone());
        light.set_type(LightType::Directional, false);
        light.set_position(Vector::new(0.0, 0.0, 0.0));
        light.set_color_color(Rgb {
            r: 255,
            g: 255,
            b: 255,
        });
        light.set_range(500000.0);

        let z = SpaceRandom::next_fraction();
        let x = SpaceRandom::next_fraction();
        let mut light_direction = Vector::new((x * 2.0 - 1.0) as f32, -5.0, (z * 2.0 - 1.0) as f32);
        light_direction.normalize();
        self.light_direction.set(light_direction);
        light.set_direction(light_direction);

        if !light.enable() {
            light.release();
            *self.light.borrow_mut() = None;
        } else if light.engine_light_base().enabled.get() {
            light.disable();
        }
    }
    pub fn on_tunnel_out(&self) {
        self.time_in_tunnel.set(0.0);
    }
    pub fn on_tunnel_in(&self) {
        self.release_light();
    }
    pub fn make_center_line(&self, keep: i32) {
        if keep > 0 {
            self.center_x.shift(keep);
            self.center_y.shift(keep);
            return;
        }

        let control_point_count = self.control_point_count.get();
        self.center_x.init(
            control_point_count,
            self.x_range.get() * -0.5,
            self.x_range.get() * 0.5,
            3,
            0,
        );
        self.center_y.init(
            control_point_count,
            self.y_range.get() * -0.5,
            self.y_range.get() * 0.5,
            3,
            0,
        );
        let depths: Vec<f32> = (0..control_point_count)
            .map(|point_index| {
                -(point_index as f32 * self.z_range.get() / control_point_count as f32) - 5.0
            })
            .collect();
        self.center_z.set(control_point_count, &depths, 1);
    }
    pub fn make_colors(&self, keep: i32) {
        if keep > 0 {
            self.red.shift(Self::spans_kept());
            self.green.shift(Self::spans_kept());
            self.blue.shift(Self::spans_kept());
        } else {
            let control_point_count = self.control_point_count.get();
            let min_rgb = self.min_rgb.get();
            let max_rgb = self.max_rgb.get();
            self.red
                .init(control_point_count, min_rgb.x, max_rgb.x, 0, 0);
            self.green
                .init(control_point_count, min_rgb.y, max_rgb.y, 0, 0);
            self.blue
                .init(control_point_count, min_rgb.z, max_rgb.z, 0, 0);
        }
    }
    pub fn update(&self, seconds: f32) {
        if self.state.get() == GateTunnelState::JumpDone {
            return;
        }

        if self.state.get() == GateTunnelState::TunnelOut
            || self.state.get() == GateTunnelState::TunnelIn
        {
            let last_span = self.control_point_count.get() - 1;
            self.time_in_tunnel.set(self.time_in_tunnel.get() + seconds);
            let ratio = self.time_in_tunnel.get() / self.time_to_max_speed.get();
            let speed_fraction = if 1.0 < ratio { 1.0 } else { ratio };
            if Self::MOVE_SHIP {
                self.progress.set(
                    self.progress.get()
                        + (self.min_speed.get()
                            + (self.max_speed.get() - self.min_speed.get()) * speed_fraction)
                            * seconds,
                );
                self.current_span.set(FloatConversion::float_to_int(
                    last_span as f32 * self.progress.get(),
                ));
            }

            let limit = self.control_point_count.get() - Self::SPANS_BEHIND - Self::SPANS_EXTRA - 1;
            if self.current_span.get() >= limit {
                let keep = Self::spans_kept();
                self.make_center_line(keep);
                self.rotation.shift(keep);
                self.radius.shift(keep);
                self.make_colors(keep);
                self.intensity.shift(keep);
                self.current_span.set(3);
                self.progress.set(
                    self.progress.get() - limit as f32 / last_span as f32 + 3.0 / last_span as f32,
                );
            }

            if Self::MOVE_SHIP {
                let ship_position = self.point_at(self.progress.get());
                self.ship_position.set(ship_position);
                let there = self.point_at(self.progress.get() + Self::LOOK_AHEAD);
                let mut axis_k = there - ship_position;
                axis_k.normalize();
                axis_k = -axis_k;
                let mut axis_i = -Vector::cross(axis_k, Vector::new(0.0, 1.0, 0.0));
                let mut axis_j = Vector::cross(axis_k, axis_i);
                let mut ship_orientation = self.ship_orientation.get();
                axis_i.normalize();
                ship_orientation.set_i(axis_i);
                axis_j.normalize();
                ship_orientation.set_j(axis_j);
                axis_k.normalize();
                ship_orientation.set_k(axis_k);
                self.ship_orientation.set(ship_orientation);
                let ship = self.ship.borrow().clone();
                if let Some(ship) = ship {
                    ship.common_ship()
                        .beam_object(ship_position, ship_orientation, false);
                }
            }
        }

        let light = self.light.borrow().clone();
        if let Some(light) = light.filter(|light| light.engine_light_base().enabled.get()) {
            let mut color = Vector::new(0.8, 0.8, 1.0);
            let flicker = SpaceRandom::next_fraction() as f32;
            color *= (1.0 - f64::from(GameRandom::next_single() * flicker)) as f32;
            light.set_color(Rgba::new_color(color * 255.0));

            let mut light_direction = self.light_direction.get();
            light_direction *= Self::LIGHT_DRIFT;
            let z = SpaceRandom::next_fraction();
            let y = SpaceRandom::next_fraction();
            let x = SpaceRandom::next_fraction();
            light_direction += Vector::new(
                (x * 2.0 - 1.0) as f32,
                (y * 2.0 - 1.0) as f32,
                (z * 2.0 - 1.0) as f32,
            );
            light_direction.normalize();
            self.light_direction.set(light_direction);
            light.set_direction(light_direction);
        }

        for layer in self.layers.iter().take(self.layer_count.get() as usize) {
            layer
                .u_offset
                .set(layer.u_offset.get() + seconds * layer.u_speed.get());
            layer
                .v_offset
                .set(layer.v_offset.get() + seconds * layer.v_speed.get());
        }
    }
    pub fn draw(&self, camera: Option<&Rc<dyn IRenderCamera>>) {
        if self.state.get() == GateTunnelState::JumpDone {
            return;
        }

        let light = self.light.borrow().clone();
        if let Some(light) = light
            && !light.engine_light_base().enabled.get()
        {
            light.enable();
        }

        OpenGl::set_camera(camera);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::depth_mask(self.write_depth_buffer.get());
        OpenGl::enable(GlCapability::Blend);
        {
            let pipeline = RenderHost::pipeline();
            let mut pipeline = pipeline.borrow_mut();
            let stage = pipeline.stage(0);
            stage.address_u = TextureAddress::Wrap;
            stage.address_v = TextureAddress::Wrap;
        }
        for layer_index in 0..self.layer_count.get() {
            self.length_steps.set(-self.length_steps.get());
            self.draw_layer(0.1, -0.01, &self.layers[layer_index as usize], layer_index);
            self.length_steps.set(-self.length_steps.get());
        }
        OpenGl::enable(GlCapability::CullFace);
        OpenGl::depth_mask(true);
        OpenGl::disable(GlCapability::Blend);
    }
    pub fn frame_at(&self, progress: f32) -> Transform {
        let mut next = (f64::from(progress) + 0.000005) as f32;
        if next > 1.0 {
            next = (f64::from(progress) - 0.000005) as f32;
        }

        let here = self.point_at(progress);
        let there = self.point_at(next);
        let mut axis_k = there - here;
        axis_k.normalize();
        axis_k = -axis_k;
        let axis_i = -Vector::cross(axis_k, Vector::new(0.0, 1.0, 0.0));
        let axis_j = Vector::cross(axis_k, axis_i);
        let mut frame = Transform::identity();
        frame.orientation.set_i(axis_i);
        frame.orientation.set_j(axis_j);
        frame.orientation.set_k(axis_k);
        frame.translation = here;
        frame
    }
    pub fn draw_layer(
        &self,
        behind: f32,
        ahead: f32,
        layer: &Rc<GateTunnelLayer>,
        layer_index: i32,
    ) {
        let mut step = 1.0 / self.length_steps.get();
        let ring_step = 1.0 / self.ring_steps.get();
        if layer_index == 0 {
            OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        } else if layer_index == 1 {
            OpenGl::blend_function(BlendFactor::One, BlendFactor::InverseSourceAlpha);
        } else {
            Log::warning("Only two render layers in the jumpgate supported");
            return;
        }

        let texture = layer.get_pipeline_handle(0);

        let mut start_in = behind + self.progress.get();
        start_in = if start_in < 1.0 { start_in } else { 1.0 };
        let start = if 0.0 < start_in { start_in } else { 0.0 };
        let mut end_in = ahead + self.progress.get();
        end_in = if end_in < 1.0 { end_in } else { 1.0 };
        let end = if 0.0 < end_in { end_in } else { 0.0 };
        let range = (end - start).abs();

        let mut strip_start = start;
        while if step > 0.0 {
            strip_start < end
        } else {
            strip_start > end
        } {
            step *= Self::STRIP_GROWTH;
            let next = strip_start + step;
            let mut strip_end = if 0.0 < next { next } else { 0.0 };
            strip_end = if step > 0.0 {
                if strip_end < end { strip_end } else { end }
            } else if end < strip_end {
                strip_end
            } else {
                end
            };

            let mut far_start = (strip_start - self.progress.get()).abs() / range;
            far_start = if 0.0 < far_start { far_start } else { 0.0 };
            far_start = if far_start < 1.0 { far_start } else { 1.0 };
            let mut far_end = (strip_end - self.progress.get()).abs() / range;
            far_end = if 0.0 < far_end { far_end } else { 0.0 };
            far_end = if far_end < 1.0 { far_end } else { 1.0 };

            let mut radius_start = self.radius.evaluate(strip_start) * layer.radius_factor.get();
            radius_start = (radius_start * self.far_radius_factor.get() - radius_start) * far_start
                + radius_start;
            let mut radius_end = self.radius.evaluate(strip_end) * layer.radius_factor.get();
            radius_end =
                (radius_end * self.far_radius_factor.get() - radius_end) * far_end + radius_end;

            let frame_start = self.frame_at(strip_start);
            let frame_end = self.frame_at(strip_end);

            let mut near_alpha = layer.near_alpha.get();
            let mut far_alpha = layer.far_alpha.get();
            if step < 0.0 {
                (near_alpha, far_alpha) = (far_alpha, near_alpha);
            }
            let mut ahead_start = (strip_start - start).abs() / range + Self::ALPHA_AHEAD;
            ahead_start = if 1.0 < ahead_start { 1.0 } else { ahead_start };
            let mut ahead_end = (strip_end - start).abs() / range + Self::ALPHA_AHEAD;
            ahead_end = if 1.0 < ahead_end { 1.0 } else { ahead_end };
            let mut alpha_start = (far_alpha - near_alpha) * ahead_start + near_alpha;
            let mut alpha_end = (far_alpha - near_alpha) * ahead_end + near_alpha;
            alpha_start = alpha_start * alpha_start * alpha_start;
            alpha_end = alpha_end * alpha_end * alpha_end;

            let mut color_start = layer.color.get();
            let mut color_end = layer.color.get();
            color_start.x += self.red.evaluate(strip_start);
            color_start.y += self.green.evaluate(strip_start);
            color_start.z += self.blue.evaluate(strip_start);
            color_end.x += self.red.evaluate(strip_end);
            color_end.y += self.green.evaluate(strip_end);
            color_end.z += self.blue.evaluate(strip_end);
            color_start *= self.intensity.evaluate(strip_start);
            color_end *= self.intensity.evaluate(strip_end);

            OpenGl::bind_texture(texture.clone());
            OpenGl::begin(PrimitiveMode::TriangleStrip);
            let mut around = 0.0f32;
            while around <= 1.0 {
                let angle = around * std::f32::consts::TAU;
                let ring_start = frame_start.rotate(Vector::new(
                    radius_start * angle.cos(),
                    radius_start * angle.sin(),
                    0.0,
                ));
                let ring_end = frame_end.rotate(Vector::new(
                    radius_end * angle.cos(),
                    radius_end * angle.sin(),
                    0.0,
                ));

                OpenGl::tex_coord2f(
                    around + layer.u_offset.get(),
                    strip_start * layer.v_scale.get() + layer.v_offset.get(),
                );
                OpenGl::color4f(color_start.x, color_start.y, color_start.z, alpha_start);
                let vertex_start = frame_start.translation + ring_start;
                OpenGl::vertex3fv(vertex_start);

                OpenGl::tex_coord2f(
                    around + layer.u_offset.get(),
                    strip_end * layer.v_scale.get() + layer.v_offset.get(),
                );
                OpenGl::color4f(color_end.x, color_end.y, color_end.z, alpha_end);
                let vertex_end = frame_end.translation + ring_end;
                OpenGl::vertex3fv(vertex_end);
                around += ring_step;
            }
            OpenGl::end();
            strip_start = next;
        }
    }
}
