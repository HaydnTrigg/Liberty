use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_platform::EaxEnvironment;
use liberty_platform::FogMode;
use liberty_thorn::AudioPropertyIndex;
use liberty_thorn::D3DLight;
use liberty_thorn::LightRgb;
use liberty_thorn::PropertySet;
use liberty_thorn::ThornAudioProperties;
use liberty_thorn::ThornCameraProperties;
use liberty_thorn::ThornConnectHardpointsEvent;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEvent;
use liberty_thorn::ThornFogProperties;
use liberty_thorn::ThornIKEvent;
use liberty_thorn::ThornMotionEvent;
use liberty_thorn::ThornReverbProperties;
use liberty_thorn::ThornSoundEvent;
use liberty_thorn::ThornTargetType;
use std::cell::Cell;
use std::cell::RefCell;
use std::fmt::Debug;
use std::rc::Rc;

pub struct ThornRecorder {
    entity: String,
    calls: Rc<RefCell<Vec<String>>>,
    events: Rc<Vec<Rc<dyn ThornEvent>>>,
    position: Cell<Vector>,
    orientation: Cell<Matrix3>,
    floor_height: Cell<f32>,
    camera: Cell<ThornCameraProperties>,
    direction: Cell<Vector>,
    is_on: Cell<bool>,
    light: Cell<D3DLight>,
    audio: Cell<ThornAudioProperties>,
    reverb: Cell<ThornReverbProperties>,
    fog: Cell<ThornFogProperties>,
    particle_parameter: Cell<f32>,
}

impl ThornRecorder {
    pub fn new(
        entity: String,
        calls: Rc<RefCell<Vec<String>>>,
        events: Rc<Vec<Rc<dyn ThornEvent>>>,
    ) -> Self {
        Self {
            entity,
            calls,
            events,
            position: Cell::default(),
            orientation: Cell::new(Matrix3::identity()),
            floor_height: Cell::default(),
            camera: Cell::default(),
            direction: Cell::default(),
            is_on: Cell::default(),
            light: Cell::default(),
            audio: Cell::default(),
            reverb: Cell::new(ThornReverbProperties {
                environment: EaxEnvironment::Generic,
                ..Default::default()
            }),
            fog: Cell::default(),
            particle_parameter: Cell::default(),
        }
    }
    fn record(&self, method: &str, arguments: impl Debug) {
        self.calls
            .borrow_mut()
            .push(format!("{method} {} {arguments:?}", self.entity));
    }
    fn recorded<T: Debug>(&self, method: &str, value: T) -> T {
        self.record(method, &value);
        value
    }
    fn set<T: Copy + Debug>(&self, method: &str, cell: &Cell<T>, value: T) {
        cell.set(value);
        self.record(method, value);
    }
    fn event<T>(&self, event: &Rc<T>) -> Option<usize> {
        self.events
            .iter()
            .position(|listed| std::ptr::addr_eq(Rc::as_ptr(listed), Rc::as_ptr(event)))
    }
    fn change_camera(
        &self,
        method: &str,
        value: f32,
        change: impl FnOnce(&mut ThornCameraProperties),
    ) {
        let mut camera = self.camera.get();
        change(&mut camera);
        self.camera.set(camera);
        self.record(method, value);
    }
    fn change_fog(
        &self,
        method: &str,
        arguments: impl Debug,
        change: impl FnOnce(&mut ThornFogProperties),
    ) {
        let mut fog = self.fog.get();
        change(&mut fog);
        self.fog.set(fog);
        self.record(method, arguments);
    }
}

