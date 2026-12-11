using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Liberty.Files.Ini;
using static Liberty.Game.Common.Census_cpp;

namespace Liberty.Game.Common;

public partial class CensusWriter
{
    private CensusWriter(StreamWriter file)
    {
        this.file = file;
    }

    public static CensusWriter? Create(string path)
    {
        try
        {
            return new CensusWriter(new StreamWriter(path, false, Encoding.Latin1) { NewLine = "\r\n" });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    public bool Close()
    {
        try
        {
            file.Dispose();
        }
        catch (IOException)
        {
            failed = true;
        }
        return !failed;
    }

    public void section(string? name)
    {
        Write($"[{name}]");
    }

    public void push(string name)
    {
        lengths.Push(path.Length);
        if (path.Length != 0 && !name.StartsWith('['))
        {
            path += ".";
        }
        path += name;
    }

    public void pop()
    {
        if (lengths.Count != 0)
        {
            path = path[..lengths.Pop()];
        }
    }

    private void line(string? key, string value)
    {
        bool dot = path.Length != 0 && !string.IsNullOrEmpty(key) && key[0] != '[';
        Write($"{path}{(dot ? "." : "")}{key} = {value}");
    }

    private void Write(string text)
    {
        try
        {
            file.WriteLine(text);
        }
        catch (IOException)
        {
            failed = true;
        }
    }

    public void text(string? key, string? value)
    {
        if (value == null)
        {
            line(key, "(null)");
            return;
        }

        StringBuilder quoted = new("\"");
        foreach (byte character in Encoding.Latin1.GetBytes(value))
        {
            if (character == 0)
            {
                break;
            }
            switch (character)
            {
                case (byte)'"':
                    quoted.Append("\\\"");
                    break;
                case (byte)'\\':
                    quoted.Append("\\\\");
                    break;
                case (byte)'\n':
                    quoted.Append("\\n");
                    break;
                case (byte)'\r':
                    quoted.Append("\\r");
                    break;
                case (byte)'\t':
                    quoted.Append("\\t");
                    break;
                default:
                    if (character < 0x20 || character >= 0x7F)
                    {
                        quoted.Append($"\\x{character:x2}");
                    }
                    else
                    {
                        quoted.Append((char)character);
                    }
                    break;
            }
        }
        quoted.Append('"');
        line(key, quoted.ToString());
    }

    public void wide(string? key, string? value)
    {
        if (value == null)
        {
            line(key, "(null)");
            return;
        }

        StringBuilder narrow = new("\"");
        foreach (char character in value)
        {
            if (character == '\0')
            {
                break;
            }
            if (character >= 0x20 && character < 0x7F && character != '\\' && character != '"')
            {
                narrow.Append(character);
            }
            else
            {
                narrow.Append($"\\u{(int)character:x4}");
            }
        }
        narrow.Append('"');
        line(key, narrow.ToString());
    }

    public void integer(string? key, long value)
    {
        line(key, value.ToString(CultureInfo.InvariantCulture));
    }

    public void hex(string? key, uint value)
    {
        line(key, $"0x{value:x8}");
    }

    public void real(string? key, float value)
    {
        line(key, FormatReal(value));
    }

    public void real64(string? key, double value)
    {
        line(key, $"{FormatFloat(value, 17)} (0x{BitConverter.DoubleToUInt64Bits(value):x16})");
    }

    public void flag(string? key, bool value)
    {
        line(key, value ? "true" : "false");
    }

    public void vector(string? key, in Vector value)
    {
        line(key, $"{FormatReal(value.X)}, {FormatReal(value.Y)}, {FormatReal(value.Z)}");
    }

    public void matrix(string? key, in Matrix3 value)
    {
        List<string> numbers = [];
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                numbers.Add(FormatReal(value[row, column]));
            }
        }
        line(key, string.Join(", ", numbers));
    }

    public void csys(string? key, Csys value)
    {
        using CensusScope scope = new(this, key!);
        vector("pos", value.pos);
        matrix("orient", value.orient);
    }
}

public static partial class Globals
{
    public static void CensusCommon(CensusWriter census)
    {
        CensusArchetypes(census);
        CensusLoadoutSection(census);
        CensusExplosionSection(census);
        CensusGoods(census);
        CensusUniverse(census);
        CensusBases(census);
        CensusReputation(census);
        CensusCostumes(census);
        CensusNewChar(census);
        CensusPetals(census);
        CensusStateGraphs(census);
        CensusMisc(census);
    }
}

internal static partial class Census_cpp
{
    internal static IEnumerable<uint> d3d_light_words(global::Liberty.Engine.Thorn.D3DLight light)
    {
        yield return (uint)light.Type;
        foreach (global::Liberty.Engine.Thorn.D3DColorValue color in new[] { light.Diffuse, light.Specular, light.Ambient })
        {
            yield return BitConverter.SingleToUInt32Bits(color.R);
            yield return BitConverter.SingleToUInt32Bits(color.G);
            yield return BitConverter.SingleToUInt32Bits(color.B);
            yield return BitConverter.SingleToUInt32Bits(color.A);
        }
        foreach (float value in new[] { light.Position.X, light.Position.Y, light.Position.Z, light.Direction.X, light.Direction.Y,
            light.Direction.Z, light.Range, light.Falloff, light.Attenuation0, light.Attenuation1, light.Attenuation2, light.Theta, light.Phi })
        {
            yield return BitConverter.SingleToUInt32Bits(value);
        }
    }

    internal static string FormatFloat(double value, int digits)
    {
        if (double.IsNaN(value))
        {
            return "nan";
        }
        if (double.IsInfinity(value))
        {
            return value < 0.0 ? "-inf" : "inf";
        }
        return CNumbers.FormatG(value, digits, 2);
    }

    internal static string FormatReal(float value)
    {
        return $"{FormatFloat(value, 9)} (0x{BitConverter.SingleToUInt32Bits(value):x8})";
    }

    internal static readonly string?[] ClassName_NAMES =
    [
        "root", "eqobj", "solar", "ship", "asteroid", "dynamic_asteroid", "equipment", "attached_equipment",
        "loot_crate", "cargo_pod", "commodity", "power", "engine", "shield", "shield_generator", "thruster",
        "launcher", "gun", "mine_dropper", "counter_measure_dropper", "scanner", "light", "tractor",
        "attached_fx_equip", "internal_fx_equip", "repair_droid", "repair_kit", "shield_battery",
        "cloaking_device", "trade_lane_equip", "projectile", "munition", "mine", "counter_measure", "armor",
    ];

    internal static string? ClassName(Archetype.AClassType type)
    {
        uint index = (uint)type;
        return index < (uint)ClassName_NAMES.Length ? ClassName_NAMES[index] : "unknown";
    }

    internal static uint ArchId(Archetype.Root? arch)
    {
        return arch != null ? arch.get_id() : 0;
    }

    internal static void WriteEquipDesc(CensusWriter census, EquipDesc item)
    {
        census.integer("id", item.id);
        census.hex("arch", item.archID);
        census.text("hardpoint", item.hardpoint);
        census.flag("equipped", item.equipped);
        census.real("status", item.status);
        census.integer("count", item.count);
        census.flag("temporary", item.temporary);
        census.integer("owner", item.owner);
        census.flag("selected", item.selected);
    }

