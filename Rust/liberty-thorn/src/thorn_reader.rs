use std::cell::Cell;
use std::rc::Rc;

use indexmap::IndexMap;
use liberty_engine::mathematics::{MathConstants, Matrix3, Quaternion, Vector};
use liberty_files::ini::Numbers;
use liberty_platform::{EaxEnvironment, FloatConversion, FogMode, LightType, Log};

use crate::thorn_event::create;
use crate::thorn_utilities::ThornUtilities;
use crate::{
    AudioPropertyIndex, Axis, CameraPropertyIndex, D3DColorValue, FogPropertyIndex,
    LightPropertyIndex, LightRgb, MotionPathProperties, PropertyIndex, PropertySet,
    ReverbPropertyIndex, SpatialPropertyIndex, ThnKind, ThnTable, ThnValue, ThornAttachEntityEvent,
    ThornAudioProperties, ThornAudioPropertyAnimationEvent, ThornCameraEntity,
    ThornCameraPropertyAnimationEvent, ThornCompoundEntity, ThornConnectHardpointsEvent,
    ThornCurveTypes, ThornEntityBase, ThornEntityRef, ThornEntityType, ThornEvent, ThornEventRef,
    ThornEventType, ThornFloorHeightAnimationEvent, ThornFogProperties,
    ThornFogPropertyAnimationEvent, ThornIKEvent, ThornLightEntity, ThornLightProperties,
    ThornLightPropertyAnimationEvent, ThornMotionEvent, ThornMotionPathEntity,
    ThornParticleSystemEntity, ThornParticleSystemPropertyAnimationEvent, ThornPathAnimationEvent,
    ThornPathTypes, ThornPlayer, ThornReverbProperties, ThornReverbPropertyAnimationEvent,
    ThornSceneEntity, ThornSoundEntity, ThornSoundEvent, ThornSpatialPropertyAnimationEvent,
    ThornSubSceneEvent, ThornTargetType,
};

const OLD_EVENT_START: ThornEventType = ThornEventType(23);

const REFERENCE_ENTITY_FLAG: u32 = 0x01;
const LIT_AMBIENT_ENTITY_FLAG: u32 = 0x02;
const LIT_DYNAMIC_ENTITY_FLAG: u32 = 0x04;
const SPATIAL_SOUND_ENTITY_FLAG: u32 = 0x02;

const USE_SCRIPT_DURATION_FLAG: u32 = 0x01;
const LOOP_MOTION_FLAG: u32 = 0x02;
const SPATIAL_SOUND_FLAG: u32 = 0x02;
const LOOP_SOUND_FLAG: u32 = 0x08;
const UPDATE_POSITION_FLAG: u32 = 0x02;
const UPDATE_ORIENTATION_FLAG: u32 = 0x04;
const LOOK_AT_ENTITY_FLAG: u32 = 0x08;
const QUATERNION_ORIENTATION_FLAG: u32 = 0x10;
const ENTITY_RELATIVE_FLAG: u32 = 0x20;
const PARENT_CHILD_FLAG: u32 = 0x40;
const ORIENTATION_RELATIVE_FLAG: u32 = 0x80;

const EVENT_TYPE_NAMES: [&str; 20] = [
    "UNDEFINED",
    "USER_EVENT",
    "SET_MONITOR",
    "START_SOUND",
    "START_LIGHT_PROPERTY_ANIM",
    "START_CAMERA_PROPERTY_ANIM",
    "START_SPATIAL_PROPERTY_ANIM",
    "START_IK",
    "START_PATH_MOTION",
    "ATTACH_ENTITY",
    "CONNECT_ENTITY",
    "START_MOTION",
    "USER",
    "START_PSYS",
    "START_PSYS_PROPERTY_ANIM",
    "START_AUDIO_PROPERTY_ANIM",
    "START_FOG_PROPERTY_ANIM",
    "START_REVERB_PROP_ANIM",
    "START_FLR_HEIGHT_ANIM",
    "SUBTITLE",
];

pub struct ThornReader;

impl ThornReader {
    pub fn read(globals: &Rc<ThnTable>, player: &ThornPlayer) -> Option<u32> {
        let entities = globals.get(&ThnValue::from("entities"));
        if !is_table(&entities) {
            return None;
        }
        let entity_count = count_tables(&entities);
        let events = globals.get(&ThnValue::from("events"));
        let event_count = if is_table(&events) {
            count_tables(&events)
        } else {
            0
        };
        let duration = to_u32(globals.get(&ThnValue::from("duration")).number() * 1000.0);

        let mut parser = Parser {
            player,
            entities: IndexMap::new(),
        };
        if entity_count != 0 {
            for (key, value) in entries(&entities) {
                parser.read_entity(&key, &value);
            }
        }
        if event_count != 0 {
            for (key, value) in entries(&events) {
                parser.read_event(&key, &value);
            }
        }
        Some(duration)
    }
}

fn value_of(table: &ThnValue, name: &str) -> ThnValue {
    match table.table() {
        Some(found) => found.get(&ThnValue::from(name)),
        None => ThnValue::default(),
    }
}