impl ThornControl for ThornRecorder {
    fn set_position(&self, position: Vector) {
        self.set("SetPosition", &self.position, position);
    }
    fn set_orientation(&self, orientation: Matrix3) {
        self.set("SetOrientation", &self.orientation, orientation);
    }
    fn get_position(&self, _position: Vector) -> Vector {
        self.recorded("GetPosition", self.position.get())
    }
    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        self.recorded("GetOrientation", self.orientation.get())
    }
    fn start_motion(&self, motion: &Rc<ThornMotionEvent>) -> bool {
        self.record("StartMotion", self.event(motion));
        true
    }
    fn stop_motion(&self, motion: &Rc<ThornMotionEvent>) {
        self.record("StopMotion", self.event(motion));
    }
    fn set_floor_height(&self, height: f32) {
        self.set("SetFloorHeight", &self.floor_height, height);
    }
    fn update(&self, delta_time: u32) {
        self.record("Update", delta_time);
    }
    fn connect_hardpoints(&self, connect: &Rc<ThornConnectHardpointsEvent>) -> bool {
        self.record("ConnectHardpoints", self.event(connect));
        true
    }
    fn disconnect_hardpoints(&self, connect: &Rc<ThornConnectHardpointsEvent>) {
        self.record("DisconnectHardpoints", self.event(connect));
    }
    fn get_part_transform(
        &self,
        target_type: ThornTargetType,
        target_part: Option<&str>,
        _transform: Transform,
    ) -> Transform {
        self.record("GetPartTransform", (target_type, target_part));
        Transform::identity()
    }
    fn get_floor_height(&self) -> f32 {
        self.recorded("GetFloorHeight", self.floor_height.get())
    }
    fn start_ik(
        &self,
        ik_event: &Rc<ThornIKEvent>,
        position: Vector,
        orientation: Matrix3,
    ) -> bool {
        self.record("StartIK", (self.event(ik_event), position, orientation));
        true
    }
    fn stop_ik(&self, ik_event: &Rc<ThornIKEvent>) {
        self.record("StopIK", self.event(ik_event));
    }
    fn update_ik(&self, ik_event: &Rc<ThornIKEvent>, position: Vector, orientation: Matrix3) {
        self.record("UpdateIK", (self.event(ik_event), position, orientation));
    }
    fn set_horizontal_fov(&self, fov: f32) {
        self.change_camera("SetHorizontalFov", fov, |camera| {
            camera.horizontal_fov = fov
        });
    }
    fn set_v_to_h_aspect_ratio(&self) {
        self.record("SetVToHAspectRatio", ());
    }
    fn set_near_plane_distance(&self, distance: f32) {
        self.change_camera("SetNearPlaneDistance", distance, |camera| {
            camera.near_plane = distance
        });
    }
    fn set_far_plane_distance(&self, distance: f32) {
        self.change_camera("SetFarPlaneDistance", distance, |camera| {
            camera.far_plane = distance
        });
    }
    fn get_horizontal_fov(&self, _fov: f32) -> f32 {
        self.recorded("GetHorizontalFov", self.camera.get().horizontal_fov)
    }
    fn get_v_to_h_aspect_ratio(&self, _aspect_ratio: f32) -> f32 {
        self.recorded("GetVToHAspectRatio", self.camera.get().aspect_ratio)
    }
    fn get_near_plane_distance(&self, _distance: f32) -> f32 {
        self.recorded("GetNearPlaneDistance", self.camera.get().near_plane)
    }
    fn get_far_plane_distance(&self, _distance: f32) -> f32 {
        self.recorded("GetFarPlaneDistance", self.camera.get().far_plane)
    }
    fn set_on(&self, is_on: bool) {
        self.set("SetOn", &self.is_on, is_on);
    }
    fn set_light(&self, light: D3DLight) {
        self.set("SetLight", &self.light, light);
    }
    fn set_direction(&self, direction: Vector) {
        self.set("SetDirection", &self.direction, direction);
    }
    fn get_on(&self, _is_on: bool) -> bool {
        self.recorded("GetOn", self.is_on.get())
    }
    fn get_light(&self, _light: D3DLight) -> D3DLight {
        self.recorded("GetLight", self.light.get())
    }
    fn get_direction(&self, _direction: Vector) -> Vector {
        self.recorded("GetDirection", self.direction.get())
    }
    fn start_sound(&self, sound: &Rc<ThornSoundEvent>, time: u32) -> bool {
        self.record("StartSound", (self.event(sound), time));
        true
    }
    fn stop_sound(&self) {
        self.record("StopSound", ());
    }
    fn set_properties(
        &self,
        properties: ThornAudioProperties,
        _property_mask: PropertySet<AudioPropertyIndex>,
    ) {
        self.set("SetProperties", &self.audio, properties);
    }
    fn get_properties(
        &self,
        _properties: ThornAudioProperties,
        _property_mask: PropertySet<AudioPropertyIndex>,
    ) -> ThornAudioProperties {
        self.recorded("GetProperties", self.audio.get())
    }
    fn set_reverb(&self, environment: EaxEnvironment, volume: f32, decay: f32, damping: f32) {
        self.set(
            "SetReverb",
            &self.reverb,
            ThornReverbProperties {
                environment,
                volume,
                decay,
                damping,
            },
        );
    }
    fn get_reverb(&self, _reverb: ThornReverbProperties) -> ThornReverbProperties {
        self.recorded("GetReverb", self.reverb.get())
    }
    fn set_fog_on(&self, is_on: bool) {
        self.change_fog("SetFogOn", is_on, |fog| fog.fog_on = is_on);
    }
    fn set_fog_color(&self, color: LightRgb) {
        self.change_fog("SetFogColor", color, |fog| fog.fog_color = color);
    }
    fn set_fog_range(&self, start: f32, end: f32, density: f32) {
        self.change_fog("SetFogRange", (start, end, density), |fog| {
            (fog.fog_start, fog.fog_end, fog.fog_density) = (start, end, density)
        });
    }
    fn set_fog_mode(&self, table: bool, mode: FogMode) {
        self.change_fog("SetFogMode", (table, mode), |fog| {
            (fog.fog_table, fog.fog_mode) = (table, mode)
        });
    }
    fn get_fog_properties(&self, _properties: ThornFogProperties) -> ThornFogProperties {
        self.recorded("GetFogProperties", self.fog.get())
    }
    fn start_particle_system(&self) -> bool {
        self.record("StartParticleSystem", ());
        true
    }
    fn stop_particle_system(&self) {
        self.record("StopParticleSystem", ());
    }
    fn update_particle_system(&self, delta_time: u32) {
        self.record("UpdateParticleSystem", delta_time);
    }
    fn set_particle_system_parameter(&self, parameter: f32) {
        self.set(
            "SetParticleSystemParameter",
            &self.particle_parameter,
            parameter,
        );
    }
    fn get_particle_system_parameter(&self, _parameter: f32) -> f32 {
        self.recorded("GetParticleSystemParameter", self.particle_parameter.get())
    }
}
