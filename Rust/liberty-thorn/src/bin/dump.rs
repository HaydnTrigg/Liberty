use std::cell::{Cell, RefCell};
use std::collections::HashMap;
use std::fmt::Write as _;
use std::panic::{AssertUnwindSafe, catch_unwind};
use std::rc::Rc;

use liberty_engine::mathematics::{Matrix3, Quaternion, Transform, Vector};
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_platform::{EaxEnvironment, FogMode, Log, LogSeverity};
use liberty_thorn::*;

type Output = Rc<RefCell<String>>;

const PRINTED_CALLS: u64 = 200;

struct CallLog {
    out: Output,
    count: Cell<u64>,
    hash: Cell<u64>,
}

impl CallLog {
    fn new(out: Output) -> Rc<CallLog> {
        Rc::new(CallLog {
            out,
            count: Cell::new(0),
            hash: Cell::new(0xCBF29CE484222325),
        })
    }

    fn add(&self, line: &str) {
        self.count.set(self.count.get() + 1);
        let mut hash = self.hash.get();
        for &byte in line.as_bytes().iter().chain(b"\n") {
            hash ^= byte as u64;
            hash = hash.wrapping_mul(0x100000001B3);
        }
        self.hash.set(hash);
        if self.count.get() <= PRINTED_CALLS {
            let mut out = self.out.borrow_mut();
            out.push_str(line);
            out.push('\n');
        }
    }

    fn summary(&self) -> String {
        format!("calls={} hash={:016X}", self.count.get(), self.hash.get())
    }
}

const PATH_PROGRESS: [f32; 12] = [
    -0.5, 0.0, 0.001, 0.1, 0.25, 0.333, 0.5, 0.75, 0.9, 0.999, 1.0, 1.5,
];
const STEPS: [(i32, i32); 6] = [(0, 0), (1, 4), (3, 4), (5, 4), (250, 1000), (-7, 3)];
const RUN_SNAPSHOTS: [u32; 5] = [1, 4, 16, 64, 256];
const LOOP_DELTAS: [i32; 8] = [33, 0, 1, 250, 16, -100, 1000, 33];

fn h(value: f32) -> String {
    format!("{:08X}", value.to_bits())
}

fn d(value: f64) -> String {
    format!("{:016X}", value.to_bits())
}

fn b(value: bool) -> &'static str {
    if value { "1" } else { "0" }
}

fn s(text: Option<&str>) -> String {
    match text {
        None => "null".to_string(),
        Some(text) => {
            let mut out = String::from("\"");
            for character in text.chars() {
                match character {
                    '\\' => out.push_str("\\\\"),
                    '"' => out.push_str("\\\""),
                    _ if (character as u32) < 0x20 || (character as u32) >= 0x7F => {
                        let _ = write!(out, "\\x{:02X}", character as u32);
                    }
                    _ => out.push(character),
                }
            }
            out.push('"');
            out
        }
    }
}

fn v(value: Vector) -> String {
    format!("({} {} {})", h(value.x), h(value.y), h(value.z))
}

fn q(value: Quaternion) -> String {
    format!(
        "({} {} {} {})",
        h(value.w),
        h(value.x),
        h(value.y),
        h(value.z)
    )
}

fn m(value: Matrix3) -> String {
    let mut parts = Vec::new();
    for row in 0..3 {
        for column in 0..3 {
            parts.push(h(value.get(row, column)));
        }
    }
    format!("({})", parts.join(" "))
}

fn t(value: Transform) -> String {
    format!("({} {})", m(value.orientation), v(value.translation))
}

fn rgb(value: LightRgb) -> String {
    format!("({} {} {})", value.r, value.g, value.b)
}

fn col(value: D3DColorValue) -> String {
    format!(
        "({} {} {} {})",
        h(value.r),
        h(value.g),
        h(value.b),
        h(value.a)
    )
}

fn light(value: D3DLight) -> String {
    format!(
        "({} {} {} {} {} {} {} {} {} {} {} {} {})",
        value.r#type.0,
        col(value.diffuse),
        col(value.specular),
        col(value.ambient),
        v(value.position),
        v(value.direction),
        h(value.range),
        h(value.falloff),
        h(value.constant_attenuation),
        h(value.linear_attenuation),
        h(value.quadratic_attenuation),
        h(value.theta),
        h(value.phi)
    )
}

fn light_properties(value: ThornLightProperties) -> String {
    format!(
        "({} {} {} {} {} {} {})",
        rgb(value.color),
        v(value.direction),
        h(value.range),
        h(value.cutoff),
        b(value.is_on),
        b(value.infinite),
        light(value.d3d_light)
    )
}

fn audio(value: ThornAudioProperties) -> String {
    format!(
        "({} {} {} {} {} {} {} {})",
        h(value.attenuation),
        h(value.pan),
        h(value.minimum_distance),
        h(value.maximum_distance),
        value.inside_cone_angle,
        value.outside_cone_angle,
        h(value.outside_cone_attenuation),
        h(value.reverb_mix)
    )
}

fn camera(value: ThornCameraProperties) -> String {
    format!(
        "({} {} {} {})",
        h(value.horizontal_fov),
        h(value.near_plane),
        h(value.far_plane),
        h(value.aspect_ratio)
    )
}

