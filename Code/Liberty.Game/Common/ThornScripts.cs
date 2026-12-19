using System;
using Liberty.Engine.Thorn;
using Liberty.Files;
using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public static class ThornScripts
{
    public static ThornPlayer? Load(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName))
        {
            Log.Warning("Skipping null script filename...");
            return null;
        }

        ThornPlayer engine = new();

        if (DataFolder.ReadAllBytes(fileName) is not byte[] bytes)
        {
            Log.Error($"Cannot load script file {fileName}");
            return null;
        }
        engine.Read(bytes, fileName);
        return engine;
    }

    public static Csys GetActorCsys(ThornPlayer? script, string? entity)
    {
        Csys csys = new();
        csys.SetIdentity();
        if (script == null)
        {
            return csys;
        }

        foreach (ThornEntity candidate in script.Entities)
        {
            if (candidate is not ThornCompoundEntity { EntityType: ThornEntityType.Deformable } data)
            {
                continue;
            }
            string? actor = data.UserString("actor");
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

    public static string RequireLabel(ThornEntity entity) =>
        entity.Label ?? throw new InvalidOperationException("The entity has no label.");

    public static bool GetUserFloat(ThornEntity entity, string name, ref float value)
    {
        string? text = entity.UserString(name);
        if (text == null)
        {
            return false;
        }
        value = (float)Numbers.ParseDouble(text);
        return true;
    }

    public static bool GetUserInt(ThornEntity entity, string name, ref int value)
    {
        string? text = entity.UserString(name);
        if (text == null)
        {
            return false;
        }
        value = Numbers.ParseClampedInt(text);
        return true;
    }

    public static ThornRenderType GetRenderType(ThornEntity entity)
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