    internal static void WriteEquipList(CensusWriter census, string? key, IEnumerable<EquipDesc> items)
    {
        using CensusScope scope = new(census, key!);
        census.integer("count", items.Count());
        int index = 0;
        foreach (EquipDesc item in items)
        {
            using CensusScope element = new(census, $"[{index++}]");
            WriteEquipDesc(census, item);
        }
    }

    internal static void WriteFuseIgnitions(CensusWriter census, string? key, Archetype.FuseIgnitionList fuses)
    {
        using CensusScope scope = new(census, key!);
        census.integer("count", fuses.Count);
        int index = 0;
        foreach (Archetype.FuseIgnition fuse in fuses)
        {
            using CensusScope element = new(census, $"[{index++}]");
            census.hex("fuse", fuse.fuse.get_id());
            census.real("fuse_t", fuse.fuseT);
            census.real("hit_pts", fuse.hitPts);
        }
    }

    internal static void WriteDamageObjs(CensusWriter census, string? key, Archetype.DamageObjInfoList objects)
    {
        using CensusScope scope = new(census, key!);
        census.integer("count", objects.Count);
        int index = 0;
        foreach (Archetype.DamageObjInfo @object in objects)
        {
            using CensusScope element = new(census, $"[{index++}]");
            census.text("hp", @object.dmgHp);
            census.hex("obj", @object.dmgObj.get_id());
        }
    }

    internal static void WriteHpTypes(CensusWriter census, string? key, IEnumerable<HpAttachmentType> types)
    {
        using CensusScope scope = new(census, key!);
        census.integer("count", types.Count());
        int index = 0;
        foreach (HpAttachmentType type in types)
        {
            census.integer($"[{index++}]", (long)type);
        }
    }

    internal static void WriteStrings(CensusWriter census, string? key, IEnumerable<CacheString> strings)
    {
        using CensusScope scope = new(census, key!);
        census.integer("count", strings.Count());
        int index = 0;
        foreach (CacheString text in strings)
        {
            census.text($"[{index++}]", text);
        }
    }

    internal static void WriteStringList(CensusWriter census, string? key, IEnumerable<string> strings)
    {
        using CensusScope scope = new(census, key!);
        census.integer("count", strings.Count());
        int index = 0;
        foreach (string text in strings)
        {
            census.text($"[{index++}]", text);
        }
    }

    internal static void WriteIds(CensusWriter census, string? key, IEnumerable<uint> ids)
    {
        using CensusScope scope = new(census, key!);
        census.integer("count", ids.Count());
        int index = 0;
        foreach (uint id in ids)
        {
            census.hex($"[{index++}]", id);
        }
    }

    internal static void WriteCollisionGroup(CensusWriter census, Archetype.CollisionGroup group)
    {
        census.integer("id", group.id);
        census.text("obj", group.obj);
        census.hex("type", group.type);
        census.integer("hit_pts", group.hitPts);
        census.flag("separable", group.separable);
        census.flag("destroy_parent", group.destroyParent);
        census.flag("root_health_proxy", group.rootHealthProxy);
        census.real("parent_impulse", group.parentImpulse);
        census.real("child_impulse", group.childImpulse);
        census.real("mass", group.mass);
        census.flag("has_rotation_inertia", group.hasRotationInertia);
        if (group.hasRotationInertia)
        {
            census.vector("rotation_inertia", group.rotationInertia);
        }
        census.hex("separation_explosion", group.separationExplosion.get_id());
        census.hex("debris_type", group.debrisType.get_id());
        census.real("explosion_resistance", group.explosionResistance);
        WriteDamageObjs(census, "dmg_obj", group.parentDmgObjs);
        WriteDamageObjs(census, "group_dmg_obj", group.groupDmgObjs);
        WriteFuseIgnitions(census, "fuse", group.fuses);
        census.hex("linked_equip_type", group.linkedEquipType);
        census.real("linked_equip_damage", group.linkedEquipDamage);
    }

    internal static void WriteRoot(CensusWriter census, Archetype.Root arch)
    {
        census.text("class", ClassName(arch.get_class_type()));
        census.text("archetype", arch.archName);
        census.hex("type", (uint)arch.type);
        census.integer("ids_name", arch.idsName);
        census.integer("ids_info", arch.idsInfo);
        census.real("hit_pts", arch.hitPoints);
        census.real("mass", arch.mass);
        census.hex("explosion_arch", arch.explosionArch.get_id());
        census.real("explosion_resistance", arch.explosionResistance);
        census.flag("has_rotation_inertia", arch.hasRotationInertia);
        if (arch.hasRotationInertia)
        {
            census.vector("rotation_inertia", arch.rotationInertia);
        }
        census.flag("phantom_physics", arch.phantomPhysics);
    }

    internal static void WriteEqObj(CensusWriter census, Archetype.EqObj arch)
    {
        {
            using CensusScope scope = new(census, "collision_group");
            int index = 0;
            Archetype.CollisionGroup? group = null;
            while (arch.traverse_groups(ref group))
            {
                using CensusScope element = new(census, $"[{index++}]");
                WriteCollisionGroup(census, group);
            }
            census.integer("count", index);
        }

        SubObjectID.ShieldIdMaker maker = arch.shieldIDMaker;
        census.integer("next_shield_id", maker.CreateShieldID());
        {
            using CensusScope scope = new(census, "shield_link");
            census.integer("count", arch.shieldLinks.Count);
            for (int i = 0; i < arch.shieldLinks.Count; i++)
            {
                Archetype.ShieldLink link = arch.shieldLinks[i];
                using CensusScope element = new(census, $"[{(uint)i}]");
                census.hex("arch", link.shieldArch.get_id());
                census.integer("id", link.shieldID);
                census.text("hardpoint", link.hardpoint);
                WriteStrings(census, "linked", link.linkedHardpoints);
            }
        }
        WriteFuseIgnitions(census, "fuse", arch.fuseIgnitions);
        census.flag("nomad", arch.nomad);
        census.flag("docking_camera", arch.dockingCamera);
        {
            using CensusScope scope = new(census, "docking_sphere");
            census.integer("count", arch.dockInfo.Count);
            for (int i = 0; i < arch.dockInfo.Count; i++)
            {
                Archetype.DockHardpointInfo dock = arch.dockInfo[i];
                using CensusScope element = new(census, $"[{(uint)i}]");
                census.integer("type", dock.type);
                census.text("hardpoint", dock.hardpoint);
                census.real("radius", dock.radius);
                census.text("animation", dock.animation);
            }
        }
    }

    internal static void WriteShip(CensusWriter census, Archetype.Ship ship)
    {
        census.text("msg_id_prefix", ship.CommReferrable_state.msgIdPrefix);
        census.text("bay_door_anim", ship.bayDoorAnim);
        census.text("hp_bay_surface", ship.hpBaySurface);
        census.text("hp_bay_external", ship.hpBayExternal);
        census.text("hp_tractor_source", ship.hpTractorSource);
        census.integer("ids_info1", ship.idsInfo1);
        census.integer("ids_info2", ship.idsInfo2);
        census.integer("ids_info3", ship.idsInfo3);
        census.integer("ship_class", ship.shipClass);
        census.integer("num_exhaust_nozzles", ship.numExhaustNozzles);
        census.real("hold_size", ship.holdSize);
        census.real("linear_drag", ship.linearDrag);
        census.vector("angular_drag", ship.angularDrag);
        census.vector("steering_torque", ship.steeringTorque);
        census.real("nudge_force", ship.nudgeForce);
        census.real("strafe_force", ship.strafeForce);
        census.real("strafe_power_usage", ship.strafePowerUsage);
        census.real("max_bank_angle", ship.maxBankAngle);
        {
            using CensusScope scope = new(census, "hp_type");
            census.integer("count", ship.hpTypes.Count);
            for (int i = 0; i < ship.hpTypes.Count; i++)
            {
                using CensusScope element = new(census, $"[{(uint)i}]");
                census.integer("type", (long)ship.hpTypes[i].type);
                WriteStrings(census, "hardpoints", ship.hpTypes[i].hardpoints);
            }
        }
        census.integer("nanobot_limit", ship.nanobotLimit);
        census.integer("shield_battery_limit", ship.shieldBatteryLimit);
    }