fn fog(value: ThornFogProperties) -> String {
    format!(
        "({} {} {} {} {} {} {})",
        b(value.fog_on),
        b(value.fog_table),
        rgb(value.fog_color),
        value.fog_mode.0,
        h(value.fog_start),
        h(value.fog_end),
        h(value.fog_density)
    )
}

fn reverb(value: ThornReverbProperties) -> String {
    format!(
        "({} {} {} {})",
        value.environment.0,
        h(value.volume),
        h(value.decay),
        h(value.damping)
    )
}

fn scene(value: SceneEntityProperties) -> String {
    format!(
        "({} {} {} {})",
        rgb(value.ambient),
        value.up_axis.0,
        value.front_axis.0,
        fog(value.fog)
    )
}

fn spatial(value: ThornSpatialProperties) -> String {
    format!("({} {})", t(value.transform), q(value.orientation))
}

fn data_pointer<T: ?Sized>(value: &Rc<T>) -> *const () {
    Rc::as_ptr(value) as *const ()
}

struct Recorder {
    entity: String,
    calls: Rc<CallLog>,
    events: Rc<Vec<ThornEventRef>>,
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

impl Recorder {
    fn new(entity: String, calls: Rc<CallLog>, events: Rc<Vec<ThornEventRef>>) -> Recorder {
        Recorder {
            entity,
            calls,
            events,
            position: Cell::new(Vector::default()),
            orientation: Cell::new(Matrix3::identity()),
            floor_height: Cell::new(0.0),
            camera: Cell::new(ThornCameraProperties::default()),
            direction: Cell::new(Vector::default()),
            is_on: Cell::new(false),
            light: Cell::new(D3DLight::default()),
            audio: Cell::new(ThornAudioProperties::default()),
            reverb: Cell::new(ThornReverbProperties {
                environment: EaxEnvironment::Generic,
                ..ThornReverbProperties::default()
            }),
            fog: Cell::new(ThornFogProperties::default()),
            particle_parameter: Cell::new(0.0),
        }
    }

    fn record(&self, method: &str, arguments: &str) {
        self.calls
            .add(&format!("  C {} {} {}", self.entity, method, arguments));
    }

    fn event<T: ?Sized>(&self, event: &Rc<T>) -> i32 {
        let pointer = data_pointer(event);
        self.events
            .iter()
            .position(|candidate| data_pointer(candidate) == pointer)
            .map_or(-1, |index| index as i32)
    }
}

impl ThornControl for Recorder {
    fn set_position(&self, position: Vector) {
        self.position.set(position);
        self.record("SetPosition", &v(position));
    }

    fn set_orientation(&self, orientation: Matrix3) {
        self.orientation.set(orientation);
        self.record("SetOrientation", &m(orientation));
    }

    fn get_position(&self, position: Vector) -> Vector {
        self.record(
            "GetPosition",
            &format!("{} {}", v(position), v(self.position.get())),
        );
        self.position.get()
    }

    fn get_orientation(&self, orientation: Matrix3) -> Matrix3 {
        self.record(
            "GetOrientation",
            &format!("{} {}", m(orientation), m(self.orientation.get())),
        );
        self.orientation.get()
    }

    fn start_motion(&self, motion: &Rc<ThornMotionEvent>) -> bool {
        self.record("StartMotion", &self.event(motion).to_string());
        true
    }

    fn stop_motion(&self, motion: &Rc<ThornMotionEvent>) {
        self.record("StopMotion", &self.event(motion).to_string());
    }

    fn set_floor_height(&self, height: f32) {
        self.floor_height.set(height);
        self.record("SetFloorHeight", &h(height));
    }

    fn update(&self, delta_time: u32) {
        self.record("Update", &delta_time.to_string());
    }

    fn connect_hardpoints(&self, connect: &Rc<ThornConnectHardpointsEvent>) -> bool {
        self.record("ConnectHardpoints", &self.event(connect).to_string());
        true
    }

    fn disconnect_hardpoints(&self, connect: &Rc<ThornConnectHardpointsEvent>) {
        self.record("DisconnectHardpoints", &self.event(connect).to_string());
    }

    fn get_part_transform(
        &self,
        target_type: ThornTargetType,
        target_part: Option<&str>,
        transform: Transform,
    ) -> Transform {
        let result = Transform::new(
            transform.orientation,
            transform.translation + Vector::new(1.5, 2.25, -3.0),
        );
        self.record(
            "GetPartTransform",
            &format!(
                "{} {} {} {}",
                target_type.0,
                s(target_part),
                t(transform),
                t(result)
            ),
        );
        result
    }

    fn get_floor_height(&self) -> f32 {
        self.record("GetFloorHeight", &h(self.floor_height.get()));
        self.floor_height.get()
    }

    fn start_ik(
        &self,
        ik_event: &Rc<ThornIKEvent>,
        position: Vector,
        orientation: Matrix3,
    ) -> bool {
        self.record(
            "StartIK",
            &format!(
                "{} {} {}",
                self.event(ik_event),
                v(position),
                m(orientation)
            ),
        );
        true
    }

    fn stop_ik(&self, ik_event: &Rc<ThornIKEvent>) {
        self.record("StopIK", &self.event(ik_event).to_string());
    }