fn value_at(table: &ThnValue, index: u32) -> ThnValue {
    match table.table() {
        Some(found) => found.get(&ThnValue::from(index as f64)),
        None => ThnValue::default(),
    }
}

fn is_table(value: &ThnValue) -> bool {
    value.kind() == ThnKind::Table
}

fn is_string(value: &ThnValue) -> bool {
    matches!(value.kind(), ThnKind::String | ThnKind::Number)
}

fn to_text(value: &ThnValue) -> Option<String> {
    if value.kind() == ThnKind::Number {
        Some(Numbers::format_g_with(value.number(), 16, 2))
    } else {
        value.string().map(str::to_string)
    }
}

fn to_i32(number: f64) -> i32 {
    Numbers::truncate_to_int(number)
}

fn to_u32(number: f64) -> u32 {
    Numbers::truncate_to_int(number) as u32
}

fn entries(table: &ThnValue) -> Vec<(ThnValue, ThnValue)> {
    match table.table() {
        Some(found) => found.entries(),
        None => Vec::new(),
    }
}

fn count_tables(table: &ThnValue) -> i32 {
    let mut count = 0;
    for (_, value) in entries(table) {
        count += if is_table(&value) { 1 } else { 0 };
    }
    count
}

fn find(table: &ThnValue, name: &str) -> Option<f64> {
    let entry = value_of(table, name);
    if entry.is_nil() {
        None
    } else {
        Some(entry.number())
    }
}

fn to_f32(number: f64) -> f32 {
    number as f32
}

fn is_true(number: f64) -> bool {
    number != 0.0
}

fn to_axis(number: f64) -> Axis {
    Axis(to_u32(number) as i32)
}

fn to_target_type(number: f64) -> ThornTargetType {
    ThornTargetType(to_u32(number))
}

fn read<T>(table: &ThnValue, name: &str, value: &mut T, convert: impl Fn(f64) -> T) -> bool {
    match find(table, name) {
        Some(number) => {
            *value = convert(number);
            true
        }
        None => false,
    }
}

fn read_cell<T: Copy>(
    table: &ThnValue,
    name: &str,
    value: &Cell<T>,
    convert: impl Fn(f64) -> T,
) -> bool {
    let mut current = value.get();
    let found = read(table, name, &mut current, convert);
    value.set(current);
    found
}

fn read_property<T, TProperty: PropertyIndex>(
    table: &ThnValue,
    name: &str,
    value: &mut T,
    convert: impl Fn(f64) -> T,
    given: &mut PropertySet<TProperty>,
    property: TProperty,
) {
    if read(table, name, value, convert) {
        given.add(property);
    }
}

fn get_vector(table: &ThnValue) -> Vector {
    for component in 1..=3 {
        if value_at(table, component).is_nil() {
            return Vector::default();
        }
    }
    Vector::new(
        value_at(table, 1).number() as f32,
        value_at(table, 2).number() as f32,
        value_at(table, 3).number() as f32,
    )
}

fn get_quaternion(table: &ThnValue) -> Quaternion {
    for component in 1..=4 {
        if value_at(table, component).is_nil() {
            return Quaternion::default();
        }
    }
    Quaternion::new(
        value_at(table, 1).number() as f32,
        value_at(table, 2).number() as f32,
        value_at(table, 3).number() as f32,
        value_at(table, 4).number() as f32,
    )
}

fn get_color(table: &ThnValue) -> LightRgb {
    let channels = get_vector(table);
    LightRgb {
        r: FloatConversion::double_to_int(channels.x as f64),
        g: FloatConversion::double_to_int(channels.y as f64),
        b: FloatConversion::double_to_int(channels.z as f64),
    }
}

fn get_orientation(orientation: &mut Matrix3, table: &ThnValue) {
    let mut row = value_at(table, 1);
    if !row.is_nil() {
        orientation.set_i(get_vector(&row));
    }
    row = value_at(table, 2);
    if !row.is_nil() {
        orientation.set_j(get_vector(&row));
    }
    row = value_at(table, 3);
    if !row.is_nil() {
        orientation.set_k(get_vector(&row));
    }
}

fn get_string(table: &ThnValue, name: &str) -> Option<String> {
    let entry = value_of(table, name);
    if entry.is_nil() {
        None
    } else {
        to_text(&entry)
    }
}

fn read_fog_properties(
    table: &ThnValue,
    properties: &mut ThornFogProperties,
) -> PropertySet<FogPropertyIndex> {
    let mut given = PropertySet::new();
    read_property(
        table,
        "fogon",
        &mut properties.fog_on,
        is_true,
        &mut given,
        FogPropertyIndex::IsOn,
    );
    read_property(
        table,
        "fogtable",
        &mut properties.fog_table,
        is_true,
        &mut given,
        FogPropertyIndex::Table,
    );
    let value = value_of(table, "fogcolor");
    if !value.is_nil() {
        properties.fog_color = get_color(&value);
        given.add(FogPropertyIndex::Color);
    }
    read_property(
        table,
        "fogmode",
        &mut properties.fog_mode,
        |number| FogMode(to_u32(number)),
        &mut given,
        FogPropertyIndex::Mode,
    );
    read_property(
        table,
        "fogstart",
        &mut properties.fog_start,
        to_f32,
        &mut given,
        FogPropertyIndex::Start,
    );
    read_property(
        table,
        "fogend",
        &mut properties.fog_end,
        to_f32,
        &mut given,
        FogPropertyIndex::End,
    );
    read_property(
        table,
        "fogdensity",
        &mut properties.fog_density,
        to_f32,
        &mut given,
        FogPropertyIndex::Density,
    );
    given
}

