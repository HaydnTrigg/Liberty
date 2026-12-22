use std::sync::LazyLock;

use indexmap::IndexMap;

pub(crate) struct ThnConstants;

static VALUES: LazyLock<IndexMap<&'static str, f64>> = LazyLock::new(build);

impl ThnConstants {
    pub(crate) fn values() -> &'static IndexMap<&'static str, f64> {
        &VALUES
    }
}

fn build() -> IndexMap<&'static str, f64> {
    let mut values = IndexMap::new();
    let entity_types = [
        "UNKNOWN_ENTITY",
        "COMPOUND",
        "DEFORMABLE",
        "CAMERA",
        "MONITOR",
        "LIGHT",
        "SOUND",
        "MARKER",
        "HARDPOINT",
        "SCENE",
        "SUB_SCENE",
        "MOTION_PATH",
        "DELETED",
        "PSYS",
    ];
    let event_types = [
        "UNDEFINED_EVENT",
        "USER_EVENT",
        "SET_CAMERA",
        "START_SOUND",
        "START_LIGHT_PROP_ANIM",
        "START_CAMERA_PROP_ANIM",
        "START_PATH_ANIMATION",
        "START_SPATIAL_PROP_ANIM",
        "ATTACH_ENTITY",
        "CONNECT_HARDPOINTS",
        "START_MOTION",
        "START_IK",
        "START_SUB_SCENE",
        "START_PSYS",
        "START_PSYS_PROP_ANIM",
        "START_AUDIO_PROP_ANIM",
        "START_FOG_PROP_ANIM",
        "START_REVERB_PROP_ANIM",
        "START_FLR_HEIGHT_ANIM",
        "SUBTITLE",
    ];
    let axes = [
        "X_AXIS",
        "Y_AXIS",
        "Z_AXIS",
        "NEG_X_AXIS",
        "NEG_Y_AXIS",
        "NEG_Z_AXIS",
    ];
    add_numbered(&mut values, &entity_types);
    add_numbered(&mut values, &event_types);
    add_numbered(&mut values, &axes);
    let constants: [(&'static str, f64); 34] = [
        ("REFERENCE", 0x01 as f64),
        ("HIDDEN", 0x10 as f64),
        ("FOG_PROPS_REMOVED", 0x20 as f64),
        ("SPATIAL", 0x02 as f64),
        ("STREAM", 0x04 as f64),
        ("LOOP", 0x08 as f64),
        ("LIT_AMBIENT", 0x02 as f64),
        ("LIT_DYNAMIC", 0x04 as f64),
        ("USE_SCRIPT_DURATION", 0x01 as f64),
        ("POSITION", 0x02 as f64),
        ("PATH_POSITION", 0x02 as f64),
        ("ORIENTATION", 0x04 as f64),
        ("LOOK_AT", 0x08 as f64),
        ("PARENT_CHILD", 0x40 as f64),
        ("ENTITY_RELATIVE", 0x20 as f64),
        ("ORIENTATION_RELATIVE", 0x80 as f64),
        ("ROOT", 0.0),
        ("PART", 2.0),
        ("HARDPOINT", 1.0),
        ("ADD_PATH", 6.0),
        ("LOOKAT_ENTITY", 8.0),
        ("STOP", 21.0),
        ("STOP_IK", 22.0),
        ("START", 23.0),
        ("PROPERTY_ANIM", 0.0),
        ("F_NONE", 0.0),
        ("F_EXP", 1.0),
        ("F_EXP2", 2.0),
        ("F_LINEAR", 3.0),
        ("L_POINT", 1.0),
        ("L_SPOT", 2.0),
        ("L_DIRECT", 3.0),
        ("Y", 1.0),
        ("N", 0.0),
    ];
    for (name, value) in constants {
        values.insert(name, value);
    }
    values
}

fn add_numbered(values: &mut IndexMap<&'static str, f64>, names: &[&'static str]) {
    for (index, name) in names.iter().enumerate() {
        values.insert(*name, index as i32 as f64);
    }
}