    internal static void WriteSolar(CensusWriter census, Archetype.Solar solar)
    {
        census.flag("destructible", solar.destructible);
        census.real("solar_radius", solar.solarRadius);
        census.integer("toughness", solar.toughness);
        census.text("open_anim", solar.openAnim);
        census.text("jump_out_hp", solar.jumpOutHp);
        census.hex("loadout", solar.loadoutID.get_id());
    }

    internal static void WriteAttached(CensusWriter census, Archetype.AttachedEquipment equip)
    {
        census.hex("separation_explosion", equip.separationExplosion.get_id());
        census.hex("debris_type", equip.debrisType.get_id());
        census.real("child_impulse", equip.childImpulse);
        census.real("parent_impulse", equip.parentImpulse);
        census.text("hp_child", equip.hpChild);
        census.integer("toughness", equip.toughness);
    }

    internal static void WriteLauncher(CensusWriter census, Archetype.Launcher launcher)
    {
        census.real("power_usage", launcher.powerUsage);
        census.real("refire_delay", launcher.refireDelay);
        census.real("muzzle_velocity", launcher.muzzleVelocity);
        census.hex("projectile_archetype", launcher.projectileArchID.get_id());
        census.text("use_animation", launcher.useAnimation);
    }

    internal static void WriteProjectile(CensusWriter census, Archetype.Projectile projectile)
    {
        census.real("lifetime", projectile.lifeTime);
        census.real("owner_safe_time", projectile.ownerSafeTime);
        census.flag("requires_ammo", projectile.requiresAmmo);
        census.flag("force_gun_ori", projectile.forceGunOri);
        census.hex("loot_appearance", ArchId(projectile.lootAppearance));
    }

    internal static void WriteEquipment(CensusWriter census, Archetype.Equipment equip, SortedSet<uint> motors)
    {
        census.real("volume", equip.volume);
        census.integer("units_per_container", equip.unitsPerContainer);
        census.hex("tractored_explosion", equip.tractoredExplosion.get_id());
        census.flag("lootable", equip.lootable);
        census.integer("hp_type", (long)equip.get_hp_type());

        switch (equip.get_class_type())
        {
            case Archetype.AClassType.COMMODITY:
                {
                    Archetype.Commodity commodity = (Archetype.Commodity)equip;
                    census.real("decay_per_second", commodity.decayPerSecond);
                    census.hex("loot_appearance", ArchId(commodity.lootAppearance));
                    census.hex("pod_appearance", ArchId(commodity.podAppearance));
                }
                break;
            case Archetype.AClassType.POWER:
                {
                    Archetype.Power power = (Archetype.Power)equip;
                    census.real("capacity", power.capacity);
                    census.real("charge_rate", power.chargeRate);
                    census.real("thrust_capacity", power.thrustCapacity);
                    census.real("thrust_charge_rate", power.thrustChargeRate);
                }
                break;
            case Archetype.AClassType.SCANNER:
                {
                    Archetype.Scanner scanner = (Archetype.Scanner)equip;
                    census.real("power_usage", scanner.powerUsage);
                    census.real("range", scanner.range);
                    census.real("cargo_scan_range", scanner.cargoScanRange);
                }
                break;
            case Archetype.AClassType.LIGHT:
                {
                    Archetype.Light light = (Archetype.Light)equip;
                    census.flag("always_on", light.alwaysOn);
                    census.flag("docking_light", light.dockingLight);
                }
                break;
            case Archetype.AClassType.TRACTOR:
                {
                    Archetype.Tractor tractor = (Archetype.Tractor)equip;
                    census.real("max_length", tractor.maxLength);
                    census.real("reach_speed", tractor.reachSpeed);
                }
                break;
            case Archetype.AClassType.REPAIR_DROID:
                census.real("repair_rate", ((Archetype.RepairDroid)equip).repairRate);
                break;
            case Archetype.AClassType.REPAIR_KIT:
                census.hex("loot_appearance", ArchId(((Archetype.RepairKit)equip).lootAppearance));
                break;
            case Archetype.AClassType.SHIELD_BATTERY:
                census.hex("loot_appearance", ArchId(((Archetype.ShieldBattery)equip).lootAppearance));
                break;
            case Archetype.AClassType.INTERNAL_FX_EQUIP:
                census.text("use_animation", ((Archetype.InternalFXEquip)equip).useAnimation);
                break;
            case Archetype.AClassType.ENGINE:
                {
                    Archetype.Engine engine = (Archetype.Engine)equip;
                    census.real("max_force", engine.maxForce);
                    census.real("linear_drag", engine.linearDrag);
                    census.real("power_usage", engine.powerUsage);
                    census.real("cruise_power_usage", engine.cruisePowerUsage);
                    census.real("cruise_charge_time", engine.cruiseChargeTime);
                    census.flag("indestructible", engine.indestructible);
                    census.real("reverse_fraction", engine.reverseFraction);
                }
                break;
            case Archetype.AClassType.ARMOR:
                census.real("hit_pts_scale", ((Archetype.Armor)equip).hitPtsScale);
                break;
            case Archetype.AClassType.ATTACHED_EQUIPMENT:
            case Archetype.AClassType.CARGO_POD:
            case Archetype.AClassType.SHIELD:
                WriteAttached(census, (Archetype.AttachedEquipment)equip);
                break;
            case Archetype.AClassType.CLOAKING_DEVICE:
                {
                    Archetype.CloakingDevice cloak = (Archetype.CloakingDevice)equip;
                    WriteAttached(census, cloak);
                    census.real("cloakin_time", cloak.cloakinTime);
                    census.real("cloakout_time", cloak.cloakoutTime);
                    census.hex("cloakin_fx", cloak.cloakinFx.get_id());
                    census.hex("cloakout_fx", cloak.cloakoutFx.get_id());
                }
                break;
            case Archetype.AClassType.SHIELD_GENERATOR:
                {
                    Archetype.ShieldGenerator shield = (Archetype.ShieldGenerator)equip;
                    WriteAttached(census, shield);
                    census.hex("shield_type", shield.shieldType.get_id());
                    census.real("regeneration_rate", shield.regenerationRate);
                    census.real("max_capacity", shield.maxCapacity);
                    census.real("constant_power_draw", shield.constantPowerDraw);
                    census.real("rebuild_power_draw", shield.rebuildPowerDraw);
                    census.real("offline_threshold", shield.offlineThreshold);
                    census.real("offline_rebuild_time", shield.offlineRebuildTime);
                    WriteHpTypes(census, "hp_shield_type", shield.hpShieldTypes);
                }
                break;
            case Archetype.AClassType.THRUSTER:
                {
                    Archetype.Thruster thruster = (Archetype.Thruster)equip;
                    WriteAttached(census, thruster);
                    census.real("power_usage", thruster.powerUsage);
                    census.real("max_force", thruster.maxForce);
                }
                break;
            case Archetype.AClassType.LAUNCHER:
            case Archetype.AClassType.MINE_DROPPER:
                WriteAttached(census, (Archetype.AttachedEquipment)equip);
                WriteLauncher(census, (Archetype.Launcher)equip);
                break;
            case Archetype.AClassType.GUN:
                {
                    Archetype.Gun gun = (Archetype.Gun)equip;
                    WriteAttached(census, gun);
                    WriteLauncher(census, gun);
                    census.real("dispersion_angle", gun.dispersionAngle);
                    census.real("turn_rate", gun.turnRate);
                    for (int i = 0; i < 4; i++)
                    {
                        string key = $"turret_limits[{i}]";
                        census.real(key, gun.turretLimits[i]);
                    }
                    census.flag("auto_turret", gun.autoTurret);
                    WriteHpTypes(census, "hp_gun_type", gun.hpGunTypes);
                }
                break;
            case Archetype.AClassType.COUNTER_MEASURE_DROPPER:
                {
                    Archetype.CounterMeasureDropper dropper = (Archetype.CounterMeasureDropper)equip;
                    WriteAttached(census, dropper);
                    WriteLauncher(census, dropper);
                    census.real("ai_range_sq", dropper.aiRangeSq);
                }
                break;
            case Archetype.AClassType.PROJECTILE:
                WriteProjectile(census, (Archetype.Projectile)equip);
                break;
            case Archetype.AClassType.MUNITION:
                {
                    Archetype.Munition munition = (Archetype.Munition)equip;
                    WriteProjectile(census, munition);
                    census.real("hull_damage", munition.hullDamage);
                    census.real("energy_damage", munition.energyDamage);
                    census.hex("weapon_type", munition.weaponType.get_id());
                    census.hex("motor", munition.motorID.get_id());
                    census.integer("seeker", (int)munition.seeker);
                    census.real("time_to_lock", munition.timeToLock);
                    census.real("seeker_range", munition.seekerRange);
                    census.real("seeker_fov_deg", munition.seekerFovDeg);
                    census.real("max_angular_velocity", munition.maxAngularVelocity);
                    census.real("detonation_dist", munition.detonationDist);
                    census.integer("munition_hp_type", (long)munition.hpType);
                    census.flag("cruise_disruptor", munition.cruiseDisruptor);
                    if (munition.motorID.get_id() != 0)
                    {
                        motors.Add(munition.motorID.get_id());
                    }
                }
                break;
            case Archetype.AClassType.MINE:
                {
                    Archetype.Mine mine = (Archetype.Mine)equip;
                    WriteProjectile(census, mine);
                    census.real("linear_drag", mine.linearDrag);
                    census.real("detonation_dist", mine.detonationDist);
                    census.real("seek_dist", mine.seekDist);
                    census.real("acceleration", mine.acceleration);
                    census.real("top_speed", mine.topSpeed);
                }
                break;
            case Archetype.AClassType.COUNTER_MEASURE:
                {
                    Archetype.CounterMeasure measure = (Archetype.CounterMeasure)equip;
                    WriteProjectile(census, measure);
                    census.real("linear_drag", measure.linearDrag);
                    census.real("range", measure.range);
                    census.integer("diversion_pctg", measure.diversionPctg);
                }
                break;
            default:
                break;
        }
    }