fn read_light_color(
    table: &ThnValue,
    name: &str,
    color: &mut D3DColorValue,
    given: &mut PropertySet<LightPropertyIndex>,
    property: LightPropertyIndex,
) {
    let value = value_of(table, name);
    if !value.is_nil() {
        let channels = get_vector(&value);
        *color = D3DColorValue {
            r: channels.x,
            g: channels.y,
            b: channels.z,
            a: 1.0,
        };
        given.add(property);
    }
}

fn read_light_properties(
    table: &ThnValue,
    properties: &mut ThornLightProperties,
) -> PropertySet<LightPropertyIndex> {
    let mut given = PropertySet::new();

    read_property(
        table,
        "on",
        &mut properties.is_on,
        is_true,
        &mut given,
        LightPropertyIndex::IsOn,
    );
    read_property(
        table,
        "infinite",
        &mut properties.infinite,
        is_true,
        &mut given,
        LightPropertyIndex::Infinite,
    );

    let mut value = value_of(table, "color");
    if !value.is_nil() {
        properties.color = get_color(&value);
        given.add(LightPropertyIndex::Color);
    }

    read_light_color(
        table,
        "diffuse",
        &mut properties.d3d_light.diffuse,
        &mut given,
        LightPropertyIndex::Diffuse,
    );
    read_light_color(
        table,
        "specular",
        &mut properties.d3d_light.specular,
        &mut given,
        LightPropertyIndex::Specular,
    );
    read_light_color(
        table,
        "ambient",
        &mut properties.d3d_light.ambient,
        &mut given,
        LightPropertyIndex::Ambient,
    );

    value = value_of(table, "direction");
    if !value.is_nil() {
        properties.direction = get_vector(&value);
        given.add(LightPropertyIndex::Direction);
    }

    value = value_of(table, "atten");
    if !value.is_nil() {
        let attenuation = get_vector(&value);
        properties.d3d_light.constant_attenuation = attenuation.x;
        properties.d3d_light.linear_attenuation = attenuation.y;
        properties.d3d_light.quadratic_attenuation = attenuation.z;
        given.add(LightPropertyIndex::Attenuation);
    }

    read_property(
        table,
        "type",
        &mut properties.d3d_light.r#type,
        |number| LightType(to_i32(number)),
        &mut given,
        LightPropertyIndex::Type,
    );
    if read(table, "range", &mut properties.range, to_f32) {
        properties.d3d_light.range = properties.range;
        given.add(LightPropertyIndex::Range);
    }
    if read(table, "cutoff", &mut properties.cutoff, to_f32) {
        properties.d3d_light.phi = properties.cutoff * MathConstants::DEGREES_TO_RADIANS;
        given.add(LightPropertyIndex::Cutoff);
    }
    if read(table, "theta", &mut properties.d3d_light.theta, to_f32) {
        properties.d3d_light.theta *= MathConstants::DEGREES_TO_RADIANS;
        given.add(LightPropertyIndex::Theta);
    }
    given
}

fn convert_light_properties(light: &ThornLightPropertyAnimationEvent) {
    let mut target = light.target_properties.get();
    let mut animated = light.animated_properties.get();

    if animated.contains(LightPropertyIndex::Color) {
        target.d3d_light.diffuse.r = target.color.r as f32 * (1.0 / 255.0);
        target.d3d_light.diffuse.g = target.color.g as f32 * (1.0 / 255.0);
        target.d3d_light.diffuse.b = target.color.b as f32 * (1.0 / 255.0);
        target.d3d_light.diffuse.a = 1.0;
        animated.add(LightPropertyIndex::Diffuse);
    }

    if animated.contains(LightPropertyIndex::Infinite) {
        target.d3d_light.r#type = if target.infinite {
            LightType::Directional
        } else {
            LightType::Spot
        };
        animated.remove(LightPropertyIndex::Infinite);
        animated.add(LightPropertyIndex::Type);
    }

    if animated.contains(LightPropertyIndex::Cutoff) && target.d3d_light.phi < 0.0 {
        target.d3d_light.r#type = LightType::Point;
        target.d3d_light.phi = 0.0;
        target.d3d_light.theta = 0.0;
        animated.add(LightPropertyIndex::Type);
    }

    light.target_properties.set(target);
    light.animated_properties.set(animated);
}

