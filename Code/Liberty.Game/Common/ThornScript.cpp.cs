
namespace Liberty.Game.Common;
using static Liberty.Game.Common.ThornScript_cpp;

public static partial class Globals
{
    public static global::Liberty.Engine.Thorn.ThornPlayer? ThornScriptLoad(string? file_name)
    {
        if (file_name == null || CRuntime.CharAt(file_name, 0) == '\0')
        {
            COMMON_WARNING("Common/ThornScript.cpp", 26, "%s", "Skipping null script filename...\n");
            return null;
        }

        global::Liberty.Engine.Thorn.ThornPlayer engine = new();

        global::Liberty.Files.FileSystems.FileSystem? file_system = null;
        DAEngine_create_filesystem(file_name, ref file_system, "DOS");
        if (file_system == null)
        {
            COMMON_ERROR("Common/ThornScript.cpp", 41, "Cannot load script file %s\n", file_name);
            return null;
        }
        engine.ReadScriptFile(file_system);
        DAEngine_release_filesystem(ref file_system);
        return engine;
    }

    public static void ThornScriptDestroy(ref global::Liberty.Engine.Thorn.ThornPlayer? script)
    {
        if (script != null)
        {
            script = null;
        }
    }

    public static void DAEngine_release_filesystem(ref global::Liberty.Files.FileSystems.FileSystem? file_system)
    {
        if (file_system != null)
        {
            file_system.Release();
            file_system = null;
        }
    }

    public static Csys ThornScriptGetCsys(global::Liberty.Engine.Thorn.ThornPlayer? script, string? entity)
    {
        Csys csys = new();
        csys.set_identity();
        if (script == null)
        {
            return csys;
        }

        int count = script.EntityCount;
        for (int i = 0; i < count; i++)
        {
            global::Liberty.Engine.Thorn.ThornCompoundEntity? data = script.GetEntityData(i) as global::Liberty.Engine.Thorn.ThornCompoundEntity;
            if (data == null || data.EntityType != global::Liberty.Engine.Thorn.ThornEntityType.Deformable)
            {
                continue;
            }
            string? actor = ThornGetUserString(script, i, "actor");
            bool found = entity == null ? actor == null || CRuntime.StrICmp(actor, "player") != 0
                : actor != null && CRuntime.StrICmp(actor, entity) == 0;
            if (found)
            {
                csys.init(data.Position, data.Orientation);
                csys.pos.Y = data.FloorHeight;
                return csys;
            }
        }
        return csys;
    }

    public static string? ThornGetUserString(global::Liberty.Engine.Thorn.ThornPlayer? script, int entity, string? name)
    {
        string? text = null;
        int id = script!.GetEntityId(entity);
        if (!script.GetEntityUserString(id, name, out text))
        {
            text = null;
        }
        return text;
    }

    public static bool ThornGetUserFloat(global::Liberty.Engine.Thorn.ThornPlayer? script, int entity, string? name, ref float value)
    {
        string? text = ThornGetUserString(script, entity, name);
        if (text == null)
        {
            return false;
        }
        value = (float)CRuntime.atof(text);
        return true;
    }

    public static bool ThornGetUserInt(global::Liberty.Engine.Thorn.ThornPlayer? script, int entity, string? name, ref int value)
    {
        string? text = ThornGetUserString(script, entity, name);
        if (text == null)
        {
            return false;
        }
        value = CRuntime.atoi(text);
        return true;
    }

    public static uint ThornGetRenderType(global::Liberty.Engine.Thorn.ThornEntity? entity, string? arg1)
    {
        if ((entity!.UserFlag & 2) != 0)
        {
            return 2;
        }
        if ((entity.UserFlag & 1) != 0)
        {
            return 1;
        }
        return 0;
    }
}

internal static partial class ThornScript_cpp
{
}