    internal class ForEachArchetype_Enumerator : Archetype.ArchEnumerator
    {
        public ForEachArchetype_Enumerator(global::System.Action<Archetype.Root> function)
        {
            this.function = function;
        }

        public virtual bool enumerate(Archetype.Root? arch)
        {
            function(arch);
            return true;
        }

        public global::System.Action<Archetype.Root> function;
    }

    internal static void ForEachArchetype(global::System.Action<Archetype.ArchEnumerator?>? enumerate, global::System.Action<Archetype.Root> function)
    {
        ForEachArchetype_Enumerator enumerator = new(function);
        enumerate(enumerator);
    }

    internal struct CensusArchetypes_Kind
    {
        public string? name;
        public global::System.Action<Archetype.ArchEnumerator?> enumerate;
    }

    internal static void CensusArchetypes(CensusWriter census)
    {
        census.section("common.archetype");
        SortedSet<uint> motors = [];

        CensusArchetypes_Kind[] KINDS =
        [
            new CensusArchetypes_Kind { name = "simple", enumerate = Archetype.EnumSimples },
            new CensusArchetypes_Kind { name = "equipment", enumerate = Archetype.EnumEquipment },
            new CensusArchetypes_Kind { name = "ship", enumerate = Archetype.EnumShips },
            new CensusArchetypes_Kind { name = "solar", enumerate = Archetype.EnumSolars },
            new CensusArchetypes_Kind { name = "asteroid", enumerate = Archetype.EnumAsteroids },
            new CensusArchetypes_Kind { name = "dynamic_asteroid", enumerate = Archetype.EnumDynamicAsteroids },
        ];

        foreach (CensusArchetypes_Kind kind in KINDS)
        {
            int count = 0;
            ForEachArchetype(kind.enumerate, (Archetype.Root arch) =>
            {
                count++;
                using CensusScope scope = new(census, $"archetype.{kind.name} 0x{arch.get_id():x8}");
                WriteRoot(census, arch);
                switch (arch.get_class_type())
                {
                    case Archetype.AClassType.EQOBJ:
                        WriteEqObj(census, (Archetype.EqObj)arch);
                        break;
                    case Archetype.AClassType.SHIP:
                        WriteEqObj(census, (Archetype.EqObj)arch);
                        WriteShip(census, (Archetype.Ship)arch);
                        break;
                    case Archetype.AClassType.SOLAR:
                        WriteEqObj(census, (Archetype.EqObj)arch);
                        WriteSolar(census, (Archetype.Solar)arch);
                        break;
                    case Archetype.AClassType.ASTEROID:
                        {
                            Archetype.Asteroid asteroid = (Archetype.Asteroid)arch;
                            census.real("detect_radius", asteroid.detectRadius);
                            census.real("explosion_offset", asteroid.offsetDist);
                            census.real("recharge_time", asteroid.rechargeTime);
                        }
                        break;
                    case Archetype.AClassType.ROOT:
                    case Archetype.AClassType.DYNAMIC_ASTEROID:
                        break;
                    default:
                        WriteEquipment(census, (Archetype.Equipment)arch, motors);
                        break;
                }
            });

            using CensusScope scope1 = new(census, $"archetype.{kind.name}");
            census.integer("count", count);
        }

        foreach (uint id in motors)
        {
            using CensusScope scope = new(census, $"archetype.motor 0x{id:x8}");
            Archetype.MotorData? motor = Archetype.GetMotor(id);
            census.flag("found", motor != null);
            if (motor != null)
            {
                census.real("delay", motor.delay);
                census.real("accel", motor.accel);
                census.real("lifetime", motor.lifetime);
            }
        }

        using CensusScope scope2 = new(census, "archetype.small_id");
        uint smallID = 1;
        for (; smallID < 0x10000; smallID++)
        {
            uint id = Archetype.SmallIDToLargeID((ushort)smallID);
            if (id == 0)
            {
                break;
            }
            string key = $"[{smallID}]";
            census.hex(key, id);
        }
        census.integer("count", smallID - 1);
    }

