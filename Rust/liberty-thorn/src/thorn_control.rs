use std::rc::Rc;

use liberty_engine::mathematics::{Matrix3, Transform, Vector};
use liberty_platform::{EaxEnvironment, FogMode};

use crate::{
    AudioPropertyIndex, D3DLight, IMotionPath, LightRgb, PropertySet, ThornAudioProperties,
    ThornConnectHardpointsEvent, ThornFogProperties, ThornIKEvent, ThornMotionEvent,
    ThornReverbProperties, ThornSoundEvent, ThornTargetType,
};

pub trait ThornControl {
    fn as_motion_path(self: Rc<Self>) -> Option<Rc<dyn IMotionPath>> {
        None
    }

    fn set_position(&self, _position: Vector) {}

    fn set_orientation(&self, _orientation: Matrix3) {}

    fn get_position(&self, position: Vector) -> Vector {
        position
    }

    fn get_orientation(&self, orientation: Matrix3) -> Matrix3 {
        orientation
    }

    fn start_motion(&self, _motion: &Rc<ThornMotionEvent>) -> bool {
        false
    }

    fn stop_motion(&self, _motion: &Rc<ThornMotionEvent>) {}

    fn set_floor_height(&self, _height: f32) {}

    fn update(&self, _delta_time: u32) {}

    fn connect_hardpoints(&self, _connect: &Rc<ThornConnectHardpointsEvent>) -> bool {
        false
    }

    fn disconnect_hardpoints(&self, _connect: &Rc<ThornConnectHardpointsEvent>) {}

    fn get_part_transform(
        &self,
        _target_type: ThornTargetType,
        _target_part: Option<&str>,
        transform: Transform,
    ) -> Transform {
        transform
    }

    fn get_floor_height(&self) -> f32 {
        0.0
    }

    fn start_ik(
        &self,
        _ik_event: &Rc<ThornIKEvent>,
        _position: Vector,
        _orientation: Matrix3,
    ) -> bool {
        false
    }

    fn stop_ik(&self, _ik_event: &Rc<ThornIKEvent>) {}

    fn update_ik(&self, _ik_event: &Rc<ThornIKEvent>, _position: Vector, _orientation: Matrix3) {}

    fn set_horizontal_fov(&self, _fov: f32) {}

    fn set_v_to_h_aspect_ratio(&self) {}

    fn set_near_plane_distance(&self, _distance: f32) {}

    fn set_far_plane_distance(&self, _distance: f32) {}

    fn get_horizontal_fov(&self, fov: f32) -> f32 {
        fov
    }

    fn get_v_to_h_aspect_ratio(&self, aspect_ratio: f32) -> f32 {
        aspect_ratio
    }

    fn get_near_plane_distance(&self, distance: f32) -> f32 {
        distance
    }

    fn get_far_plane_distance(&self, distance: f32) -> f32 {
        distance
    }

    fn set_on(&self, _is_on: bool) {}

    fn set_light(&self, _light: D3DLight) {}

    fn set_direction(&self, _direction: Vector) {}

    fn get_on(&self, is_on: bool) -> bool {
        is_on
    }

    fn get_light(&self, light: D3DLight) -> D3DLight {
        light
    }

    fn get_direction(&self, direction: Vector) -> Vector {
        direction
    }

    fn start_sound(&self, _sound: &Rc<ThornSoundEvent>, _time: u32) -> bool {
        false
    }

    fn stop_sound(&self) {}

    fn set_properties(
        &self,
        _properties: ThornAudioProperties,
        _property_mask: PropertySet<AudioPropertyIndex>,
    ) {
    }

    fn get_properties(
        &self,
        properties: ThornAudioProperties,
        _property_mask: PropertySet<AudioPropertyIndex>,
    ) -> ThornAudioProperties {
        properties
    }

    fn set_reverb(&self, _environment: EaxEnvironment, _volume: f32, _decay: f32, _damping: f32) {}

    fn get_reverb(&self, reverb: ThornReverbProperties) -> ThornReverbProperties {
        reverb
    }

    fn set_fog_on(&self, _is_on: bool) {}

    fn set_fog_color(&self, _color: LightRgb) {}

    fn set_fog_range(&self, _start: f32, _end: f32, _density: f32) {}

    fn set_fog_mode(&self, _table: bool, _mode: FogMode) {}

    fn get_fog_properties(&self, properties: ThornFogProperties) -> ThornFogProperties {
        properties
    }

    fn start_particle_system(&self) -> bool {
        false
    }

    fn stop_particle_system(&self) {}

    fn update_particle_system(&self, _delta_time: u32) {}

    fn set_particle_system_parameter(&self, _parameter: f32) {}

    fn get_particle_system_parameter(&self, parameter: f32) -> f32 {
        parameter
    }

    fn start_script(&self, _start_time: u32) -> bool {
        false
    }

    fn update_script(&self, _delta_time: i32) {}

    fn stop_script(&self) {}
}
