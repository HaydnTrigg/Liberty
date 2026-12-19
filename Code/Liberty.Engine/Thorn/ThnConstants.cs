using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal static class ThnConstants
{
    public static readonly IReadOnlyDictionary<string, double> Values = Build();

    private static Dictionary<string, double> Build()
    {
        Dictionary<string, double> values = [];
        string[] entityTypes =
        [
            "UNKNOWN_ENTITY", "COMPOUND", "DEFORMABLE", "CAMERA", "MONITOR", "LIGHT", "SOUND", "MARKER", "HARDPOINT",
            "SCENE", "SUB_SCENE", "MOTION_PATH", "DELETED", "PSYS",
        ];
        string[] eventTypes =
        [
            "UNDEFINED_EVENT", "USER_EVENT", "SET_CAMERA", "START_SOUND", "START_LIGHT_PROP_ANIM",
            "START_CAMERA_PROP_ANIM", "START_PATH_ANIMATION", "START_SPATIAL_PROP_ANIM", "ATTACH_ENTITY",
            "CONNECT_HARDPOINTS", "START_MOTION", "START_IK", "START_SUB_SCENE", "START_PSYS", "START_PSYS_PROP_ANIM",
            "START_AUDIO_PROP_ANIM", "START_FOG_PROP_ANIM", "START_REVERB_PROP_ANIM", "START_FLR_HEIGHT_ANIM", "SUBTITLE",
        ];
        string[] axes = ["X_AXIS", "Y_AXIS", "Z_AXIS", "NEG_X_AXIS", "NEG_Y_AXIS", "NEG_Z_AXIS"];
        AddNumbered(values, entityTypes);
        AddNumbered(values, eventTypes);
        AddNumbered(values, axes);
        (string Name, double Value)[] constants =
        [
            ("REFERENCE", 0x01), ("HIDDEN", 0x10), ("FOG_PROPS_REMOVED", 0x20), ("SPATIAL", 0x02), ("STREAM", 0x04),
            ("LOOP", 0x08), ("LIT_AMBIENT", 0x02), ("LIT_DYNAMIC", 0x04), ("USE_SCRIPT_DURATION", 0x01),
            ("POSITION", 0x02), ("PATH_POSITION", 0x02), ("ORIENTATION", 0x04), ("LOOK_AT", 0x08),
            ("PARENT_CHILD", 0x40), ("ENTITY_RELATIVE", 0x20), ("ORIENTATION_RELATIVE", 0x80), ("ROOT", 0),
            ("PART", 2), ("HARDPOINT", 1), ("ADD_PATH", 6), ("LOOKAT_ENTITY", 8), ("STOP", 21), ("STOP_IK", 22),
            ("START", 23), ("PROPERTY_ANIM", 0),
            ("F_NONE", 0), ("F_EXP", 1), ("F_EXP2", 2), ("F_LINEAR", 3),
            ("L_POINT", 1), ("L_SPOT", 2), ("L_DIRECT", 3),
            ("Y", 1), ("N", 0),
        ];
        foreach ((string name, double value) in constants)
        {
            values[name] = value;
        }
        return values;
    }

    private static void AddNumbered(Dictionary<string, double> values, string[] names)
    {
        for (int index = 0; index < names.Length; index++)
        {
            values[names[index]] = index;
        }
    }
}