    internal static void CensusLoadoutSection(CensusWriter census)
    {
        census.section("common.loadout");
        SortedDictionary<uint, Loadout.Map> loadouts = CensusLoadouts();
        foreach ((uint id, Loadout.Map loadout) in loadouts)
        {
            using CensusScope scope = new(census, $"loadout 0x{id:x8}");
            census.hex("nickname", loadout.nickname.get_id());
            WriteEquipList(census, "equip", loadout.equipment.equip);
            SubObjectID.EquipIdMaker maker = loadout.maker.Clone();
            census.integer("next_equip_id", maker.CreateEquipID());
        }
        using CensusScope scope1 = new(census, "loadout");
        census.integer("count", loadouts.Count);
    }

    internal static void CensusExplosionSection(CensusWriter census)
    {
        census.section("common.explosion");
        SortedDictionary<uint, Archetype.Explosion> explosions = CensusExplosions();
        foreach ((uint id, Archetype.Explosion explosion) in explosions)
        {
            using CensusScope scope = new(census, $"explosion 0x{id:x8}");
            census.hex("nickname", explosion.id.get_id());
            census.real("radius", explosion.radius);
            census.real("impulse", explosion.impulse);
            census.real("hull_damage", explosion.hullDamage);
            census.real("energy_damage", explosion.energyDamage);
            census.integer("process", explosion.process);
            census.real("lifetime_min", explosion.lifetimeMin);
            census.real("lifetime_max", explosion.lifetimeMax);
            {
                using CensusScope list = new(census, "effect");
                census.integer("count", explosion.effects.Count);
                int index = 0;
                foreach (Archetype.Explosion.Effect effect in explosion.effects)
                {
                    using CensusScope element = new(census, $"[{index++}]");
                    census.hex("effect", effect.effect.get_id());
                    census.real("time", effect.time);
                }
            }
            census.integer("num_child_pieces", explosion.numChildPieces);
            census.real("debris_impulse", explosion.debrisImpulse);
            census.real("innards_debris_start_time", explosion.innardsDebrisStartTime);
            census.real("innards_debris_num", explosion.innardsDebrisNum);
            census.real("innards_debris_radius", explosion.innardsDebrisRadius);
            {
                WriteIds(census, "innards_debris_object", explosion.innardsDebrisObjects.Select(@object => @object.get_id()));
            }
            {
                using CensusScope list = new(census, "debris");
                census.integer("count", explosion.debris.Count);
                for (int i = 0; i < explosion.debris.Count; i++)
                {
                    using CensusScope element = new(census, $"[{(uint)i}]");
                    census.hex("type", explosion.debris[i].type.get_id());
                    census.real("count", explosion.debris[i].count);
                }
            }
        }
        using CensusScope scope1 = new(census, "explosion");
        census.integer("count", explosions.Count);
    }

    internal static void WriteGoodMap(CensusWriter census, string? key, SortedDictionary<uint, GoodInfo> goods)
    {
        using CensusScope scope = new(census, key!);
        census.integer("count", goods.Count);
        foreach ((uint id, GoodInfo good) in goods)
        {
            string name = $"0x{id:x8}";
            census.hex(name, good.goodID);
        }
    }

    internal static void CensusGoods(CensusWriter census)
    {
        census.section("common.good");
        GoodInfoList? goods = GoodList_get();
        int index = 0;
        foreach (GoodInfo? good in goods.goods)
        {
            using CensusScope scope = new(census, $"good[{index++}]");
            census.hex("id", good.goodID);
            census.text("msg_id_prefix", good.CommReferrable_state.msgIdPrefix);
            census.integer("category", good.type);
            census.hex("arch", good.archID);
            census.hex("ship_good", good.shipGoodID);
            census.real("price", good.price);
            census.real("good_buy_price", good.goodBuyPrice);
            census.real("bad_buy_price", good.badBuyPrice);
            census.real("good_sell_price", good.goodSellPrice);
            census.real("bad_sell_price", good.badSellPrice);
            census.flag("combinable", good.multiCount);
            census.text("shop_archetype", good.shopArchetype.value);
            census.text("item_icon", good.itemIcon.value);
            census.text("material_library", good.materialLibrary.value);
            census.text("hp_child", good.hpChild);
            census.text("attachment_archetype", good.attachmentArchetype.value);
            census.integer("ids_name", good.idsName);
            census.integer("ids_info", good.idsInfo);
            census.hex("hull", good.hullGoodID);
            WriteEquipList(census, "loadout", good.loadout.equip);
            WriteEquipList(census, "addon_mid", good.addonsMid);
            WriteEquipList(census, "addon_high", good.addonsHigh);
            census.hex("free_ammo_arch", good.freeAmmoArchetype);
            census.integer("free_ammo_count", good.freeAmmoCount);
        }
        {
            using CensusScope scope = new(census, "good");
            census.integer("count", index);
        }

        WriteGoodMap(census, "good_by_id", goods.byID);
        WriteGoodMap(census, "good_by_archetype", goods.byArchetype);
    }