    fn update_ik(&self, ik_event: &Rc<ThornIKEvent>, position: Vector, orientation: Matrix3) {
        self.record(
            "UpdateIK",
            &format!(
                "{} {} {}",
                self.event(ik_event),
                v(position),
                m(orientation)
            ),
        );
    }

    fn set_horizontal_fov(&self, fov: f32) {
        let mut properties = self.camera.get();
        properties.horizontal_fov = fov;
        self.camera.set(properties);
        self.record("SetHorizontalFov", &h(fov));
    }

    fn set_v_to_h_aspect_ratio(&self) {
        self.record("SetVToHAspectRatio", "");
    }

    fn set_near_plane_distance(&self, distance: f32) {
        let mut properties = self.camera.get();
        properties.near_plane = distance;
        self.camera.set(properties);
        self.record("SetNearPlaneDistance", &h(distance));
    }

    fn set_far_plane_distance(&self, distance: f32) {
        let mut properties = self.camera.get();
        properties.far_plane = distance;
        self.camera.set(properties);
        self.record("SetFarPlaneDistance", &h(distance));
    }

    fn get_horizontal_fov(&self, fov: f32) -> f32 {
        self.record(
            "GetHorizontalFov",
            &format!("{} {}", h(fov), h(self.camera.get().horizontal_fov)),
        );
        self.camera.get().horizontal_fov
    }

    fn get_v_to_h_aspect_ratio(&self, aspect_ratio: f32) -> f32 {
        self.record(
            "GetVToHAspectRatio",
            &format!("{} {}", h(aspect_ratio), h(self.camera.get().aspect_ratio)),
        );
        self.camera.get().aspect_ratio
    }

    fn get_near_plane_distance(&self, distance: f32) -> f32 {
        self.record(
            "GetNearPlaneDistance",
            &format!("{} {}", h(distance), h(self.camera.get().near_plane)),
        );
        self.camera.get().near_plane
    }

    fn get_far_plane_distance(&self, distance: f32) -> f32 {
        self.record(
            "GetFarPlaneDistance",
            &format!("{} {}", h(distance), h(self.camera.get().far_plane)),
        );
        self.camera.get().far_plane
    }

    fn set_on(&self, is_on: bool) {
        self.is_on.set(is_on);
        self.record("SetOn", b(is_on));
    }

    fn set_light(&self, light_value: D3DLight) {
        self.light.set(light_value);
        self.record("SetLight", &light(light_value));
    }

    fn set_direction(&self, direction: Vector) {
        self.direction.set(direction);
        self.record("SetDirection", &v(direction));
    }

    fn get_on(&self, is_on: bool) -> bool {
        self.record("GetOn", &format!("{} {}", b(is_on), b(self.is_on.get())));
        self.is_on.get()
    }

    fn get_light(&self, light_value: D3DLight) -> D3DLight {
        self.record(
            "GetLight",
            &format!("{} {}", light(light_value), light(self.light.get())),
        );
        self.light.get()
    }

    fn get_direction(&self, direction: Vector) -> Vector {
        self.record(
            "GetDirection",
            &format!("{} {}", v(direction), v(self.direction.get())),
        );
        self.direction.get()
    }

    fn start_sound(&self, sound: &Rc<ThornSoundEvent>, time: u32) -> bool {
        self.record("StartSound", &format!("{} {}", self.event(sound), time));
        true
    }

    fn stop_sound(&self) {
        self.record("StopSound", "");
    }

    fn set_properties(
        &self,
        properties: ThornAudioProperties,
        property_mask: PropertySet<AudioPropertyIndex>,
    ) {
        self.audio.set(properties);
        self.record(
            "SetProperties",
            &format!("{} {}", audio(properties), property_mask),
        );
    }

    fn get_properties(
        &self,
        properties: ThornAudioProperties,
        property_mask: PropertySet<AudioPropertyIndex>,
    ) -> ThornAudioProperties {
        self.record(
            "GetProperties",
            &format!(
                "{} {} {}",
                audio(properties),
                audio(self.audio.get()),
                property_mask
            ),
        );
        self.audio.get()
    }

    fn set_reverb(&self, environment: EaxEnvironment, volume: f32, decay: f32, damping: f32) {
        self.reverb.set(ThornReverbProperties {
            environment,
            volume,
            decay,
            damping,
        });
        self.record("SetReverb", &reverb(self.reverb.get()));
    }

    fn get_reverb(&self, reverb_value: ThornReverbProperties) -> ThornReverbProperties {
        self.record(
            "GetReverb",
            &format!("{} {}", reverb(reverb_value), reverb(self.reverb.get())),
        );
        self.reverb.get()
    }

    fn set_fog_on(&self, is_on: bool) {
        let mut properties = self.fog.get();
        properties.fog_on = is_on;
        self.fog.set(properties);
        self.record("SetFogOn", b(is_on));
    }

    fn set_fog_color(&self, color: LightRgb) {
        let mut properties = self.fog.get();
        properties.fog_color = color;
        self.fog.set(properties);
        self.record("SetFogColor", &rgb(color));
    }

    fn set_fog_range(&self, start: f32, end: f32, density: f32) {
        let mut properties = self.fog.get();
        properties.fog_start = start;
        properties.fog_end = end;
        properties.fog_density = density;
        self.fog.set(properties);
        self.record(
            "SetFogRange",
            &format!("{} {} {}", h(start), h(end), h(density)),
        );
    }

