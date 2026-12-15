using System;
using Liberty.Game.Content.Missions;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public abstract class TriggerAction
{
    public TriggerAction(MissionBase mission)
    {
        this.Mission = mission;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void Read(IniFileReader ini);

    public abstract void Execute();

    public void SetTrigger(in IdString id)
    {
        Trigger = id;
    }

    public readonly MissionBase Mission;

    public IdString Trigger = new();

    internal const float CommDelay = 0.5f;

    internal const float CommDelayPlayer = 1.0f;

    internal static void ReadCommCostume(IniFileReader ini, uint index, ref Costume costume)
    {
        if (!string.Equals(ini.GetValueString(index), "NO_HEAD", StringComparison.OrdinalIgnoreCase))
        {
            costume.Head = (uint)Gameflow.GetBodyPart(ini.GetValueString(index), CostumePart.Head);
        }
        else
        {
            costume.Head = 0;
        }
        costume.Body = (uint)Gameflow.GetBodyPart(ini.GetValueString(index + 1), CostumePart.Body);

        for (uint valueIndex = index + 2; !ini.IsValueEmpty(valueIndex) && costume.AccessoryCount < Costume.MaxAccessories; valueIndex++)
        {
            costume.AddAccessory((uint)Gameflow.GetAccessory(ini.GetValueString(valueIndex)));
        }
    }

    public static void PlaceRelative(RelativePlacement mode, ObjectId objectId, in Transform offset, float angle, ref Transform result)
    {
        const float PlaceDistance = 2500.0f;

        Vector position = default;
        Matrix3 orientation = default;
        SpaceObjects.GetLocation(objectId, ref position, ref orientation);

        Matrix3 rotation = Matrix3.Identity;
        if (angle >= 0.0f)
        {
            rotation.SetYRotation(angle * MathConstants.DegreesToRadians);
        }
        rotation = rotation * orientation;

        switch (mode)
        {
            case RelativePlacement.Point:
            {
                Vector direction = position - offset.Translation;
                float inverseLength = (float)(1.0 / global::System.Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y +
                    direction.Z * direction.Z));
                direction.X *= inverseLength;
                direction.Y *= inverseLength;
                direction.Z *= inverseLength;
                result.Translation = position -
                    direction * (float)global::System.Math.Sqrt(PlaceDistance * PlaceDistance / direction.MagnitudeSquared());
                break;
            }

            case RelativePlacement.Directional:
                result.Translation = position + offset.Translation;
                break;

            case RelativePlacement.Relative:
                result.Translation = orientation * offset.Translation + position;
                break;
        }
        result.Orientation = rotation;
    }

    internal const string NoObjectives = "no_ol";

    internal static bool ReadOrientation(IniFileReader ini, uint index, ref Transform transform)
    {
        if (ini.IsValueEmpty(index))
        {
            return false;
        }

        float z = ini.GetValueFloat(index + 3);
        float y = ini.GetValueFloat(index + 2);
        float x = ini.GetValueFloat(index + 1);
        float w = ini.GetValueFloat(index);
        Quaternion orientation = new(w, x, y, z);
        orientation.Normalize();
        transform.Orientation = new Matrix3(orientation);
        return true;
    }

    internal static bool ReadPlacement(IniFileReader ini, uint index, ref Transform transform, ref bool hasOrientation)
    {
        if (ini.IsValueEmpty(index))
        {
            return false;
        }

        float z = ini.GetValueFloat(index + 2);
        float y = ini.GetValueFloat(index + 1);
        float x = ini.GetValueFloat(index);
        transform.Translation = new Vector(x, y, z);
        if (ReadOrientation(ini, index + 3, ref transform))
        {
            hasOrientation = true;
        }
        return true;
    }

    internal static string GetMissionObjectName(Mission mission, ObjectId objectId)
    {
        NpcShip? ship = mission.FindShip(objectId);
        if (ship != null)
        {
            return ship.Nickname;
        }

        MissionSolar? solar = mission.FindSolar(objectId);
        if (solar != null)
        {
            return solar.Name;
        }

        MissionLoot? loot = mission.FindLoot(objectId);
        if (loot != null)
        {
            return loot.Name;
        }
        return "";
    }

    public static float ReadReputationValue(IniFileReader ini, uint index, MissionBase mission)
    {
        if (MissionObjective.StartsLikeNumber(ini.GetValueString(index)))
        {
            return ini.GetValueFloat(index);
        }
        return mission.GetReputationValue(NameLimits.Cut(ini.GetValueString(index), NameLimits.LongName));
    }

    internal static void AddSolarReputation(Mission mission, ObjectId objectId)
    {
        if (!objectId.IsValid)
        {
            return;
        }

        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(objectId, ref type);
        if (type.IsSolar && mission.FindSolar(objectId) == null)
        {
            int reputation = -1;
            SpaceObjects.GetSolarReputation(objectId, ref reputation);
            mission.VibeGroups.AddUnique(reputation);
        }
    }
}