    internal static void WriteRoom(CensusWriter census, RoomData room)
    {
        room.load();

        census.hex("base", room.baseID);
        census.hex("room", room.roomID);
        census.text("nickname", room.nickname);
        census.text("file", room.iniFile);
        census.flag("loaded", room.loaded);
        {
            using CensusScope scope = new(census, "script");
            census.integer("count", room.numScripts);
            for (int i = 0; i < room.numScripts; i++)
            {
                using CensusScope element = new(census, $"[{i}]");
                census.text("name", room.scripts[i]);
                census.flag("loops", room.scriptLoops[i]);
            }
        }
        census.text("goodscart_script", room.goodscartScript);
        census.hex("goodscart", room.goodscartID);
        census.hex("music", room.music.get_id());
        census.hex("ambient_sound", room.ambientSound.get_id());
        census.flag("music_looped", room.musicLooped);
        census.flag("ambient_sound_looped", room.ambientSoundLooped);
        census.vector("ambient_color", room.ambientColor);
        census.flag("has_shadow_source", room.hasShadowSource);
        census.flag("has_glare_source", room.hasGlareSource);
        census.flag("glare_source_directional", room.glareSourceDirectional);
        census.vector("glare_source_position", room.glareSourcePosition);
        census.vector("glare_source_direction", room.glareSourceDirection);

        {
            using CensusScope scope = new(census, "camera");
            census.integer("count", room.cameras.count());
            for (int i = 0; i < room.cameras.count(); i++)
            {
                RoomCameraInfo camera = room.cameras[i];
                using CensusScope element = new(census, $"[{i}]");
                census.text("name", camera.name);
                census.csys("csys", camera.csys);
                census.real("fov", camera.fov);
                census.real("znear", camera.znear);
                census.real("zfar", camera.zfar);
            }
        }
        {
            using CensusScope scope = new(census, "light");
            census.integer("count", room.lights.count());
            for (int i = 0; i < room.lights.count(); i++)
            {
                RoomLightInfo light = room.lights[i];
                using CensusScope element = new(census, $"[{i}]");
                census.csys("csys", light.csys);
                census.vector("dir", light.dir);
                census.text("d3d_light", string.Join(" ", d3d_light_words(light.d3dLight).Select(word => $"{word:x8}")));
                census.integer("light_group", light.lightGroup);
            }
        }
        {
            using CensusScope scope = new(census, "prop");
            census.integer("count", room.props.count());
            for (int i = 0; i < room.props.count(); i++)
            {
                RoomPropInfo prop = room.props[i];
                using CensusScope element = new(census, $"[{i}]");
                census.text("template", prop.templateName);
                census.text("name", prop.name);
                census.integer("category", prop.category);
                census.csys("csys", prop.csys);
                census.flag("thorn_flag2", prop.thornFlag2);
                census.flag("thorn_flag4", prop.thornFlag4);
                census.flag("fog", prop.fog);
                census.flag("hardpoint", prop.hardpoint);
                census.integer("light_group", prop.lightGroup);
                census.integer("sort_group", prop.sortGroup);
                census.hex("render_type", prop.renderType);
                census.text("loadout", prop.loadout);
                census.hex("priority", prop.priority);
                census.flag("running_lights", prop.runningLights);
            }
        }
        {
            using CensusScope scope = new(census, "setpoint");
            census.integer("count", room.setpoints.count());
            for (int i = 0; i < room.setpoints.count(); i++)
            {
                SetpointInfo setpoint = room.setpoints[i];
                using CensusScope element = new(census, $"[{i}]");
                census.text("name", setpoint.name);
                census.csys("csys", setpoint.csys);
                SetpointProperties properties = setpoint.properties;
                census.flag("valid", properties.valid);
                census.flag("special", properties.special);
                census.integer("occupancy", properties.occupancy);
                census.text("role", properties.role);
                census.integer("zone", properties.zone);
                census.text("segment", properties.segment);
                census.integer("posture", properties.posture);
            }
        }
        {
            using CensusScope scope = new(census, "character_placement");
            census.integer("count", room.placements.count());
            for (int i = 0; i < room.placements.count(); i++)
            {
                CharPlaceInfo placement = room.placements[i];
                using CensusScope element = new(census, $"[{i}]");
                census.text("name", placement.name);
                census.csys("csys", placement.csys);
                census.hex("occupancy", placement.occupancy);
                census.integer("posture", placement.posture);
                census.text("start_script", placement.startScript);
            }
        }
        {
            using CensusScope scope = new(census, "ship_placement");
            census.integer("count", room.shipPlacements.count());
            for (int i = 0; i < room.shipPlacements.count(); i++)
            {
                ShipPlaceInfo placement = room.shipPlacements[i];
                using CensusScope element = new(census, $"[{i}]");
                census.text("name", placement.name);
                census.csys("csys", placement.csys);
                census.flag("player", placement.player);
                census.flag("for_sale", placement.forSale);
                census.text("landing_script", placement.landingScript);
                census.text("launching_script", placement.launchingScript);
            }
        }
        {
            using CensusScope scope = new(census, "hotspot");
            census.integer("count", room.hotspots.count());
            for (int i = 0; i < room.hotspots.count(); i++)
            {
                RoomButtonInfo hotspot = room.hotspots[i];
                using CensusScope element = new(census, $"[{i}]");
                census.text("name", hotspot.name);
                census.text("room_switch", hotspot.roomSwitch);
                census.text("virtual_room", hotspot.virtualRoom);
                census.text("set_virtual_room", hotspot.setVirtualRoom);
                census.integer("behavior", hotspot.behavior);
                census.hex("state_read", hotspot.stateRead);
                for (int t = 0; t < 4; t++)
                {
                    string key = $"state_transition[{t}]";
                    census.text(key, hotspot.stateTransitions[t]);
                }
            }
        }
        {
            using CensusScope scope = new(census, "flashlight_set");
            census.integer("count", room.flashlightSets.count());
            for (int i = 0; i < room.flashlightSets.count(); i++)
            {
                FlashLightSetInfo set = room.flashlightSets[i];
                using CensusScope element = new(census, $"[{i}]");
                census.vector("color", set.color);
                census.real("scale", set.scale);
                census.real("gap", set.gap);
                census.real("blink", set.blink);
                census.real("end_pause", set.endPause);
                census.integer("kind", set.kind);
                census.integer("point_count", set.pointCount);
                census.integer("line_lights", set.lineLights);
                for (int p = 0; p < set.pointCount && p < 64; p++)
                {
                    using CensusScope point = new(census, $"point[{p}]");
                    census.text("hardpoint", set.hardpoints[p]);
                    census.text("setpoint", set.setpoints[p]);
                }
            }
        }
        {
            using CensusScope scope = new(census, "ambient_script");
            census.integer("count", room.ambientScripts.count());
            for (int i = 0; i < room.ambientScripts.count(); i++)
            {
                AmbientScriptInfo script = room.ambientScripts[i];
                using CensusScope element = new(census, $"[{i}]");
                census.integer("type", script.type);
                census.text("name", script.name);
                census.hex("priority", script.priority);
            }
        }
        census.text("camera_name", room.cameraName);
    }

    internal static void CensusBases(CensusWriter census)
    {
        census.section("common.base");
        BaseDataList? bases = BaseDataList_get();
        int index = 0;
        foreach (BaseData? @base in bases.baseDataList)
        {
            using CensusScope scope = new(census, $"base[{index++}]");
            census.hex("id", @base.baseID);
            census.hex("start_location", @base.startLocation);
            census.real("price_variance", @base.priceVariance);
            census.real("ship_repair_cost", @base.shipRepairCost);
            {
                using CensusScope market = new(census, "market");
                census.integer("count", @base.market.Count);
                foreach ((uint id, MarketGoodInfo good) in @base.market)
                {
                    using CensusScope element = new(census, $"0x{id:x8}");
                    census.hex("good", good.goodID);
                    census.real("price", good.price);
                    census.integer("min", good.minimum);
                    census.integer("stock", good.stock);
                    census.integer("trans_type", (long)good.transType);
                    census.real("rep", good.rep);
                    census.real("rank", good.rank);
                }
            }
            using CensusScope rooms = new(census, "room");
            census.integer("count", @base.roomDataList.Count);
            int roomIndex = 0;
            foreach (RoomData? room in @base.roomDataList)
            {
                using CensusScope element = new(census, $"[{roomIndex++}]");
                WriteRoom(census, room);
            }
        }
        {
            using CensusScope scope = new(census, "base");
            census.integer("count", index);
        }

        using CensusScope scope1 = new(census, "room_map");
        census.integer("count", bases.roomMap.Count);
        foreach ((uint id, RoomData room) in bases.roomMap)
        {
            string key = $"0x{id:x8}";
            census.hex(key, room.baseID);
        }
    }

    internal static void WriteZone(CensusWriter census, Universe.IZone zone)
    {
        census.hex("id", zone.get_id());
        census.hex("system", zone.get_system());
        census.vector("pos", zone.get_position());
        census.matrix("orient", zone.get_orientation());
        census.integer("shape", (long)zone.get_shape());
        census.hex("properties", (uint)zone.get_properties());
        census.flag("has_fog", zone.has_fog());
        census.vector("fog_color", zone.get_fog_color());
        census.vector("size", zone.get_size());
        census.real("radius", zone.get_radius());
        census.real("edge_fraction", zone.get_edge_fraction());
        census.flag("changes_flight", zone.changes_flight());
        census.real("drag_modifier", zone.get_drag_modifier());
        census.real("damage", zone.get_damage());
        census.real("interference", zone.get_interference());
        {
            weighted_vector<uint>? population = zone.get_population();
            using CensusScope scope = new(census, "population");
            census.integer("count", population != null ? population.Count : -1);
            if (population != null)
            {
                for (int i = 0; i < population.Count; i++)
                {
                    using CensusScope element = new(census, $"[{(uint)i}]");
                    census.hex("value", population[i].value);
                    census.real("weight", population[i].weight);
                }
            }
        }
        census.flag("path_label", zone.has_path_label());
        census.hex("music", zone.get_music().get_id());
        CacheString spacedust = new();
        int maxParticles = 0;
        bool hasSpacedust = zone.get_spacedust(ref spacedust, ref maxParticles);
        census.flag("has_spacedust", hasSpacedust);
        census.text("spacedust", spacedust);
        census.integer("spacedust_maxparticles", maxParticles);
        census.integer("visit", (byte)zone.get_visit());
        census.integer("ids_name", zone.get_name());
        census.integer("ids_info", zone.get_ids_info());
    }