fn read_reverb_properties(
    table: &ThnValue,
    properties: &mut ThornReverbProperties,
) -> PropertySet<ReverbPropertyIndex> {
    let mut given = PropertySet::new();
    read_property(
        table,
        "env",
        &mut properties.environment,
        |number| EaxEnvironment(to_u32(number)),
        &mut given,
        ReverbPropertyIndex::Environment,
    );
    read_property(
        table,
        "vol",
        &mut properties.volume,
        to_f32,
        &mut given,
        ReverbPropertyIndex::Volume,
    );
    read_property(
        table,
        "decay",
        &mut properties.decay,
        to_f32,
        &mut given,
        ReverbPropertyIndex::Decay,
    );
    read_property(
        table,
        "damping",
        &mut properties.damping,
        to_f32,
        &mut given,
        ReverbPropertyIndex::Damping,
    );
    given
}

fn read_audio_properties(
    table: &ThnValue,
    properties: &mut ThornAudioProperties,
) -> PropertySet<AudioPropertyIndex> {
    let mut given = PropertySet::new();
    read_property(
        table,
        "attenuation",
        &mut properties.attenuation,
        to_f32,
        &mut given,
        AudioPropertyIndex::Attenuation,
    );
    read_property(
        table,
        "pan",
        &mut properties.pan,
        to_f32,
        &mut given,
        AudioPropertyIndex::Pan,
    );
    read_property(
        table,
        "dmin",
        &mut properties.minimum_distance,
        to_f32,
        &mut given,
        AudioPropertyIndex::MinimumDistance,
    );
    read_property(
        table,
        "dmax",
        &mut properties.maximum_distance,
        to_f32,
        &mut given,
        AudioPropertyIndex::MaximumDistance,
    );
    read_property(
        table,
        "ain",
        &mut properties.inside_cone_angle,
        to_u32,
        &mut given,
        AudioPropertyIndex::InsideConeAngle,
    );
    read_property(
        table,
        "aout",
        &mut properties.outside_cone_angle,
        to_u32,
        &mut given,
        AudioPropertyIndex::OutsideConeAngle,
    );
    read_property(
        table,
        "atout",
        &mut properties.outside_cone_attenuation,
        to_f32,
        &mut given,
        AudioPropertyIndex::OutsideConeAttenuation,
    );
    read_property(
        table,
        "rmix",
        &mut properties.reverb_mix,
        to_f32,
        &mut given,
        AudioPropertyIndex::ReverbMix,
    );
    given
}

fn read_parameter_curve(script_event: &dyn ThornEvent, table: &ThnValue) {
    let clsid = value_of(table, "CLSID");
    let points = value_of(table, "points");
    if clsid.is_nil() || points.is_nil() {
        return;
    }

    let Some(name) = to_text(&clsid) else {
        return;
    };

    let Some(curve) = ThornCurveTypes::create(Some(&name)) else {
        Log::warning(&format!("THORN: Unable to create param curve {name}."));
        return;
    };

    *script_event.base().parameter_curve.borrow_mut() = Some(curve.clone());
    let mut point_index: u32 = 1;
    let mut point = value_at(&points, point_index);
    while !point.is_nil() {
        let time = value_at(&point, 1);
        let value = value_at(&point, 2);
        let in_tangent = value_at(&point, 3).number() as f32;
        let out_tangent = value_at(&point, 4).number() as f32;
        if !time.is_nil() {
            curve.add_key(
                time.number() as f32,
                value.number() as f32,
                in_tangent,
                out_tangent,
            );
        }
        point_index += 1;
        point = value_at(&points, point_index);
    }
}

fn read_ik_properties(ik_event: &ThornIKEvent, table: &ThnValue) {
    let mut value = value_of(table, "end_effector");
    if !value.is_nil() {
        *ik_event.end_effector.borrow_mut() = to_text(&value);
    }
    value = value_of(table, "target_part");
    if !value.is_nil() {
        *ik_event.target_part.borrow_mut() = to_text(&value);
    }
    read_cell(table, "target_type", &ik_event.target_type, to_target_type);
    read_cell(table, "count_to_root", &ik_event.count_to_root, to_u32);
    read_cell(table, "damping", &ik_event.damping_factor, to_f32);
    read_cell(table, "up", &ik_event.up_axis, to_axis);
    read_cell(table, "front", &ik_event.front_axis, to_axis);
    read_cell(table, "point_at", &ik_event.point_at, is_true);
    read_cell(table, "move_to", &ik_event.move_to, is_true);
    read_cell(
        table,
        "transition_duration",
        &ik_event.transition_duration,
        to_f32,
    );
}

fn event_type_name(r#type: u32) -> &'static str {
    if (r#type as usize) < EVENT_TYPE_NAMES.len() {
        EVENT_TYPE_NAMES[r#type as usize]
    } else {
        "<out of range>"
    }
}

struct Parser<'a> {
    player: &'a ThornPlayer,
    entities: IndexMap<String, ThornEntityRef>,
}