    fn set_fog_mode(&self, table: bool, mode: FogMode) {
        let mut properties = self.fog.get();
        properties.fog_table = table;
        properties.fog_mode = mode;
        self.fog.set(properties);
        self.record("SetFogMode", &format!("{} {}", b(table), mode.0));
    }

    fn get_fog_properties(&self, properties: ThornFogProperties) -> ThornFogProperties {
        self.record(
            "GetFogProperties",
            &format!("{} {}", fog(properties), fog(self.fog.get())),
        );
        self.fog.get()
    }

    fn start_particle_system(&self) -> bool {
        self.record("StartParticleSystem", "");
        true
    }

    fn stop_particle_system(&self) {
        self.record("StopParticleSystem", "");
    }

    fn update_particle_system(&self, delta_time: u32) {
        self.record("UpdateParticleSystem", &delta_time.to_string());
    }

    fn set_particle_system_parameter(&self, parameter: f32) {
        self.particle_parameter.set(parameter);
        self.record("SetParticleSystemParameter", &h(parameter));
    }

    fn get_particle_system_parameter(&self, parameter: f32) -> f32 {
        self.record(
            "GetParticleSystemParameter",
            &format!("{} {}", h(parameter), h(self.particle_parameter.get())),
        );
        self.particle_parameter.get()
    }

    fn start_script(&self, start_time: u32) -> bool {
        self.record("StartScript", &start_time.to_string());
        true
    }

    fn update_script(&self, delta_time: i32) {
        self.record("UpdateScript", &delta_time.to_string());
    }

    fn stop_script(&self) {
        self.record("StopScript", "");
    }
}

fn entity_class(entity: &ThornEntityRef) -> &'static str {
    if entity.is::<ThornCompoundEntity>() {
        "CompoundEntity"
    } else if entity.is::<ThornParticleSystemEntity>() {
        "ParticleSystemEntity"
    } else if entity.is::<ThornSoundEntity>() {
        "SoundEntity"
    } else if entity.is::<ThornCameraEntity>() {
        "CameraEntity"
    } else if entity.is::<ThornLightEntity>() {
        "LightEntity"
    } else if entity.is::<ThornSceneEntity>() {
        "SceneEntity"
    } else if entity.is::<ThornMotionPathEntity>() {
        "MotionPathEntity"
    } else {
        "Entity"
    }
}

fn dump_entity(out: &mut String, entity: &ThornEntityRef) {
    let base = entity.base();
    let _ = writeln!(
        out,
        "  ENTITY {} {} type={} ref={} ambient={} dynamic={} sound3d={} pos={} orient={} label={} template={} lt={} srt={} star={} backdrop={} control={}",
        base.index(),
        entity_class(entity),
        base.entity_type.get().0,
        b(base.is_reference.get()),
        b(base.lit_ambient.get()),
        b(base.lit_dynamic.get()),
        b(base.is_3d_sound.get()),
        v(base.position.get()),
        m(base.orientation.get()),
        s(base.label.borrow().as_deref()),
        s(base.template_name.borrow().as_deref()),
        base.light_group.get(),
        base.sort_group.get(),
        b(base.is_star_sphere.get()),
        b(base.is_backdrop.get()),
        b(base.has_control_for_testing())
    );
    for (key, value) in base.user_strings_for_testing() {
        let _ = writeln!(out, "    USER {}={}", s(Some(&key)), s(Some(&value)));
    }
    if let Some(compound) = entity.downcast_ref::<ThornCompoundEntity>() {
        let _ = writeln!(
            out,
            "    floor={} current={}",
            h(compound.floor_height.get()),
            h(compound.current_floor_height_for_testing())
        );
    } else if let Some(particle_system) = entity.downcast_ref::<ThornParticleSystemEntity>() {
        let _ = writeln!(
            out,
            "    parameter={} current={}",
            h(particle_system.parameter.get()),
            h(particle_system.current_parameter_for_testing())
        );
    } else if let Some(sound) = entity.downcast_ref::<ThornSoundEntity>() {
        let _ = writeln!(
            out,
            "    properties={} current={}",
            audio(sound.properties.get()),
            audio(sound.current_for_testing())
        );
    } else if let Some(camera_entity) = entity.downcast_ref::<ThornCameraEntity>() {
        let links: Vec<String> = camera_entity
            .link_indices_for_testing()
            .iter()
            .map(|index| index.to_string())
            .collect();
        let _ = writeln!(
            out,
            "    properties={} current={} links=[{}]",
            camera(camera_entity.properties.get()),
            camera(camera_entity.current_for_testing()),
            links.join(" ")
        );
    } else if let Some(light_entity) = entity.downcast_ref::<ThornLightEntity>() {
        let _ = writeln!(
            out,
            "    properties={} current={}",
            light_properties(light_entity.properties.get()),
            light_properties(light_entity.current_for_testing())
        );
    } else if let Some(scene_entity) = entity.downcast_ref::<ThornSceneEntity>() {
        let _ = writeln!(
            out,
            "    properties={} current={}",
            scene(scene_entity.properties.get()),
            scene(scene_entity.current_for_testing())
        );
    } else if let Some(motion_path) = entity.downcast_ref::<ThornMotionPathEntity>() {
        let properties = motion_path.properties.borrow().clone();
        let _ = writeln!(
            out,
            "    path_type={} path={}",
            s(properties.path_type.as_deref()),
            b(properties.path.is_some())
        );
    }
}