    internal static void CensusUniverse(CensusWriter census)
    {
        census.section("common.universe");
        int systemCount = 0;
        for (Universe.ISystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            systemCount++;
            using CensusScope scope = new(census, $"system 0x{system.get_id():x8}");
            census.text("nickname", system.get_nickname());
            census.text("msg_id_prefix", system.GetMsgIdPrefix());
            census.integer("strid_name", system.get_name());
            census.integer("ids_info", system.get_ids_info());
            census.text("file", system.get_file());
            census.vector("pos", system.get_position());
            census.integer("visit", (byte)system.get_visit());
            census.real("nav_map_scale", system.get_nav_map_scale());
            census.hex("music", system.get_music());
            {
                using CensusScope list = new(census, "connection");
                int count = system.get_connection_count();
                census.integer("count", count);
                for (int i = 0; i < count; i++)
                {
                    Universe.ISystem.Connection connection = new();
                    connection.Zero();
                    system.get_connection(i, connection);
                    using CensusScope element = new(census, $"[{i}]");
                    census.hex("system", connection.@object);
                    census.hex("destination", connection.destination.get_id());
                    census.hex("gate", connection.gate);
                    census.vector("pos", connection.position);
                    census.integer("visit", (byte)connection.visit);
                    census.integer("type", connection.type);
                }
            }
            {
                using CensusScope list = new(census, "zone");
                List<Universe.ISystem.Zone>? zones = system.get_zones();
                census.integer("count", zones != null ? zones.Count : 0);
                if (zones != null)
                {
                    int index = 0;
                    foreach (Universe.ISystem.Zone zone in zones)
                    {
                        using CensusScope element = new(census, $"[{index++}]");
                        WriteZone(census, zone.zone);
                    }
                }
            }
            {
                using CensusScope list = new(census, "object");
                uint count = system.get_object_count();
                census.integer("count", count);
                for (uint i = 0; i < count; i++)
                {
                    Universe.ISystem.Object @object = new();
                    if (!system.get_object((int)i, @object))
                    {
                        continue;
                    }
                    using CensusScope element = new(census, $"[{i}]");
                    census.text("nickname", @object.nickname);
                    census.vector("pos", @object.position);
                    census.hex("arch", @object.archID);
                    census.integer("ids_name", @object.idsName);
                    census.integer("ids_info", @object.idsInfo);
                    census.text("reputation", @object.reputation);
                    census.hex("dock_with", @object.dockWith);
                    census.hex("goto_system", @object.gotoSystem);
                    census.hex("base", @object.baseID);
                    census.text("next_ring", @object.nextRing);
                    census.text("prev_ring", @object.prevRing);
                    census.integer("visit", (byte)@object.visit);
                }
            }
        }
        {
            using CensusScope scope = new(census, "system");
            census.integer("count", systemCount);
            census.integer("num_systems", Universe.num_systems());
        }

        int baseCount = 0;
        for (Universe.IBase? @base = Universe.GetFirstBase(); @base != null; @base = Universe.GetNextBase())
        {
            baseCount++;
            using CensusScope scope = new(census, $"base 0x{(@base.get_id()):x8}");
            census.text("nickname", @base.get_nickname());
            census.integer("strid_name", @base.get_name());
            census.text("file", @base.get_file());
            census.hex("system", @base.get_system());
            census.text("bgcs_base_run_by", @base.get_base_run_by());
            census.hex("ship_sml_01", @base.get_ship_sml_01());
            census.hex("ship_sml_02", @base.get_ship_sml_02());
            census.hex("ship_sml_03", @base.get_ship_sml_03());
            census.hex("ship_mdm_01", @base.get_ship_mdm_01());
            census.hex("ship_mdm_02", @base.get_ship_mdm_02());
            census.hex("ship_mdm_03", @base.get_ship_mdm_03());
            census.hex("ship_lrg_01", @base.get_ship_lrg_01());
            census.hex("ship_lrg_02", @base.get_ship_lrg_02());
            census.hex("ship_lrg_03", @base.get_ship_lrg_03());
            census.hex("terrain_tiny", @base.get_terrain_tiny());
            census.hex("terrain_sml", @base.get_terrain_sml());
            census.hex("terrain_mdm", @base.get_terrain_mdm());
            census.hex("terrain_lrg", @base.get_terrain_lrg());
            census.hex("terrain_dyna_01", @base.get_terrain_dyna_01());
            census.hex("terrain_dyna_02", @base.get_terrain_dyna_02());
            census.flag("autosave_forbidden", @base.is_autosave_forbidden());
            census.hex("space_object", @base.get_space_object());
            census.integer("visit", (byte)@base.get_visit());
        }
        using CensusScope scope1 = new(census, "base");
        census.integer("count", baseCount);
        census.integer("num_bases", Universe.num_bases());
    }

    internal class CensusReputation_Collect : Reputation.RepGroupCB
    {
        public override bool process(uint group)
        {
            groups.Add(group);
            return true;
        }

        public List<uint> groups = [];
    }

    internal static void CensusReputation(CensusWriter census)
    {
        census.section("common.reputation");

        CensusReputation_Collect collect = new();
        Reputation.enumerate(collect);
        foreach (uint group in collect.groups)
        {
            using CensusScope scope = new(census, $"group 0x{group:x8}");
            string nickname = "";
            Reputation.get_nickname(ref nickname, group);
            census.text("nickname", nickname);
            census.integer("ids_name", Reputation.get_name(group));
            census.integer("ids_short_name", Reputation.get_short_name(group));
            census.integer("ids_info", Reputation.get_info_card(group));
            census.flag("story_faction", Reputation.IsStoryFaction(group));

            SortedDictionary<uint, float>? feelings = CensusGroupFeelings(group);
            using CensusScope list = new(census, "rep");
            census.integer("count", feelings != null ? feelings.Count : -1);
            if (feelings != null)
            {
                foreach ((uint other, float feeling) in feelings)
                {
                    census.real($"0x{other:x8}", feeling);
                }
            }
        }
        using CensusScope scope1 = new(census, "group");
        census.integer("count", collect.groups.Count);
        census.integer("group_count", Reputation.group_count());
    }

    internal static int IndexIn<T>(IEnumerable<T> list, T? element) where T : class
    {
        int index = 0;
        foreach (T item in list)
        {
            if (ReferenceEquals(item, element))
            {
                return index;
            }
            index++;
        }
        return -1;
    }

    internal static readonly string?[] CensusCostumes_PART_TYPES = ["body", "head", "left_hand", "right_hand"];