impl Parser<'_> {
    fn read_entity(&mut self, key: &ThnValue, table: &ThnValue) {
        let mut value = value_of(table, "type");
        if !is_table(table) || value.is_nil() {
            return;
        }

        let r#type = ThornEntityType(to_i32(value.number()));
        let entity: ThornEntityRef = match r#type {
            ThornEntityType::ParticleSystem => Rc::new(ThornParticleSystemEntity::new()),
            ThornEntityType::Compound | ThornEntityType::Deformable => {
                Rc::new(ThornCompoundEntity::new())
            }
            ThornEntityType::Marker | ThornEntityType::Hardpoint => Rc::new(ThornEntityBase::new()),
            ThornEntityType::Sound => Rc::new(ThornSoundEntity::new()),
            ThornEntityType::Camera | ThornEntityType::Monitor => Rc::new(ThornCameraEntity::new()),
            ThornEntityType::Light => Rc::new(ThornLightEntity::new()),
            ThornEntityType::Scene | ThornEntityType::SubScene => Rc::new(ThornSceneEntity::new()),
            ThornEntityType::MotionPath => Rc::new(ThornMotionPathEntity::new()),
            _ => return,
        };
        let base = entity.base();

        let flags = to_u32(value_of(table, "flags").number());
        base.entity_type.set(r#type);
        base.is_reference.set((flags & REFERENCE_ENTITY_FLAG) != 0);
        base.lit_ambient.set((flags & LIT_AMBIENT_ENTITY_FLAG) != 0);
        base.lit_dynamic.set((flags & LIT_DYNAMIC_ENTITY_FLAG) != 0);
        base.is_3d_sound
            .set((flags & SPATIAL_SOUND_ENTITY_FLAG) != 0);

        value = value_of(table, "entity_name");
        *base.label.borrow_mut() = to_text(if is_string(&value) { &value } else { key });

        value = value_of(table, "template_name");
        if let Some(name) = to_text(&value) {
            *base.template_name.borrow_mut() =
                Some(if name == "NULL" { String::new() } else { name });
        }

        read_cell(table, "lt_grp", &base.light_group, |number| {
            to_i32(number) as u8
        });
        read_cell(table, "srt_grp", &base.sort_group, |number| {
            to_i32(number) as i8
        });
        let mut user_flags: u8 = 0;
        read(table, "usr_flg", &mut user_flags, |number| {
            to_i32(number) as u8
        });
        base.is_star_sphere.set((user_flags & 1) != 0);
        base.is_backdrop.set((user_flags & 2) != 0);

        let read_properties = !base.is_reference.get();
        if let Some(particle_system) = entity.downcast_ref::<ThornParticleSystemEntity>() {
            if base.template_name.borrow().is_none() {
                let label = base.label.borrow().clone();
                *base.template_name.borrow_mut() = label;
            }
            if read_properties {
                read_cell(
                    &value_of(table, "psysprops"),
                    "sparam",
                    &particle_system.parameter,
                    to_f32,
                );
            }
        } else if let Some(compound) = entity.downcast_ref::<ThornCompoundEntity>() {
            if base.template_name.borrow().is_none() {
                let label = base.label.borrow().clone();
                *base.template_name.borrow_mut() = label;
            }
            if read_properties {
                read_cell(
                    &value_of(table, "compoundprops"),
                    "floor_height",
                    &compound.floor_height,
                    to_f32,
                );
            }
        } else if let Some(sound) = entity.downcast_ref::<ThornSoundEntity>() {
            value = value_of(table, "audioprops");
            if base.template_name.borrow().is_none() && is_table(&value) {
                let name = get_string(&value, "archetype");
                *base.template_name.borrow_mut() = name;
            }
            if read_properties {
                let mut properties = sound.properties.get();
                read_audio_properties(&value, &mut properties);
                sound.properties.set(properties);
            }
        } else if let Some(camera) = entity.downcast_ref::<ThornCameraEntity>() {
            if read_properties && r#type == ThornEntityType::Camera {
                value = value_of(table, "cameraprops");
                let mut properties = camera.properties.get();
                read(&value, "fovh", &mut properties.horizontal_fov, to_f32);
                read(&value, "hvaspect", &mut properties.aspect_ratio, to_f32);
                read(&value, "nearplane", &mut properties.near_plane, to_f32);
                read(&value, "farplane", &mut properties.far_plane, to_f32);
                camera.properties.set(properties);
            }
        } else if let Some(light) = entity.downcast_ref::<ThornLightEntity>() {
            if read_properties {
                value = value_of(table, "lightprops");
                if is_table(&value) {
                    let mut properties = light.properties.get();
                    if !read_light_properties(&value, &mut properties)
                        .contains(LightPropertyIndex::Type)
                    {
                        let mut d3d_light = properties.d3d_light;
                        ThornUtilities::compute_d3d_light(&properties, &mut d3d_light);
                        properties.d3d_light = d3d_light;
                    }
                    light.properties.set(properties);
                }
            }
        } else if let Some(scene) = entity.downcast_ref::<ThornSceneEntity>() {
            if read_properties && r#type == ThornEntityType::Scene {
                value = value_of(table, "ambient");
                let mut properties = scene.properties.get();
                if !value.is_nil() {
                    properties.ambient = get_color(&value);
                }
                read(table, "up", &mut properties.up_axis, to_axis);
                read(table, "front", &mut properties.front_axis, to_axis);
                read_fog_properties(table, &mut properties.fog);
                scene.properties.set(properties);
            }
        } else if let Some(motion_path) = entity.downcast_ref::<ThornMotionPathEntity>()
            && read_properties
        {
            value = value_of(table, "pathprops");
            if is_table(&value) {
                let mut properties = motion_path.properties.borrow().clone();
                read_path_properties(&value, &mut properties);
                *motion_path.properties.borrow_mut() = properties;
            }
        }

        value = value_of(table, "spatialprops");
        if !value.is_nil() {
            let position = value_of(&value, "pos");
            if !position.is_nil() {
                base.position.set(get_vector(&position));
            }
            let orientation = value_of(&value, "orient");
            if !orientation.is_nil() {
                let mut entity_orientation = base.orientation.get();
                get_orientation(&mut entity_orientation, &orientation);
                base.orientation.set(entity_orientation);
            }
        }

        self.player.add_entity(entity.clone());
        if let Some(label) = base.label.borrow().clone() {
            self.entities.insert(label, entity.clone());
        }
        for (name, text) in entries(&value_of(table, "userprops")) {
            if !text.is_nil()
                && !name.is_nil()
                && is_string(&text)
                && let Some(key) = to_text(&name)
                && let Some(user_string) = to_text(&text)
            {
                base.set_user_string(key, user_string);
            }
        }
    }

    fn read_event(&mut self, _key: &ThnValue, table: &ThnValue) {
        if !is_table(table) {
            return;
        }

        let mut r#type = ThornEventType(to_u32(value_at(table, 2).number()) as i32);
        let entities = value_at(table, 3);
        if r#type == ThornEventType::Undefined || !is_table(&entities) {
            return;
        }

        let (entity, _) = self.find_named_entity(&entities, 1);
        let (target_entity, named) = self.find_named_entity(&entities, 2);
        if target_entity.is_none() && named {
            Log::warning(&format!(
                "THORN: Failed to create event of type {}({}).  Secondary entity not found.",
                r#type.0 as u32,
                event_type_name(r#type.0 as u32)
            ));
        }
        let Some(entity) = entity else {
            return;
        };

        if r#type == ThornEventType::StartPathAnimation {
            if let Some(target_entity) = &target_entity {
                let target_type = target_entity.base().entity_type.get();
                if target_type > ThornEntityType::Invalid
                    && target_type <= ThornEntityType::Hardpoint
                {
                    r#type = ThornEventType::AttachEntity;
                }
            }
        } else if r#type == OLD_EVENT_START {
            r#type = if entity.base().entity_type.get() == ThornEntityType::Sound {
                ThornEventType::StartSound
            } else {
                ThornEventType::StartMotion
            };
        }

        let Some(script_event) = create(r#type, entity.clone(), target_entity) else {
            return;
        };
        let event_base = script_event.base();
        event_base
            .event_time
            .set(to_u32(value_at(table, 1).number() * 1000.0));

        let mut flags: u32 = 0;
        let properties = value_at(table, 4);
        if is_table(&properties) {
            let mut value = value_of(&properties, "duration");
            if value.is_nil() {
                flags = USE_SCRIPT_DURATION_FLAG;
            } else {
                event_base.duration.set(to_i32(value.number() * 1000.0));
            }

            read(&properties, "flags", &mut flags, to_u32);
            event_base
                .use_script_duration
                .set((flags & USE_SCRIPT_DURATION_FLAG) != 0);
            read_cell(&properties, "event_flags", &event_base.event_flags, to_u32);

            value = value_of(&properties, "param_curve");
            if is_table(&value) {
                read_parameter_curve(&*script_event, &value);
            }

            read_cell(
                &properties,
                "pcurve_period",
                &event_base.parameter_curve_period,
                to_i32,
            );
        }

        if r#type == ThornEventType::StartSound && (flags & SPATIAL_SOUND_FLAG) != 0 {
            entity.base().is_3d_sound.set(true);
            entity.base().lit_ambient.set(true);
        }

        if r#type == ThornEventType::StartIK && event_base.event_time.get() == 0 {
            event_base.event_time.set(1);
        }

        read_event_properties(&script_event, &properties, Some(&entity), flags);
        self.player.add_event(script_event.clone());
    }

    fn find_named_entity(&self, entities: &ThnValue, index: u32) -> (Option<ThornEntityRef>, bool) {
        let name = value_at(entities, index);
        let named = !name.is_nil();
        if named && let Some(text) = to_text(&name) {
            return (self.entities.get(&text).cloned(), named);
        }
        (None, named)
    }
}

