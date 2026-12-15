using System;

namespace Liberty.Game.Common;

public static class ThornScripts
{
    public static global::Liberty.Engine.Thorn.ThornPlayer? Load(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName))
        {
            GameLog.Warning("Skipping null script filename...");
            return null;
        }

        global::Liberty.Engine.Thorn.ThornPlayer engine = new();

        global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
        DataFiles.CreateFileSystem(fileName, ref fileSystem, "DOS");
        if (fileSystem == null)
        {
            GameLog.Error($"Cannot load script file {fileName}");
            return null;
        }
        engine.ReadScriptFile(fileSystem);
        DataFiles.ReleaseFileSystem(ref fileSystem);
        return engine;
    }

    public static void Destroy(ref global::Liberty.Engine.Thorn.ThornPlayer? script)
    {
        if (script != null)
        {
            script = null;
        }
    }

    public static Csys GetActorCsys(global::Liberty.Engine.Thorn.ThornPlayer? script, string? entity)
    {
        Csys csys = new();
        csys.SetIdentity();
        if (script == null)
        {
            return csys;
        }

        int count = script.EntityCount;
        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            global::Liberty.Engine.Thorn.ThornCompoundEntity? data = script.GetEntityData(entityIndex) as global::Liberty.Engine.Thorn.ThornCompoundEntity;
            if (data == null || data.EntityType != global::Liberty.Engine.Thorn.ThornEntityType.Deformable)
            {
                continue;
            }
            string? actor = GetUserString(script, entityIndex, "actor");
            bool found = entity == null ? actor == null || !string.Equals(actor, "player", StringComparison.OrdinalIgnoreCase)
                : actor != null && string.Equals(actor, entity, StringComparison.OrdinalIgnoreCase);
            if (found)
            {
                csys.Initialize(data.Position, data.Orientation);
                csys.Position.Y = data.FloorHeight;
                return csys;
            }
        }
        return csys;
    }

    public static global::Liberty.Engine.Thorn.ThornEntity RequireEntity(global::Liberty.Engine.Thorn.ThornPlayer player, int index)
    {
        return player.GetEntityData(index) ?? throw new InvalidOperationException("The script has no entity at the index.");
    }

    public static global::Liberty.Engine.Thorn.ThornEvent RequireEvent(global::Liberty.Engine.Thorn.ThornPlayer player, int eventId)
    {
        return player.GetEventData(eventId) ?? throw new InvalidOperationException("The script has no event of the id.");
    }

    public static global::Liberty.Engine.Thorn.ThornEvent RequireEventAt(global::Liberty.Engine.Thorn.ThornPlayer player, int index)
    {
        return player.GetEventDataByIndex(index) ?? throw new InvalidOperationException("The script has no event at the index.");
    }

    public static string RequireLabel(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return entity.Label ?? throw new InvalidOperationException("The entity has no label.");
    }

    public static string? GetUserString(global::Liberty.Engine.Thorn.ThornPlayer script, int entity, string? name)
    {
        string? text = null;
        int id = script.GetEntityId(entity);
        if (!script.GetEntityUserString(id, name, out text))
        {
            text = null;
        }
        return text;
    }

    public static bool GetUserFloat(global::Liberty.Engine.Thorn.ThornPlayer script, int entity, string? name, ref float value)
    {
        string? text = ThornScripts.GetUserString(script, entity, name);
        if (text == null)
        {
            return false;
        }
        value = (float)LeadingNumber.Real(text);
        return true;
    }

    public static bool GetUserInt(global::Liberty.Engine.Thorn.ThornPlayer script, int entity, string? name, ref int value)
    {
        string? text = ThornScripts.GetUserString(script, entity, name);
        if (text == null)
        {
            return false;
        }
        value = LeadingNumber.Integer(text);
        return true;
    }

    public static ThornRenderType GetRenderType(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (entity.IsBackdrop)
        {
            return ThornRenderType.Backdrop;
        }
        if (entity.IsStarSphere)
        {
            return ThornRenderType.StarSphere;
        }
        return ThornRenderType.Model;
    }
}