    internal static void CensusCostumes(CensusWriter census)
    {
        census.section("common.costume");
        CostumeDescriptions? costumes = GetCostumeDescriptions();
        if (costumes == null)
        {
            census.flag("costumes.loaded", false);
            return;
        }

        WriteStringList(census, "animation", costumes.animations);
        WriteStringList(census, "preload", costumes.preloads);
        {
            using CensusScope scope = new(census, "switch_table");
            census.integer("count", costumes.switchTables.Count);
            int index = 0;
            foreach (DetailSwitchTable table in costumes.switchTables)
            {
                using CensusScope element = new(census, $"[{index++}]");
                census.real("fov", table.fov);
                census.integer("entries", table.table.Count);
                for (int i = 0; i < table.table.Count; i++)
                {
                    using CensusScope entry = new(census, $"entry[{(uint)i}]");
                    census.real("distance", table.table[i].distance);
                    census.real("value", table.table[i].value);
                }
            }
        }

        for (int type = 0; type < 4; type++)
        {
            using CensusScope scope = new(census, $"bodypart.{CensusCostumes_PART_TYPES[type]}");
            census.integer("count", costumes.bodyparts[type].Count);
            foreach ((uint id, bodypart part) in costumes.bodyparts[type])
            {
                using CensusScope element = new(census, $"0x{id:x8}");
                census.hex("id", part.id);
                census.text("mesh", part.mesh);
                census.integer("gender", part.gender);
                census.integer("switch_table", IndexIn(costumes.switchTables, part.switchTable));
            }
        }
        {
            using CensusScope scope = new(census, "accessory");
            census.integer("count", costumes.accessories.Count);
            foreach ((uint id, accessory item) in costumes.accessories)
            {
                using CensusScope element = new(census, $"0x{id:x8}");
                census.hex("id", item.id);
                census.text("mesh", item.mesh);
                census.text("hardpoint", item.accessoryHardpoint);
                census.text("body_hardpoint", item.characterHardpoint);
                WriteStringList(census, "material", item.materials);
            }
        }
        {
            using CensusScope scope = new(census, "costume");
            census.integer("count", costumes.costumes.Count);
            foreach ((uint id, costume item) in costumes.costumes)
            {
                using CensusScope element = new(census, $"0x{id:x8}");
                census.hex("id", item.id);
                census.integer("gender", item.gender);
                for (int type = 0; type < 4; type++)
                {
                    census.hex(CensusCostumes_PART_TYPES[type], item.parts[type] != null ? item.parts[type].id : 0);
                }
                census.integer("accessories", item.accessories);
                for (int i = 0; i < item.accessories && i < 8; i++)
                {
                    string key = $"accessory[{i}]";
                    census.hex(key, item.accessory[i] != null ? item.accessory[i].id : 0);
                }
            }
        }
    }

    internal static class CensusNewChar_Collect
    {
        public static bool faction(uint id, NewChar.Faction? faction, object? context)
        {
            ((List<uint>)context!).Add(id);
            return true;
        }
    }

    internal static void CensusNewChar(CensusWriter census)
    {
        census.section("common.newchar");

        List<uint> factions = [];
        NewChar.TheDB.enumerate_factions(CensusNewChar_Collect.faction, factions);
        SortedSet<uint> packages = [];
        SortedSet<uint> pilots = [];
        SortedSet<uint> bases = [];
        foreach (uint id in factions)
        {
            NewChar.Faction? faction = NewChar.TheDB.find_faction(id);
            using CensusScope scope = new(census, $"faction 0x{id:x8}");
            census.hex("id", faction.id);
            census.text("nickname", faction.nickname);
            WriteIds(census, "base", faction.bases);
            WriteIds(census, "package", faction.packages);
            WriteIds(census, "pilot", faction.pilots);
            packages.UnionWith(faction.packages);
            pilots.UnionWith(faction.pilots);
            bases.UnionWith(faction.bases);
        }
        {
            using CensusScope scope = new(census, "faction");
            census.integer("count", factions.Count);
        }

        foreach (uint id in packages)
        {
            NewChar.Package? package = NewChar.TheDB.find_package(id);
            using CensusScope scope = new(census, $"package 0x{id:x8}");
            census.flag("found", package != null);
            if (package != null)
            {
                census.integer("strid_desc", package.stridDesc);
                census.text("ship", package.ship);
                census.text("loadout", package.loadout);
                census.integer("money", package.money);
            }
        }
        foreach (uint id in pilots)
        {
            NewChar.Pilot? pilot = NewChar.TheDB.find_pilot(id);
            using CensusScope scope = new(census, $"pilot 0x{id:x8}");
            census.flag("found", pilot != null);
            if (pilot != null)
            {
                census.text("body", pilot.baseCostume);
                WriteStringList(census, "body_anim", pilot.bodyAnims);
                census.text("comm", pilot.commCostume);
                WriteStringList(census, "comm_anim", pilot.commAnims);
                census.text("voice", pilot.voice);
            }
        }
        foreach (uint id in bases)
        {
            NewChar.Base? @base = NewChar.TheDB.find_base(id);
            using CensusScope scope = new(census, $"base 0x{id:x8}");
            census.flag("found", @base != null);
            if (@base != null)
            {
                census.text("nickname", @base.nickname);
            }
        }
    }

    internal static void CensusPetals(CensusWriter census)
    {
        census.section("common.petal");
        PetalInterfaceDatabase? petals = PetalDB_get();
        for (int category = 0; category < 7; category++)
        {
            SortedDictionary<uint, PetalInterfaceDatabase.petal_record> records = petals.get_records(category);
            using CensusScope scope = new(census, $"petal[{category}]");
            census.integer("count", records.Count);
            foreach ((uint id, PetalInterfaceDatabase.petal_record record) in records)
            {
                using CensusScope element = new(census, $"0x{id:x8}");
                census.text("name", record.name);
                List<CacheString> hardpoints = [];
                foreach (UniqueCacheString hardpoint in record.hardpoints)
                {
                    hardpoints.Add(hardpoint);
                }
                WriteStrings(census, "hardpoint", hardpoints);
            }
        }
    }

    internal static void CensusStateGraphs(CensusWriter census)
    {
        census.section("common.state_graph");
        int count = 0;
        for (;; count++)
        {
            IStateGraph? graph = Pub.StateGraph.get_state_graph_internal(count);
            if (graph == null)
            {
                break;
            }
            using CensusScope scope = new(census, $"state_graph[{count}]");
            census.integer("id", graph.id);
            census.integer("escort", graph.escort);
            census.text("name", graph.name);
            for (int from = 0; from < 21; from++)
            {
                for (int to = 0; to < 21; to++)
                {
                    if (graph.weights[from][to] != 0.0f)
                    {
                        string key = $"weight[{from}][{to}]";
                        census.real(key, graph.weights[from][to]);
                    }
                }
            }
        }
        using CensusScope scope1 = new(census, "state_graph");
        census.integer("count", count);
    }

    internal static void CensusMisc(CensusWriter census)
    {
        census.section("common.weapon_mod");
        SortedDictionary<uint, SortedDictionary<uint, float>> mods = CensusWeaponMods();
        foreach ((uint weapon, SortedDictionary<uint, float> shields) in mods)
        {
            using CensusScope scope = new(census, $"weapon_type 0x{weapon:x8}");
            census.integer("count", shields.Count);
            foreach ((uint shield, float modifier) in shields)
            {
                string key = $"shield 0x{shield:x8}";
                census.real(key, modifier);
            }
        }
        {
            using CensusScope scope = new(census, "weapon_type");
            census.integer("count", mods.Count);
        }

        census.section("common.constants");
        CensusConstants(census);
    }
}