fn dump_path(out: &mut String, entity: &ThornEntityRef) {
    let Some(motion_path) = entity.downcast_ref::<ThornMotionPathEntity>() else {
        return;
    };
    let Some(path) = motion_path.properties.borrow().path.clone() else {
        return;
    };
    let mut progresses: Vec<f32> = PATH_PROGRESS.to_vec();
    for index in 0..=64 {
        progresses.push(index as f32 / 64.0);
    }
    for progress in progresses {
        let mut position = Vector::default();
        let mut tangent = Vector::default();
        let mut orientation = Quaternion::default();
        let has_position = path.get_position(progress, &mut position);
        let has_tangent = path.get_tangent(progress, &mut tangent);
        let has_orientation = path.get_orientation(progress, &mut orientation);
        let _ = writeln!(
            out,
            "    PATH {} {} {} {} {} {} {}",
            h(progress),
            b(has_position),
            v(position),
            b(has_tangent),
            v(tangent),
            b(has_orientation),
            q(orientation)
        );
    }
}

fn event_class(event: &ThornEventRef) -> &'static str {
    if event.is::<ThornSetCameraEvent>() {
        "SetCameraEvent"
    } else if event.is::<ThornSoundEvent>() {
        "SoundEvent"
    } else if event.is::<ThornLightPropertyAnimationEvent>() {
        "LightPropertyAnimationEvent"
    } else if event.is::<ThornCameraPropertyAnimationEvent>() {
        "CameraPropertyAnimationEvent"
    } else if event.is::<ThornPathAnimationEvent>() {
        "PathAnimationEvent"
    } else if event.is::<ThornSpatialPropertyAnimationEvent>() {
        "SpatialPropertyAnimationEvent"
    } else if event.is::<ThornAttachEntityEvent>() {
        "AttachEntityEvent"
    } else if event.is::<ThornConnectHardpointsEvent>() {
        "ConnectHardpointsEvent"
    } else if event.is::<ThornMotionEvent>() {
        "MotionEvent"
    } else if event.is::<ThornIKEvent>() {
        "IKEvent"
    } else if event.is::<ThornSubSceneEvent>() {
        "SubSceneEvent"
    } else if event.is::<ThornParticleSystemEvent>() {
        "ParticleSystemEvent"
    } else if event.is::<ThornParticleSystemPropertyAnimationEvent>() {
        "ParticleSystemPropertyAnimationEvent"
    } else if event.is::<ThornAudioPropertyAnimationEvent>() {
        "AudioPropertyAnimationEvent"
    } else if event.is::<ThornFogPropertyAnimationEvent>() {
        "FogPropertyAnimationEvent"
    } else if event.is::<ThornReverbPropertyAnimationEvent>() {
        "ReverbPropertyAnimationEvent"
    } else if event.is::<ThornFloorHeightAnimationEvent>() {
        "FloorHeightAnimationEvent"
    } else if event.is::<ThornSubtitleEvent>() {
        "SubtitleEvent"
    } else {
        "?"
    }
}

fn curve_class(curve: &Rc<dyn ParameterCurve>) -> &'static str {
    let any: &dyn std::any::Any = &**curve;
    if any.is::<FreeFormCurve>() {
        "FreeFormCurve"
    } else if any.is::<CatmullRomCurve>() {
        "CatmullRomCurve"
    } else {
        "?"
    }
}