fn read_path_properties(properties: &ThnValue, path_properties: &mut MotionPathProperties) {
    let r#type = value_of(properties, "path_type");
    if !r#type.is_nil() {
        path_properties.path_type = to_text(&r#type);
        let path = ThornPathTypes::create(path_properties.path_type.as_deref());
        path_properties.path = path.clone().map(|path| path as Rc<dyn crate::IMotionPath>);
        if let Some(path) = path
            && let Some(path_data) = get_string(properties, "path_data")
        {
            path.set_from_string(Some(&path_data));
        }
    } else {
        path_properties.path_type = Some(ThornPathTypes::SPLINE_PATH_NAME.to_string());
        if let Some(path) = ThornPathTypes::create(Some(ThornPathTypes::SPLINE_PATH_NAME)) {
            path_properties.path = Some(path.clone());
            let points = value_of(properties, "control_pts");
            if !points.is_nil() {
                let mut control_points: Vec<Vector> = Vec::new();
                let mut point_index: u32 = 1;
                while !value_at(&points, point_index).is_nil() {
                    control_points.push(get_vector(&value_at(&points, point_index)));
                    point_index += 1;
                }
                path.set_control_points(&control_points);
            }
        }
    }
}

fn read_event_properties(
    event_data: &ThornEventRef,
    properties: &ThnValue,
    entity: Option<&ThornEntityRef>,
    flags: u32,
) {
    let has_properties = is_table(properties);
    if let Some(ik_event) = event_data.downcast_ref::<ThornIKEvent>() {
        if has_properties {
            read_ik_properties(ik_event, properties);
        }
    } else if let Some(motion) = event_data.downcast_ref::<ThornMotionEvent>() {
        if has_properties {
            let mut value = value_of(properties, "animation");
            *motion.script_name.borrow_mut() = if is_string(&value) {
                to_text(&value)
            } else {
                None
            };

            value = value_of(properties, "locked_bone");
            *motion.locked_bone.borrow_mut() = if is_string(&value) {
                to_text(&value)
            } else {
                None
            };

            read_cell(properties, "start_time", &motion.start_time, to_f32);
            read_cell(
                properties,
                "trans_time",
                &motion.transition_duration,
                to_f32,
            );
            read_cell(properties, "time_scale", &motion.time_scale, to_f32);
            read_cell(properties, "weight", &motion.weight, to_f32);

            value = value_of(properties, "loop");
            motion
                .r#loop
                .set((flags & LOOP_MOTION_FLAG) != 0 || (!value.is_nil() && value.number() > 0.0));

            if let Some(entity) = entity
                && entity.base().entity_type.get() == ThornEntityType::Compound
            {
                read_cell(properties, "trans_scale", &motion.translation_scale, to_f32);
            } else {
                read_cell(properties, "heading", &motion.heading, to_f32);
            }
        }
    } else if let Some(sound) = event_data.downcast_ref::<ThornSoundEvent>() {
        sound.r#loop.set((flags & LOOP_SOUND_FLAG) != 0);
        sound.start_time.set(0);
        read_cell(properties, "start_time", &sound.start_time, to_u32);
    } else if let Some(path) = event_data.downcast_ref::<ThornPathAnimationEvent>() {
        if has_properties {
            path.update_position
                .set((flags & UPDATE_POSITION_FLAG) != 0);
            path.update_orientation
                .set((flags & UPDATE_ORIENTATION_FLAG) != 0);
            path.look_at_entity.set((flags & LOOK_AT_ENTITY_FLAG) != 0);
            read_cell(properties, "start_percent", &path.start_percent, to_f32);
            read_cell(properties, "percent1", &path.start_percent, to_f32);
            read_cell(properties, "stop_percent", &path.stop_percent, to_f32);
            read_cell(properties, "percent2", &path.stop_percent, to_f32);
            read_cell(properties, "up", &path.up_axis, to_axis);
            read_cell(properties, "front", &path.front_axis, to_axis);

            let value = value_of(properties, "offset");
            if !value.is_nil() {
                path.offset.set(get_vector(&value));
            }
        }
    } else if let Some(attach) = event_data.downcast_ref::<ThornAttachEntityEvent>() {
        if has_properties {
            attach
                .update_position
                .set((flags & UPDATE_POSITION_FLAG) != 0);
            attach
                .update_orientation
                .set((flags & UPDATE_ORIENTATION_FLAG) != 0);
            attach
                .look_at_entity
                .set((flags & LOOK_AT_ENTITY_FLAG) != 0);
            attach
                .entity_relative
                .set((flags & ENTITY_RELATIVE_FLAG) != 0);
            attach.parent_child.set((flags & PARENT_CHILD_FLAG) != 0);
            attach
                .orientation_relative
                .set((flags & ORIENTATION_RELATIVE_FLAG) != 0);

            let mut value = value_of(properties, "offset");
            if !value.is_nil() {
                attach.offset.set(get_vector(&value));
            }
            value = value_of(properties, "target_part");
            if !value.is_nil() {
                *attach.target_part.borrow_mut() = to_text(&value);
            }
            read_cell(
                properties,
                "target_type",
                &attach.target_type,
                to_target_type,
            );
            read_cell(properties, "up", &attach.up_axis, to_axis);
            read_cell(properties, "front", &attach.front_axis, to_axis);
        }
    } else if let Some(connect) = event_data.downcast_ref::<ThornConnectHardpointsEvent>() {
        if has_properties {
            let mut value = value_of(properties, "hardpoint");
            if !value.is_nil() {
                *connect.hardpoint.borrow_mut() = to_text(&value);
            }
            value = value_of(properties, "parent_hardpoint");
            if !value.is_nil() {
                *connect.parent_hardpoint.borrow_mut() = to_text(&value);
            }
        }
    } else if let Some(light) = event_data.downcast_ref::<ThornLightPropertyAnimationEvent>() {
        let value = value_of(properties, "lightprops");
        if is_table(&value) {
            let mut target = light.target_properties.get();
            light
                .animated_properties
                .set(read_light_properties(&value, &mut target));
            light.target_properties.set(target);
            convert_light_properties(light);
        }
    } else if let Some(camera) = event_data.downcast_ref::<ThornCameraPropertyAnimationEvent>() {
        let camera_properties = value_of(properties, "cameraprops");
        if is_table(&camera_properties) {
            let mut target = camera.target_properties.get();
            let mut animated = camera.animated_properties.get();
            if read(
                &camera_properties,
                "fovh",
                &mut target.horizontal_fov,
                to_f32,
            ) {
                animated.add(CameraPropertyIndex::HorizontalFov);
            }
            if read(&camera_properties, "aspect", &mut target.near_plane, to_f32) {
                animated.add(CameraPropertyIndex::Near);
            }
            if read(&camera_properties, "near", &mut target.far_plane, to_f32) {
                animated.add(CameraPropertyIndex::Far);
            }
            if read(&camera_properties, "far", &mut target.aspect_ratio, to_f32) {
                animated.add(CameraPropertyIndex::Aspect);
            }
            camera.target_properties.set(target);
            camera.animated_properties.set(animated);
        }
    } else if let Some(spatial) = event_data.downcast_ref::<ThornSpatialPropertyAnimationEvent>() {
        spatial
            .quaternion_orientation
            .set((flags & QUATERNION_ORIENTATION_FLAG) != 0);
        let spatial_properties = value_of(properties, "spatialprops");
        if !spatial_properties.is_nil() {
            let mut animated = spatial.animated_properties.get();
            let mut target = spatial.target_properties.get();
            let mut value = value_of(&spatial_properties, "axisrot");
            if is_table(&value) {
                animated.add(SpatialPropertyIndex::AxisRotation);
                spatial
                    .axis_rotation_angle
                    .set(value_at(&value, 1).number() as f32);
                spatial
                    .axis_rotation_axis
                    .set(Axis(to_i32(value_at(&value, 2).number())));
            }

            value = value_of(&spatial_properties, "pos");
            if !value.is_nil() {
                animated.add(SpatialPropertyIndex::Position);
                target.transform.translation = get_vector(&value);
            }

            value = value_of(&spatial_properties, "q_orient");
            if !value.is_nil() {
                animated.add(SpatialPropertyIndex::Orientation);
                target.orientation = get_quaternion(&value);
                spatial.quaternion_orientation.set(true);
            } else {
                value = value_of(&spatial_properties, "orient");
                if !value.is_nil() {
                    animated.add(SpatialPropertyIndex::Orientation);
                    get_orientation(&mut target.transform.orientation, &value);
                }
            }
            spatial.animated_properties.set(animated);
            spatial.target_properties.set(target);
        }

        if let Some(target_part) = get_string(properties, "target_part") {
            *spatial.target_part.borrow_mut() = Some(target_part);
        }
        read_cell(
            properties,
            "target_type",
            &spatial.target_type,
            to_target_type,
        );
        if !spatial.quaternion_orientation.get() {
            let mut target = spatial.target_properties.get();
            target.orientation = Quaternion::from_matrix(target.transform.orientation);
            spatial.target_properties.set(target);
        }
    } else if let Some(sub_scene) = event_data.downcast_ref::<ThornSubSceneEvent>() {
        sub_scene.start_time.set(0.0);
        read_cell(properties, "start_time", &sub_scene.start_time, to_f32);
    } else if let Some(particle_system) =
        event_data.downcast_ref::<ThornParticleSystemPropertyAnimationEvent>()
    {
        if read_cell(
            &value_of(properties, "psysprops"),
            "sparam",
            &particle_system.target_parameter,
            to_f32,
        ) {
            particle_system.animates_parameter.set(true);
        }
    } else if let Some(audio) = event_data.downcast_ref::<ThornAudioPropertyAnimationEvent>() {
        let mut target = audio.target_properties.get();
        audio.animated_properties.set(read_audio_properties(
            &value_of(properties, "audioprops"),
            &mut target,
        ));
        audio.target_properties.set(target);
    } else if let Some(fog) = event_data.downcast_ref::<ThornFogPropertyAnimationEvent>() {
        let value = value_of(properties, "fogprops");
        if is_table(&value) {
            let mut target = fog.target_properties.get();
            fog.animated_properties
                .set(read_fog_properties(&value, &mut target));
            fog.target_properties.set(target);
        }
    } else if let Some(reverb) = event_data.downcast_ref::<ThornReverbPropertyAnimationEvent>() {
        let value = value_of(properties, "reverbprops");
        if is_table(&value) {
            let mut target = reverb.target_properties.get();
            reverb
                .animated_properties
                .set(read_reverb_properties(&value, &mut target));
            reverb.target_properties.set(target);
        }
    } else if let Some(floor_height) = event_data.downcast_ref::<ThornFloorHeightAnimationEvent>() {
        read_cell(
            properties,
            "floor_height",
            &floor_height.floor_height,
            to_f32,
        );
        if let Some(target_part) = get_string(properties, "target_part") {
            *floor_height.target_part.borrow_mut() = Some(target_part);
        }
        read_cell(
            properties,
            "target_type",
            &floor_height.target_type,
            to_target_type,
        );
    }
}