fn dump_event(out: &mut String, index: usize, event: &ThornEventRef) {
    let base = event.base();
    let curve = base.parameter_curve.borrow().clone();
    let _ = writeln!(
        out,
        "  EVENT {} {} type={} time={} usd={} flags={:08X} duration={} period={} end={} entity={} target={} curve={}",
        index,
        event_class(event),
        base.event_type().0,
        base.event_time.get(),
        b(base.use_script_duration.get()),
        base.event_flags.get(),
        base.duration.get(),
        base.parameter_curve_period.get(),
        base.end_time_for_testing(),
        base.entity_index(),
        base.target_entity_index(),
        curve.as_ref().map_or("null", curve_class)
    );
    let line = if let Some(sound) = event.downcast_ref::<ThornSoundEvent>() {
        format!(
            "start={} loop={}",
            sound.start_time.get(),
            b(sound.r#loop.get())
        )
    } else if let Some(light_event) = event.downcast_ref::<ThornLightPropertyAnimationEvent>() {
        format!(
            "animated={} target={}",
            light_event.animated_properties.get(),
            light_properties(light_event.target_properties.get())
        )
    } else if let Some(camera_event) = event.downcast_ref::<ThornCameraPropertyAnimationEvent>() {
        format!(
            "animated={} target={}",
            camera_event.animated_properties.get(),
            camera(camera_event.target_properties.get())
        )
    } else if let Some(path) = event.downcast_ref::<ThornPathAnimationEvent>() {
        format!(
            "start={} stop={} length={} offset={} up={} front={} position={} orientation={} look={}",
            h(path.start_percent.get()),
            h(path.stop_percent.get()),
            h(path.length.get()),
            v(path.offset.get()),
            path.up_axis.get().0,
            path.front_axis.get().0,
            b(path.update_position.get()),
            b(path.update_orientation.get()),
            b(path.look_at_entity.get())
        )
    } else if let Some(spatial_event) = event.downcast_ref::<ThornSpatialPropertyAnimationEvent>() {
        format!(
            "animated={} target={} quaternion={} angle={} axis={} part={} target_type={}",
            spatial_event.animated_properties.get(),
            spatial(spatial_event.target_properties.get()),
            b(spatial_event.quaternion_orientation.get()),
            h(spatial_event.axis_rotation_angle.get()),
            spatial_event.axis_rotation_axis.get().0,
            s(spatial_event.target_part.borrow().as_deref()),
            spatial_event.target_type.get().0
        )
    } else if let Some(attach) = event.downcast_ref::<ThornAttachEntityEvent>() {
        format!(
            "offset={} target_type={} up={} front={} part={} position={} orientation={} look={} relative={} parent={} orientation_relative={}",
            v(attach.offset.get()),
            attach.target_type.get().0,
            attach.up_axis.get().0,
            attach.front_axis.get().0,
            s(attach.target_part.borrow().as_deref()),
            b(attach.update_position.get()),
            b(attach.update_orientation.get()),
            b(attach.look_at_entity.get()),
            b(attach.entity_relative.get()),
            b(attach.parent_child.get()),
            b(attach.orientation_relative.get())
        )
    } else if let Some(connect) = event.downcast_ref::<ThornConnectHardpointsEvent>() {
        format!(
            "hardpoint={} parent={}",
            s(connect.hardpoint.borrow().as_deref()),
            s(connect.parent_hardpoint.borrow().as_deref())
        )
    } else if let Some(motion) = event.downcast_ref::<ThornMotionEvent>() {
        format!(
            "start={} transition={} scale={} weight={} script={} heading={} bone={} translation={} loop={}",
            h(motion.start_time.get()),
            h(motion.transition_duration.get()),
            h(motion.time_scale.get()),
            h(motion.weight.get()),
            s(motion.script_name.borrow().as_deref()),
            h(motion.heading.get()),
            s(motion.locked_bone.borrow().as_deref()),
            h(motion.translation_scale.get()),
            b(motion.r#loop.get())
        )
    } else if let Some(ik) = event.downcast_ref::<ThornIKEvent>() {
        format!(
            "count={} up={} front={} damping={} point={} move={} transition={} effector={} part={} target_type={} flags={:08X} transform={}",
            ik.count_to_root.get(),
            ik.up_axis.get().0,
            ik.front_axis.get().0,
            h(ik.damping_factor.get()),
            b(ik.point_at.get()),
            b(ik.move_to.get()),
            h(ik.transition_duration.get()),
            s(ik.end_effector.borrow().as_deref()),
            s(ik.target_part.borrow().as_deref()),
            ik.target_type.get().0,
            ik.flags().0,
            t(ik.end_effector_transform.get())
        )
    } else if let Some(sub_scene) = event.downcast_ref::<ThornSubSceneEvent>() {
        format!("start={}", h(sub_scene.start_time.get()))
    } else if let Some(particle_system) =
        event.downcast_ref::<ThornParticleSystemPropertyAnimationEvent>()
    {
        format!(
            "animates={} target={}",
            b(particle_system.animates_parameter.get()),
            h(particle_system.target_parameter.get())
        )
    } else if let Some(audio_event) = event.downcast_ref::<ThornAudioPropertyAnimationEvent>() {
        format!(
            "animated={} target={}",
            audio_event.animated_properties.get(),
            audio(audio_event.target_properties.get())
        )
    } else if let Some(fog_event) = event.downcast_ref::<ThornFogPropertyAnimationEvent>() {
        format!(
            "animated={} target={}",
            fog_event.animated_properties.get(),
            fog(fog_event.target_properties.get())
        )
    } else if let Some(reverb_event) = event.downcast_ref::<ThornReverbPropertyAnimationEvent>() {
        format!(
            "animated={} target={}",
            reverb_event.animated_properties.get(),
            reverb(reverb_event.target_properties.get())
        )
    } else if let Some(floor) = event.downcast_ref::<ThornFloorHeightAnimationEvent>() {
        format!(
            "floor={} part={} target_type={}",
            h(floor.floor_height.get()),
            s(floor.target_part.borrow().as_deref()),
            floor.target_type.get().0
        )
    } else {
        String::new()
    };
    if !line.is_empty() {
        let _ = writeln!(out, "    {line}");
    }
}

fn dump_curve(out: &mut String, index: usize, event: &ThornEventRef) {
    let Some(curve) = event.base().parameter_curve.borrow().clone() else {
        return;
    };
    let _ = write!(out, "  CURVE {index} keys");
    for key in curve.base().sorted_keys().iter() {
        let _ = write!(
            out,
            " ({} {} {} {} {})",
            h(key.time),
            h(key.value),
            h(key.in_tangent),
            h(key.out_tangent),
            key.id
        );
    }
    out.push('\n');
    let mut times: Vec<f32> = vec![-0.1];
    for index in 0..=40 {
        times.push(index as f32 / 40.0);
    }
    times.push(1.1);
    let _ = write!(out, "    E");
    for time in times {
        let _ = write!(out, " {}", h(curve.evaluate(time)));
    }
    out.push('\n');
    let _ = write!(out, "    S");
    for (step, count) in STEPS {
        let _ = write!(out, " {}", h(curve.evaluate_step(step, count)));
    }
    out.push('\n');
}

fn dump_value(
    out: &mut String,
    value: &ThnValue,
    seen: &mut HashMap<*const ThnTable, usize>,
    depth: usize,
) {
    match value.kind() {
        ThnKind::Nil => out.push_str("nil"),
        ThnKind::Number => {
            let _ = write!(out, "n:{}", d(value.number()));
        }
        ThnKind::String => {
            let _ = write!(out, "s:{}", s(value.string()));
        }
        ThnKind::Table => {
            let table = value.table().expect("table");
            let pointer = Rc::as_ptr(table);
            if let Some(id) = seen.get(&pointer) {
                let _ = write!(out, "t#{id}");
                return;
            }
            let id = seen.len();
            seen.insert(pointer, id);
            let _ = writeln!(out, "t{id}{{");
            for (key, entry) in table.entries() {
                out.push_str(&"  ".repeat(depth + 2));
                dump_value(out, &key, seen, depth + 1);
                out.push_str(" = ");
                dump_value(out, &entry, seen, depth + 1);
                out.push('\n');
            }
            out.push_str(&"  ".repeat(depth + 1));
            out.push('}');
        }
    }
}

fn load_result(bytes: &[u8]) -> String {
    match catch_unwind(AssertUnwindSafe(|| ThnScript::load(bytes))) {
        Ok(Ok(globals)) => format!("OK {}", globals.entries().len()),
        Ok(Err(message)) => format!("ERR {message}"),
        Err(payload) => format!("PANIC {}", panic_message(&payload)),
    }
}

fn panic_message(payload: &Box<dyn std::any::Any + Send>) -> String {
    if let Some(text) = payload.downcast_ref::<String>() {
        text.clone()
    } else if let Some(text) = payload.downcast_ref::<&str>() {
        text.to_string()
    } else {
        "?".to_string()
    }
}

fn snapshot(out: &Output, calls: &CallLog, label: &str, player: &ThornPlayer) {
    let mut text = String::new();
    let _ = writeln!(
        text,
        "  SNAP {} state={} current={} duration={} looping={} {}",
        label,
        player.state() as i32,
        player.current_time(),
        player.duration(),
        b(player.looping()),
        calls.summary()
    );
    for entity in player.entities() {
        dump_entity(&mut text, &entity);
    }
    for (index, event) in player.events().iter().enumerate() {
        dump_event(&mut text, index, event);
    }
    out.borrow_mut().push_str(&text);
}

fn bind(calls: &Rc<CallLog>, player: &ThornPlayer) -> Vec<ThornEntityRef> {
    let events = Rc::new(player.events());
    let mut bound = Vec::new();
    for entity in player.entities() {
        if entity.base().entity_type.get() != ThornEntityType::MotionPath {
            let name = match entity.base().label.borrow().as_deref() {
                Some(label) => s(Some(label)),
                None => entity.base().index().to_string(),
            };
            entity.bind(Rc::new(Recorder::new(name, calls.clone(), events.clone())));
            bound.push(entity);
        }
    }
    bound
}

fn dump_script(out: &Output, path: &str, bytes: &[u8]) {
    {
        let mut text = out.borrow_mut();
        let length = bytes.len();
        let _ = writeln!(text, "  LOAD full {}", load_result(bytes));
        let _ = writeln!(
            text,
            "  LOAD short1 {}",
            load_result(&bytes[..length.saturating_sub(1)])
        );
        let _ = writeln!(text, "  LOAD half {}", load_result(&bytes[..length / 2]));
        let _ = writeln!(
            text,
            "  LOAD head {}",
            load_result(&bytes[..length.min(12)])
        );
        let _ = writeln!(text, "  LOAD empty {}", load_result(&[]));
        let mut appended = bytes.to_vec();
        appended.push(0);
        let _ = writeln!(text, "  LOAD appended {}", load_result(&appended));
        if let Ok(globals) = ThnScript::load(bytes) {
            text.push_str("  GLOBALS ");
            let mut seen = HashMap::new();
            dump_value(&mut text, &ThnValue::from(globals), &mut seen, 0);
            text.push('\n');
        }
        let short = ThornPlayer::new();
        let _ = writeln!(
            text,
            "  READ short1 {}",
            b(short.read(Some(&bytes[..length.saturating_sub(1)]), path))
        );
        let _ = writeln!(text, "  READ empty {}", b(short.read(Some(&[]), path)));
        let _ = writeln!(
            text,
            "  READ none {} state={}",
            b(short.read(None, path)),
            short.state() as i32
        );
    }

    let player = ThornPlayer::new();
    let read = player.read(Some(bytes), path);
    {
        let mut text = out.borrow_mut();
        let _ = writeln!(
            text,
            "  READ full {} state={} duration={}",
            b(read),
            player.state() as i32,
            player.duration()
        );
        for entity in player.entities() {
            dump_entity(&mut text, &entity);
            dump_path(&mut text, &entity);
        }
        for (index, event) in player.events().iter().enumerate() {
            dump_event(&mut text, index, event);
            dump_curve(&mut text, index, event);
        }
    }
    if !read {
        return;
    }

    out.borrow_mut().push_str("  RUN thn\n");
    let calls = CallLog::new(out.clone());
    let bound = bind(&calls, &player);
    player.start(0);
    snapshot(out, &calls, "start", &player);
    let mut steps: u32 = 0;
    let mut time: u32 = 0;
    while time <= player.duration().wrapping_add(1000) && time < 30000 {
        player.update(33);
        steps += 1;
        if RUN_SNAPSHOTS.contains(&steps) {
            snapshot(out, &calls, &format!("step{steps}"), &player);
        }
        time += 33;
    }
    snapshot(out, &calls, "end", &player);
    player.stop();
    snapshot(out, &calls, "stop", &player);
    for entity in &bound {
        entity.release();
    }
    snapshot(out, &calls, "released", &player);

    out.borrow_mut().push_str("  RUN loop\n");
    let looping = ThornPlayer::new();
    looping.read(Some(bytes), path);
    looping.set_looping(true);
    let calls = CallLog::new(out.clone());
    let bound = bind(&calls, &looping);
    looping.set_position(Vector::new(10.0, -5.0, 2.5));
    let mut orientation = Matrix3::identity();
    orientation.y_rotate_left(0.75);
    orientation.x_rotate_left(0.25);
    looping.set_orientation(orientation);
    let _ = writeln!(
        out.borrow_mut(),
        "  SCENE {} {}",
        v(looping.get_position(Vector::default())),
        m(looping.get_orientation(Matrix3::identity()))
    );
    looping.start(0);
    for step in 0..64 {
        looping.update(LOOP_DELTAS[step % LOOP_DELTAS.len()]);
        if step == 7 || step == 31 || step == 63 {
            snapshot(out, &calls, &format!("loop{step}"), &looping);
        }
    }
    looping.start(500);
    snapshot(out, &calls, "restart", &looping);
    looping.stop();
    snapshot(out, &calls, "stop", &looping);
    for entity in &bound {
        entity.release();
    }

    out.borrow_mut().push_str("  RUN unbound\n");
    let unbound = ThornPlayer::new();
    unbound.read(Some(bytes), path);
    unbound.start(0);
    let mut steps = 0;
    while unbound.current_time() <= unbound.duration().wrapping_add(200) && steps < 400 {
        unbound.update(100);
        steps += 1;
    }
    let calls = CallLog::new(out.clone());
    snapshot(out, &calls, "end", &unbound);
    unbound.stop();
    let _ = writeln!(
        out.borrow_mut(),
        "  RESET {} state={}",
        b(unbound.read(None, path)),
        unbound.state() as i32
    );
}

fn collect(folder: &str, prefix: &str, files: &mut Vec<String>) {
    for entry in FileSystem::enumerate_file_system_entries(folder, "*").unwrap_or_default() {
        let name = entry
            .rsplit(['\\', '/'])
            .next()
            .unwrap_or(&entry)
            .to_string();
        let relative = if prefix.is_empty() {
            name.clone()
        } else {
            format!("{prefix}\\{name}")
        };
        if FileSystem::directory_exists(&entry) {
            collect(&entry, &relative, files);
        } else if name.len() > 4 && name.to_ascii_lowercase().ends_with(".thn") {
            files.push(relative);
        }
    }
}

fn main() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 3 {
        eprintln!("usage: liberty-thorn-dump <data folder> <output>");
        std::process::exit(2);
    }
    let (data, output) = (&arguments[1], &arguments[2]);
    Log::set_max_severity(LogSeverity::Fatal);
    std::panic::set_hook(Box::new(|_| {}));

    DataFolder::open(data);
    let root = DataFolder::root();
    let mut files = Vec::new();
    collect(&root, "", &mut files);
    files.sort_by(|left, right| left.encode_utf16().cmp(right.encode_utf16()));

    if let Err(error) = FileSystem::write_all_bytes(output, &[]) {
        eprintln!("{output}: {error}");
        std::process::exit(1);
    }
    let out: Output = Rc::new(RefCell::new(String::new()));
    for relative in &files {
        let full = DataFolder::path(relative);
        let bytes = FileSystem::read_all_bytes(&full).unwrap_or_default();
        let _ = writeln!(
            out.borrow_mut(),
            "FILE {} {}",
            s(Some(relative)),
            bytes.len()
        );
        if let Err(payload) = catch_unwind(AssertUnwindSafe(|| dump_script(&out, relative, &bytes)))
        {
            let _ = writeln!(out.borrow_mut(), "  PANIC {}", panic_message(&payload));
        }
        let loader = ThornPlayer::new();
        let _ = writeln!(
            out.borrow_mut(),
            "  LOADSCRIPT {} {}",
            b(loader.load_script(&full)),
            b(loader.load_script(&format!("{full}.missing")))
        );
        if out.borrow().len() > 64 << 20 {
            let text = std::mem::take(&mut *out.borrow_mut());
            if let Err(error) = FileSystem::append_all_bytes(output, text.as_bytes()) {
                eprintln!("{output}: {error}");
                std::process::exit(1);
            }
        }
    }
    let _ = writeln!(out.borrow_mut(), "SCRIPTS {}", files.len());
    let text = std::mem::take(&mut *out.borrow_mut());
    if let Err(error) = FileSystem::append_all_bytes(output, text.as_bytes()) {
        eprintln!("{output}: {error}");
        std::process::exit(1);
    }
}
