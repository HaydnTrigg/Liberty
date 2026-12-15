using System;
using System.Collections.Generic;
using System.Linq;

namespace Liberty.Game.Common;

public static class CommonCensus
{
    public static void Write(CensusWriter census)
    {
        WriteArchetypes(census);
        WriteLoadouts(census);
        WriteExplosions(census);
        WriteGoods(census);
        WriteUniverse(census);
        WriteBases(census);
        WriteReputation(census);
        WriteCostumes(census);
        WriteNewCharacters(census);
        WritePetals(census);
        WriteStateGraphs(census);
        WriteWeaponModifiersAndConstants(census);
    }

    internal static IEnumerable<uint> D3dLightWords(global::Liberty.Engine.Thorn.D3DLight light)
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
            light.Direction.Z, light.Range, light.Falloff, light.ConstantAttenuation, light.LinearAttenuation, light.QuadraticAttenuation, light.Theta, light.Phi })
        {
            yield return BitConverter.SingleToUInt32Bits(value);
        }
    }

    internal static readonly string?[] s_classNames =
    [
        "root", "eqobj", "solar", "ship", "asteroid", "dynamic_asteroid", "equipment", "attached_equipment",
        "loot_crate", "cargo_pod", "commodity", "power", "engine", "shield", "shield_generator", "thruster",
        "launcher", "gun", "mine_dropper", "counter_measure_dropper", "scanner", "light", "tractor",
        "attached_fx_equip", "internal_fx_equip", "repair_droid", "repair_kit", "shield_battery",
        "cloaking_device", "trade_lane_equip", "projectile", "munition", "mine", "counter_measure", "armor",
    ];

    internal static string? ClassName(Archetype.ClassType type)
    {
        uint index = (uint)type;
        return index < (uint)CommonCensus.s_classNames.Length ? CommonCensus.s_classNames[index] : "unknown";
    }

    internal static ArchetypeId ArchetypeIdOf(Archetype.Root? archetype)
    {
        return archetype != null ? archetype.GetId() : ArchetypeId.None;
    }

    internal static void WriteEquipmentItem(CensusWriter census, EquipmentItem item)
    {
        census.Integer("id", item.Id);
        census.Hex("arch", item.ArchetypeId.Value);
        census.Text("hardpoint", item.Hardpoint);
        census.Flag("equipped", item.Equipped);
        census.Real("status", item.Status);
        census.Integer("count", item.Count);
        census.Flag("temporary", item.Temporary);
        census.Integer("owner", item.Owner);
        census.Flag("selected", item.Selected);
    }

    internal static void WriteEquipmentList(CensusWriter census, string key, IEnumerable<EquipmentItem> items)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", items.Count());
        int index = 0;
        foreach (EquipmentItem item in items)
        {
            using CensusScope element = new(census, $"[{index++}]");
            CommonCensus.WriteEquipmentItem(census, item);
        }
    }

    internal static void WriteFuseIgnitions(CensusWriter census, string key, Archetype.FuseIgnitionList fuses)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", fuses.Count);
        int index = 0;
        foreach (Archetype.FuseIgnition fuse in fuses)
        {
            using CensusScope element = new(census, $"[{index++}]");
            census.Hex("fuse", fuse.Fuse.GetId());
            census.Real("fuse_t", fuse.StartTime);
            census.Real("hit_pts", fuse.HitPoints);
        }
    }

    internal static void WriteDamageObjects(CensusWriter census, string key, Archetype.DamageObjectInfoList objects)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", objects.Count);
        int index = 0;
        foreach (Archetype.DamageObjectInfo @object in objects)
        {
            using CensusScope element = new(census, $"[{index++}]");
            census.Text("hp", @object.Hardpoint);
            census.Hex("obj", @object.ArchetypeNickname.GetId());
        }
    }

    internal static void WriteHardpointTypes(CensusWriter census, string key, IEnumerable<HardpointType> types)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", types.Count());
        int index = 0;
        foreach (HardpointType type in types)
        {
            census.Integer($"[{index++}]", (long)type);
        }
    }

    internal static void WriteStrings(CensusWriter census, string key, IEnumerable<CacheString> strings)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", strings.Count());
        int index = 0;
        foreach (CacheString text in strings)
        {
            census.Text($"[{index++}]", text);
        }
    }

    internal static void WriteStringList(CensusWriter census, string key, IEnumerable<string> strings)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", strings.Count());
        int index = 0;
        foreach (string text in strings)
        {
            census.Text($"[{index++}]", text);
        }
    }

    internal static void WriteIds(CensusWriter census, string key, IEnumerable<uint> ids)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", ids.Count());
        int index = 0;
        foreach (uint id in ids)
        {
            census.Hex($"[{index++}]", id);
        }
    }

    internal static void WriteCollisionGroup(CensusWriter census, Archetype.CollisionGroup group)
    {
        census.Integer("id", group.Id);
        census.Text("obj", group.Part);
        census.Hex("type", (uint)group.Type);
        census.Integer("hit_pts", group.HitPoints);
        census.Flag("separable", group.Separable);
        census.Flag("destroy_parent", group.DestroyParent);
        census.Flag("root_health_proxy", group.RootHealthProxy);
        census.Real("parent_impulse", group.ParentImpulse);
        census.Real("child_impulse", group.ChildImpulse);
        census.Real("mass", group.Mass);
        census.Flag("has_rotation_inertia", group.HasRotationInertia);
        if (group.HasRotationInertia)
        {
            census.Vector("rotation_inertia", group.RotationInertia);
        }
        census.Hex("separation_explosion", group.SeparationExplosion.GetId());
        census.Hex("debris_type", group.DebrisType.GetId());
        census.Real("explosion_resistance", group.ExplosionResistance);
        CommonCensus.WriteDamageObjects(census, "dmg_obj", group.ParentDamageObjects);
        CommonCensus.WriteDamageObjects(census, "group_dmg_obj", group.GroupDamageObjects);
        CommonCensus.WriteFuseIgnitions(census, "fuse", group.Fuses);
        census.Hex("linked_equip_type", (uint)group.LinkedEquipmentType);
        census.Real("linked_equip_damage", group.LinkedEquipmentDamage);
    }

    internal static void WriteRoot(CensusWriter census, Archetype.Root archetype)
    {
        census.Text("class", CommonCensus.ClassName(archetype.GetClassType()));
        census.Text("archetype", archetype.ArchetypeFile);
        census.Hex("type", (uint)archetype.Type);
        census.Integer("ids_name", archetype.IdsName);
        census.Integer("ids_info", archetype.IdsInfo);
        census.Real("hit_pts", archetype.HitPoints);
        census.Real("mass", archetype.Mass);
        census.Hex("explosion_arch", archetype.ExplosionArchetype.GetId());
        census.Real("explosion_resistance", archetype.ExplosionResistance);
        census.Flag("has_rotation_inertia", archetype.HasRotationInertia);
        if (archetype.HasRotationInertia)
        {
            census.Vector("rotation_inertia", archetype.RotationInertia);
        }
        census.Flag("phantom_physics", archetype.PhantomPhysics);
    }

    internal static void WriteEquippedObject(CensusWriter census, Archetype.EquippedObject archetype)
    {
        {
            using CensusScope scope = new(census, "collision_group");
            int index = 0;
            Archetype.CollisionGroup? group = null;
            while (archetype.TraverseGroups(ref group))
            {
                using CensusScope element = new(census, $"[{index++}]");
                CommonCensus.WriteCollisionGroup(census, group);
            }
            census.Integer("count", index);
        }

        SubObjectIds.ShieldIdMaker maker = archetype.ShieldIdMaker;
        census.Integer("next_shield_id", maker.CreateShieldId());
        {
            using CensusScope scope = new(census, "shield_link");
            census.Integer("count", archetype.ShieldLinks.Count);
            for (int linkIndex = 0; linkIndex < archetype.ShieldLinks.Count; linkIndex++)
            {
                Archetype.ShieldLink link = archetype.ShieldLinks[linkIndex];
                using CensusScope element = new(census, $"[{(uint)linkIndex}]");
                census.Hex("arch", link.ShieldArchetype.GetId());
                census.Integer("id", link.ShieldId);
                census.Text("hardpoint", link.Hardpoint);
                CommonCensus.WriteStrings(census, "linked", link.LinkedHardpoints);
            }
        }
        CommonCensus.WriteFuseIgnitions(census, "fuse", archetype.FuseIgnitions);
        census.Flag("nomad", archetype.Nomad);
        census.Flag("docking_camera", archetype.DockingCamera);
        {
            using CensusScope scope = new(census, "docking_sphere");
            census.Integer("count", archetype.DockInfo.Count);
            for (int dockIndex = 0; dockIndex < archetype.DockInfo.Count; dockIndex++)
            {
                Archetype.DockHardpointInfo dock = archetype.DockInfo[dockIndex];
                using CensusScope element = new(census, $"[{(uint)dockIndex}]");
                census.Integer("type", (long)dock.Type);
                census.Text("hardpoint", dock.Hardpoint);
                census.Real("radius", dock.Radius);
                census.Text("animation", dock.Animation);
            }
        }
    }

    internal static void WriteShip(CensusWriter census, Archetype.Ship ship)
    {
        census.Text("msg_id_prefix", ship.CommReferrableState.MessageIdPrefix);
        census.Text("bay_door_anim", ship.BayDoorAnimation);
        census.Text("hp_bay_surface", ship.BaySurfaceHardpoint);
        census.Text("hp_bay_external", ship.BayExternalHardpoint);
        census.Text("hp_tractor_source", ship.TractorSourceHardpoint);
        census.Integer("ids_info1", ship.IdsInfo1);
        census.Integer("ids_info2", ship.IdsInfo2);
        census.Integer("ids_info3", ship.IdsInfo3);
        census.Integer("ship_class", ship.ShipClass);
        census.Integer("num_exhaust_nozzles", ship.ExhaustNozzleCount);
        census.Real("hold_size", ship.HoldSize);
        census.Real("linear_drag", ship.LinearDrag);
        census.Vector("angular_drag", ship.AngularDrag);
        census.Vector("steering_torque", ship.SteeringTorque);
        census.Real("nudge_force", ship.NudgeForce);
        census.Real("strafe_force", ship.StrafeForce);
        census.Real("strafe_power_usage", ship.StrafePowerUsage);
        census.Real("max_bank_angle", ship.MaxBankAngle);
        {
            using CensusScope scope = new(census, "hp_type");
            census.Integer("count", ship.HardpointTypes.Count);
            for (int typeIndex = 0; typeIndex < ship.HardpointTypes.Count; typeIndex++)
            {
                using CensusScope element = new(census, $"[{(uint)typeIndex}]");
                census.Integer("type", (long)ship.HardpointTypes[typeIndex].Type);
                CommonCensus.WriteStrings(census, "hardpoints", ship.HardpointTypes[typeIndex].Hardpoints);
            }
        }
        census.Integer("nanobot_limit", ship.NanobotLimit);
        census.Integer("shield_battery_limit", ship.ShieldBatteryLimit);
    }

    internal static void WriteSolar(CensusWriter census, Archetype.Solar solar)
    {
        census.Flag("destructible", solar.Destructible);
        census.Real("solar_radius", solar.SolarRadius);
        census.Integer("toughness", solar.Toughness);
        census.Text("open_anim", solar.OpenAnimation);
        census.Text("jump_out_hp", solar.JumpOutHardpoint);
        census.Hex("loadout", solar.LoadoutId.GetId());
    }

    internal static void WriteAttached(CensusWriter census, Archetype.AttachedEquipment equipment)
    {
        census.Hex("separation_explosion", equipment.SeparationExplosion.GetId());
        census.Hex("debris_type", equipment.DebrisType.GetId());
        census.Real("child_impulse", equipment.ChildImpulse);
        census.Real("parent_impulse", equipment.ParentImpulse);
        census.Text("hp_child", equipment.ChildHardpoint);
        census.Integer("toughness", equipment.Toughness);
    }

    internal static void WriteLauncher(CensusWriter census, Archetype.Launcher launcher)
    {
        census.Real("power_usage", launcher.PowerUsage);
        census.Real("refire_delay", launcher.RefireDelay);
        census.Real("muzzle_velocity", launcher.MuzzleVelocity);
        census.Hex("projectile_archetype", launcher.ProjectileArchetype.GetId());
        census.Text("use_animation", launcher.UseAnimation);
    }

    internal static void WriteProjectile(CensusWriter census, Archetype.Projectile projectile)
    {
        census.Real("lifetime", projectile.LifeTime);
        census.Real("owner_safe_time", projectile.OwnerSafeTime);
        census.Flag("requires_ammo", projectile.RequiresAmmo);
        census.Flag("force_gun_ori", projectile.ForceGunOrientation);
        census.Hex("loot_appearance", CommonCensus.ArchetypeIdOf(projectile.LootAppearance).Value);
    }

    internal static void WriteEquipment(CensusWriter census, Archetype.Equipment equipment, SortedSet<ArchetypeId> motors)
    {
        census.Real("volume", equipment.Volume);
        census.Integer("units_per_container", equipment.UnitsPerContainer);
        census.Hex("tractored_explosion", equipment.TractoredExplosion.GetId());
        census.Flag("lootable", equipment.Lootable);
        census.Integer("hp_type", (long)equipment.GetHardpointType());

        switch (equipment.GetClassType())
        {
            case Archetype.ClassType.Commodity:
                {
                    Archetype.Commodity commodity = (Archetype.Commodity)equipment;
                    census.Real("decay_per_second", commodity.DecayPerSecond);
                    census.Hex("loot_appearance", CommonCensus.ArchetypeIdOf(commodity.LootAppearance).Value);
                    census.Hex("pod_appearance", CommonCensus.ArchetypeIdOf(commodity.PodAppearance).Value);
                }
                break;
            case Archetype.ClassType.Power:
                {
                    Archetype.Power power = (Archetype.Power)equipment;
                    census.Real("capacity", power.Capacity);
                    census.Real("charge_rate", power.ChargeRate);
                    census.Real("thrust_capacity", power.ThrustCapacity);
                    census.Real("thrust_charge_rate", power.ThrustChargeRate);
                }
                break;
            case Archetype.ClassType.Scanner:
                {
                    Archetype.Scanner scanner = (Archetype.Scanner)equipment;
                    census.Real("power_usage", scanner.PowerUsage);
                    census.Real("range", scanner.Range);
                    census.Real("cargo_scan_range", scanner.CargoScanRange);
                }
                break;
            case Archetype.ClassType.Light:
                {
                    Archetype.Light light = (Archetype.Light)equipment;
                    census.Flag("always_on", light.AlwaysOn);
                    census.Flag("docking_light", light.DockingLight);
                }
                break;
            case Archetype.ClassType.Tractor:
                {
                    Archetype.Tractor tractor = (Archetype.Tractor)equipment;
                    census.Real("max_length", tractor.MaxLength);
                    census.Real("reach_speed", tractor.ReachSpeed);
                }
                break;
            case Archetype.ClassType.RepairDroid:
                census.Real("repair_rate", ((Archetype.RepairDroid)equipment).RepairRate);
                break;
            case Archetype.ClassType.RepairKit:
                census.Hex("loot_appearance", CommonCensus.ArchetypeIdOf(((Archetype.RepairKit)equipment).LootAppearance).Value);
                break;
            case Archetype.ClassType.ShieldBattery:
                census.Hex("loot_appearance", CommonCensus.ArchetypeIdOf(((Archetype.ShieldBattery)equipment).LootAppearance).Value);
                break;
            case Archetype.ClassType.InternalFxEquip:
                census.Text("use_animation", ((Archetype.InternalFxEquip)equipment).UseAnimation);
                break;
            case Archetype.ClassType.Engine:
                {
                    Archetype.Engine engine = (Archetype.Engine)equipment;
                    census.Real("max_force", engine.MaxForce);
                    census.Real("linear_drag", engine.LinearDrag);
                    census.Real("power_usage", engine.PowerUsage);
                    census.Real("cruise_power_usage", engine.CruisePowerUsage);
                    census.Real("cruise_charge_time", engine.CruiseChargeTime);
                    census.Flag("indestructible", engine.Indestructible);
                    census.Real("reverse_fraction", engine.ReverseFraction);
                }
                break;
            case Archetype.ClassType.Armor:
                census.Real("hit_pts_scale", ((Archetype.Armor)equipment).HitPointsScale);
                break;
            case Archetype.ClassType.AttachedEquipment:
            case Archetype.ClassType.CargoPod:
            case Archetype.ClassType.Shield:
                CommonCensus.WriteAttached(census, (Archetype.AttachedEquipment)equipment);
                break;
            case Archetype.ClassType.CloakingDevice:
                {
                    Archetype.CloakingDevice cloak = (Archetype.CloakingDevice)equipment;
                    CommonCensus.WriteAttached(census, cloak);
                    census.Real("cloakin_time", cloak.CloakinTime);
                    census.Real("cloakout_time", cloak.CloakoutTime);
                    census.Hex("cloakin_fx", cloak.CloakinFx.GetId());
                    census.Hex("cloakout_fx", cloak.CloakoutFx.GetId());
                }
                break;
            case Archetype.ClassType.ShieldGenerator:
                {
                    Archetype.ShieldGenerator shield = (Archetype.ShieldGenerator)equipment;
                    CommonCensus.WriteAttached(census, shield);
                    census.Hex("shield_type", shield.ShieldType.GetId());
                    census.Real("regeneration_rate", shield.RegenerationRate);
                    census.Real("max_capacity", shield.MaxCapacity);
                    census.Real("constant_power_draw", shield.ConstantPowerDraw);
                    census.Real("rebuild_power_draw", shield.RebuildPowerDraw);
                    census.Real("offline_threshold", shield.OfflineThreshold);
                    census.Real("offline_rebuild_time", shield.OfflineRebuildTime);
                    CommonCensus.WriteHardpointTypes(census, "hp_shield_type", shield.ShieldHardpointTypes);
                }
                break;
            case Archetype.ClassType.Thruster:
                {
                    Archetype.Thruster thruster = (Archetype.Thruster)equipment;
                    CommonCensus.WriteAttached(census, thruster);
                    census.Real("power_usage", thruster.PowerUsage);
                    census.Real("max_force", thruster.MaxForce);
                }
                break;
            case Archetype.ClassType.Launcher:
            case Archetype.ClassType.MineDropper:
                CommonCensus.WriteAttached(census, (Archetype.AttachedEquipment)equipment);
                CommonCensus.WriteLauncher(census, (Archetype.Launcher)equipment);
                break;
            case Archetype.ClassType.Gun:
                {
                    Archetype.Gun gun = (Archetype.Gun)equipment;
                    CommonCensus.WriteAttached(census, gun);
                    CommonCensus.WriteLauncher(census, gun);
                    census.Real("dispersion_angle", gun.DispersionAngle);
                    census.Real("turn_rate", gun.TurnRate);
                    for (int limitIndex = 0; limitIndex < 4; limitIndex++)
                    {
                        string key = $"turret_limits[{limitIndex}]";
                        census.Real(key, gun.TurretLimits[limitIndex]);
                    }
                    census.Flag("auto_turret", gun.AutoTurret);
                    CommonCensus.WriteHardpointTypes(census, "hp_gun_type", gun.GunHardpointTypes);
                }
                break;
            case Archetype.ClassType.CounterMeasureDropper:
                {
                    Archetype.CounterMeasureDropper dropper = (Archetype.CounterMeasureDropper)equipment;
                    CommonCensus.WriteAttached(census, dropper);
                    CommonCensus.WriteLauncher(census, dropper);
                    census.Real("ai_range_sq", dropper.AiRangeSquared);
                }
                break;
            case Archetype.ClassType.Projectile:
                CommonCensus.WriteProjectile(census, (Archetype.Projectile)equipment);
                break;
            case Archetype.ClassType.Munition:
                {
                    Archetype.Munition munition = (Archetype.Munition)equipment;
                    CommonCensus.WriteProjectile(census, munition);
                    census.Real("hull_damage", munition.HullDamage);
                    census.Real("energy_damage", munition.EnergyDamage);
                    census.Hex("weapon_type", munition.WeaponType.GetId());
                    census.Hex("motor", munition.MotorId.GetId());
                    census.Integer("seeker", (int)munition.Seeker);
                    census.Real("time_to_lock", munition.TimeToLock);
                    census.Real("seeker_range", munition.SeekerRange);
                    census.Real("seeker_fov_deg", munition.SeekerFovCosine);
                    census.Real("max_angular_velocity", munition.MaxAngularVelocity);
                    census.Real("detonation_dist", munition.DetonationDistanceSquared);
                    census.Integer("munition_hp_type", (long)munition.HardpointType);
                    census.Flag("cruise_disruptor", munition.CruiseDisruptor);
                    if (munition.MotorId.GetId() != 0)
                    {
                        motors.Add(new ArchetypeId(munition.MotorId.GetId()));
                    }
                }
                break;
            case Archetype.ClassType.Mine:
                {
                    Archetype.Mine mine = (Archetype.Mine)equipment;
                    CommonCensus.WriteProjectile(census, mine);
                    census.Real("linear_drag", mine.LinearDrag);
                    census.Real("detonation_dist", mine.DetonationDistance);
                    census.Real("seek_dist", mine.SeekDistance);
                    census.Real("acceleration", mine.Acceleration);
                    census.Real("top_speed", mine.TopSpeed);
                }
                break;
            case Archetype.ClassType.CounterMeasure:
                {
                    Archetype.CounterMeasure measure = (Archetype.CounterMeasure)equipment;
                    CommonCensus.WriteProjectile(census, measure);
                    census.Real("linear_drag", measure.LinearDrag);
                    census.Real("range", measure.Range);
                    census.Integer("diversion_pctg", measure.DiversionPercentage);
                }
                break;
            default:
                break;
        }
    }

    internal class ForEachArchetypeEnumerator : Archetype.IArchetypeEnumerator
    {
        public ForEachArchetypeEnumerator(global::System.Action<Archetype.Root> function)
        {
            this.Function = function;
        }

        public virtual bool Enumerate(Archetype.Root archetype)
        {
            Function(archetype);
            return true;
        }

        public global::System.Action<Archetype.Root> Function;
    }

    internal static void ForEachArchetype(global::System.Action<Archetype.IArchetypeEnumerator> enumerate, global::System.Action<Archetype.Root> function)
    {
        CommonCensus.ForEachArchetypeEnumerator enumerator = new(function);
        enumerate(enumerator);
    }

    internal struct ArchetypeKind
    {
        public string? Name;
        public global::System.Action<Archetype.IArchetypeEnumerator> Enumerate;
    }

    internal static void WriteArchetypes(CensusWriter census)
    {
        census.Section("common.archetype");
        SortedSet<ArchetypeId> motors = [];

        CommonCensus.ArchetypeKind[] kinds =
        [
            new CommonCensus.ArchetypeKind { Name = "simple", Enumerate = Archetype.EnumerateSimples },
            new CommonCensus.ArchetypeKind { Name = "equipment", Enumerate = Archetype.EnumerateEquipment },
            new CommonCensus.ArchetypeKind { Name = "ship", Enumerate = Archetype.EnumerateShips },
            new CommonCensus.ArchetypeKind { Name = "solar", Enumerate = Archetype.EnumerateSolars },
            new CommonCensus.ArchetypeKind { Name = "asteroid", Enumerate = Archetype.EnumerateAsteroids },
            new CommonCensus.ArchetypeKind { Name = "dynamic_asteroid", Enumerate = Archetype.EnumerateDynamicAsteroids },
        ];

        foreach (CommonCensus.ArchetypeKind kind in kinds)
        {
            int count = 0;
            CommonCensus.ForEachArchetype(kind.Enumerate, (Archetype.Root archetype) =>
            {
                count++;
                using CensusScope scope = new(census, $"archetype.{kind.Name} 0x{archetype.GetId():x8}");
                CommonCensus.WriteRoot(census, archetype);
                switch (archetype.GetClassType())
                {
                    case Archetype.ClassType.EquippedObject:
                        CommonCensus.WriteEquippedObject(census, (Archetype.EquippedObject)archetype);
                        break;
                    case Archetype.ClassType.Ship:
                        CommonCensus.WriteEquippedObject(census, (Archetype.EquippedObject)archetype);
                        CommonCensus.WriteShip(census, (Archetype.Ship)archetype);
                        break;
                    case Archetype.ClassType.Solar:
                        CommonCensus.WriteEquippedObject(census, (Archetype.EquippedObject)archetype);
                        CommonCensus.WriteSolar(census, (Archetype.Solar)archetype);
                        break;
                    case Archetype.ClassType.Asteroid:
                        {
                            Archetype.Asteroid asteroid = (Archetype.Asteroid)archetype;
                            census.Real("detect_radius", asteroid.DetectRadius);
                            census.Real("explosion_offset", asteroid.ExplosionOffset);
                            census.Real("recharge_time", asteroid.RechargeTime);
                        }
                        break;
                    case Archetype.ClassType.Root:
                    case Archetype.ClassType.DynamicAsteroid:
                        break;
                    default:
                        CommonCensus.WriteEquipment(census, (Archetype.Equipment)archetype, motors);
                        break;
                }
            });

            using CensusScope kindCountScope = new(census, $"archetype.{kind.Name}");
            census.Integer("count", count);
        }

        foreach (ArchetypeId id in motors)
        {
            using CensusScope scope = new(census, $"archetype.motor 0x{id:x8}");
            Archetype.MotorData? motor = Archetype.GetMotor(id);
            census.Flag("found", motor != null);
            if (motor != null)
            {
                census.Real("delay", motor.Delay);
                census.Real("accel", motor.Acceleration);
                census.Real("lifetime", motor.Lifetime);
            }
        }

        using CensusScope smallIdScope = new(census, "archetype.small_id");
        uint smallId = 1;
        for (; smallId < 0x10000; smallId++)
        {
            ArchetypeId id = Archetype.SmallIdToLargeId((ushort)smallId);
            if (id == ArchetypeId.None)
            {
                break;
            }
            string key = $"[{smallId}]";
            census.Hex(key, id.Value);
        }
        census.Integer("count", smallId - 1);
    }

    internal static void WriteLoadouts(CensusWriter census)
    {
        census.Section("common.loadout");
        SortedDictionary<uint, Loadout.Map> loadouts = Loadout.CensusLoadouts();
        foreach ((uint id, Loadout.Map loadout) in loadouts)
        {
            using CensusScope scope = new(census, $"loadout 0x{id:x8}");
            census.Hex("nickname", loadout.Nickname.GetId());
            CommonCensus.WriteEquipmentList(census, "equip", loadout.Equipment.Equip);
            SubObjectIds.EquipmentIdMaker maker = loadout.Maker.Clone();
            census.Integer("next_equip_id", maker.CreateEquipmentId());
        }
        using CensusScope countScope = new(census, "loadout");
        census.Integer("count", loadouts.Count);
    }

    internal static void WriteExplosions(CensusWriter census)
    {
        census.Section("common.explosion");
        SortedDictionary<uint, Archetype.Explosion> explosions = Archetype.CensusExplosions();
        foreach ((uint id, Archetype.Explosion explosion) in explosions)
        {
            using CensusScope scope = new(census, $"explosion 0x{id:x8}");
            census.Hex("nickname", explosion.Id.GetId());
            census.Real("radius", explosion.Radius);
            census.Real("impulse", explosion.Impulse);
            census.Real("hull_damage", explosion.HullDamage);
            census.Real("energy_damage", explosion.EnergyDamage);
            census.Integer("process", (int)explosion.Process);
            census.Real("lifetime_min", explosion.LifetimeMin);
            census.Real("lifetime_max", explosion.LifetimeMax);
            {
                using CensusScope list = new(census, "effect");
                census.Integer("count", explosion.Effects.Count);
                int index = 0;
                foreach (Archetype.Explosion.Effect effect in explosion.Effects)
                {
                    using CensusScope element = new(census, $"[{index++}]");
                    census.Hex("effect", effect.EffectId.GetId());
                    census.Real("time", effect.Time);
                }
            }
            census.Integer("num_child_pieces", explosion.ChildPieceCount);
            census.Real("debris_impulse", explosion.DebrisImpulse);
            census.Real("innards_debris_start_time", explosion.InnardsDebrisStartTime);
            census.Real("innards_debris_num", explosion.InnardsDebrisCount);
            census.Real("innards_debris_radius", explosion.InnardsDebrisRadius);
            {
                CommonCensus.WriteIds(census, "innards_debris_object", explosion.InnardsDebrisObjects.Select(@object => @object.GetId()));
            }
            {
                using CensusScope list = new(census, "debris");
                census.Integer("count", explosion.DebrisTypes.Count);
                for (int debrisIndex = 0; debrisIndex < explosion.DebrisTypes.Count; debrisIndex++)
                {
                    using CensusScope element = new(census, $"[{(uint)debrisIndex}]");
                    census.Hex("type", explosion.DebrisTypes[debrisIndex].Type.GetId());
                    census.Real("count", explosion.DebrisTypes[debrisIndex].Count);
                }
            }
        }
        using CensusScope countScope = new(census, "explosion");
        census.Integer("count", explosions.Count);
    }

    internal static void WriteGoodMap<TKey>(CensusWriter census, string key, SortedDictionary<TKey, GoodInfo> goods)
        where TKey : struct, global::System.IFormattable
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", goods.Count);
        foreach ((TKey id, GoodInfo good) in goods)
        {
            string name = $"0x{id:x8}";
            census.Hex(name, good.GoodId.Value);
        }
    }

    internal static void WriteGoods(CensusWriter census)
    {
        census.Section("common.good");
        GoodInfoList goods = GoodList.Get();
        int index = 0;
        foreach (GoodInfo? good in goods.Goods)
        {
            using CensusScope scope = new(census, $"good[{index++}]");
            census.Hex("id", good.GoodId.Value);
            census.Text("msg_id_prefix", good.CommReferrableState.MessageIdPrefix);
            census.Integer("category", (long)good.Type);
            census.Hex("arch", good.ArchetypeId.Value);
            census.Hex("ship_good", good.ShipArchetypeId.Value);
            census.Real("price", good.Price);
            census.Real("good_buy_price", good.GoodBuyPrice);
            census.Real("bad_buy_price", good.BadBuyPrice);
            census.Real("good_sell_price", good.GoodSellPrice);
            census.Real("bad_sell_price", good.BadSellPrice);
            census.Flag("combinable", good.MultiCount);
            census.Text("shop_archetype", good.ShopArchetype.Value);
            census.Text("item_icon", good.ItemIcon.Value);
            census.Text("material_library", good.MaterialLibrary.Value);
            census.Text("hp_child", good.ChildHardpoint);
            census.Text("attachment_archetype", good.AttachmentArchetype.Value);
            census.Integer("ids_name", good.IdsName);
            census.Integer("ids_info", good.IdsInfo);
            census.Hex("hull", good.HullGoodId.Value);
            CommonCensus.WriteEquipmentList(census, "loadout", good.Loadout.Equip);
            CommonCensus.WriteEquipmentList(census, "addon_mid", good.AddonsMid);
            CommonCensus.WriteEquipmentList(census, "addon_high", good.AddonsHigh);
            census.Hex("free_ammo_arch", good.FreeAmmoArchetype.Value);
            census.Integer("free_ammo_count", good.FreeAmmoCount);
        }
        {
            using CensusScope scope = new(census, "good");
            census.Integer("count", index);
        }

        CommonCensus.WriteGoodMap(census, "good_by_id", goods.ById);
        CommonCensus.WriteGoodMap(census, "good_by_archetype", goods.ByArchetype);
    }

    internal static void WriteRoom(CensusWriter census, RoomData room)
    {
        room.Load();

        census.Hex("base", room.BaseId.Value);
        census.Hex("room", room.RoomId.Value);
        census.Text("nickname", room.Nickname);
        census.Text("file", room.IniFile);
        census.Flag("loaded", room.Loaded);
        {
            using CensusScope scope = new(census, "script");
            census.Integer("count", room.AnimationScriptCount);
            for (int scriptIndex = 0; scriptIndex < room.AnimationScriptCount; scriptIndex++)
            {
                using CensusScope element = new(census, $"[{scriptIndex}]");
                census.Text("name", room.AnimationScripts[scriptIndex]);
                census.Flag("loops", room.AnimationLoops[scriptIndex]);
            }
        }
        census.Text("goodscart_script", room.GoodscartScript);
        census.Hex("goodscart", room.GoodscartPriority);
        census.Hex("music", room.Music.GetId());
        census.Hex("ambient_sound", room.AmbientSound.GetId());
        census.Flag("music_looped", room.MusicLooped);
        census.Flag("ambient_sound_looped", room.AmbientSoundLooped);
        census.Vector("ambient_color", room.AmbientColor);
        census.Flag("has_shadow_source", room.HasShadowSource);
        census.Flag("has_glare_source", room.HasGlareSource);
        census.Flag("glare_source_directional", room.GlareSourceDirectional);
        census.Vector("glare_source_position", room.GlareSourcePosition);
        census.Vector("glare_source_direction", room.GlareSourceDirection);

        {
            using CensusScope scope = new(census, "camera");
            census.Integer("count", room.Cameras.Count());
            for (int cameraIndex = 0; cameraIndex < room.Cameras.Count(); cameraIndex++)
            {
                RoomCameraInfo camera = room.Cameras[cameraIndex];
                using CensusScope element = new(census, $"[{cameraIndex}]");
                census.Text("name", camera.Name);
                census.Csys("csys", camera.Csys);
                census.Real("fov", camera.Fov);
                census.Real("znear", camera.NearPlane);
                census.Real("zfar", camera.FarPlane);
            }
        }
        {
            using CensusScope scope = new(census, "light");
            census.Integer("count", room.Lights.Count());
            for (int lightIndex = 0; lightIndex < room.Lights.Count(); lightIndex++)
            {
                RoomLightInfo light = room.Lights[lightIndex];
                using CensusScope element = new(census, $"[{lightIndex}]");
                census.Csys("csys", light.Csys);
                census.Vector("dir", light.Direction);
                census.Text("d3d_light", string.Join(" ", CommonCensus.D3dLightWords(light.D3dLight).Select(word => $"{word:x8}")));
                census.Integer("light_group", light.LightGroup);
            }
        }
        {
            using CensusScope scope = new(census, "prop");
            census.Integer("count", room.Props.Count());
            for (int propIndex = 0; propIndex < room.Props.Count(); propIndex++)
            {
                RoomPropInfo roomProp = room.Props[propIndex];
                using CensusScope element = new(census, $"[{propIndex}]");
                census.Text("template", roomProp.TemplateName);
                census.Text("name", roomProp.Name);
                census.Integer("category", (int)roomProp.Category);
                census.Csys("csys", roomProp.Csys);
                census.Flag("thorn_flag2", roomProp.LitAmbient);
                census.Flag("thorn_flag4", roomProp.LitDynamic);
                census.Flag("fog", roomProp.Fog);
                census.Flag("hardpoint", roomProp.Hardpoint);
                census.Integer("light_group", roomProp.LightGroup);
                census.Integer("sort_group", roomProp.SortGroup);
                census.Hex("render_type", (uint)roomProp.RenderType);
                census.Text("loadout", roomProp.Loadout);
                census.Hex("priority", roomProp.Priority);
                census.Flag("running_lights", roomProp.RunningLights);
            }
        }
        {
            using CensusScope scope = new(census, "setpoint");
            census.Integer("count", room.Setpoints.Count());
            for (int setpointIndex = 0; setpointIndex < room.Setpoints.Count(); setpointIndex++)
            {
                SetpointInfo setpoint = room.Setpoints[setpointIndex];
                using CensusScope element = new(census, $"[{setpointIndex}]");
                census.Text("name", setpoint.Name);
                census.Csys("csys", setpoint.Csys);
                SetpointProperties properties = setpoint.Properties;
                census.Flag("valid", properties.Valid);
                census.Flag("special", properties.Special);
                census.Integer("occupancy", (int)properties.Occupancy);
                census.Text("role", properties.Role);
                census.Integer("zone", properties.Zone);
                census.Text("segment", properties.Segment);
                census.Integer("posture", (int)properties.Posture);
            }
        }
        {
            using CensusScope scope = new(census, "character_placement");
            census.Integer("count", room.Placements.Count());
            for (int characterPlacementIndex = 0; characterPlacementIndex < room.Placements.Count(); characterPlacementIndex++)
            {
                CharacterPlacementInfo placement = room.Placements[characterPlacementIndex];
                using CensusScope element = new(census, $"[{characterPlacementIndex}]");
                census.Text("name", placement.Name);
                census.Csys("csys", placement.Csys);
                census.Hex("occupancy", (uint)placement.Occupancy);
                census.Integer("posture", (int)placement.Posture);
                census.Text("start_script", placement.StartScript);
            }
        }
        {
            using CensusScope scope = new(census, "ship_placement");
            census.Integer("count", room.ShipPlacements.Count());
            for (int shipPlacementIndex = 0; shipPlacementIndex < room.ShipPlacements.Count(); shipPlacementIndex++)
            {
                ShipPlacementInfo placement = room.ShipPlacements[shipPlacementIndex];
                using CensusScope element = new(census, $"[{shipPlacementIndex}]");
                census.Text("name", placement.SetpointName);
                census.Csys("csys", placement.Csys);
                census.Flag("player", placement.Player);
                census.Flag("for_sale", placement.ForSale);
                census.Text("landing_script", placement.LandingScript);
                census.Text("launching_script", placement.LaunchingScript);
            }
        }
        {
            using CensusScope scope = new(census, "hotspot");
            census.Integer("count", room.Hotspots.Count());
            for (int hotspotIndex = 0; hotspotIndex < room.Hotspots.Count(); hotspotIndex++)
            {
                RoomButtonInfo hotspot = room.Hotspots[hotspotIndex];
                using CensusScope element = new(census, $"[{hotspotIndex}]");
                census.Text("name", hotspot.Name);
                census.Text("room_switch", hotspot.RoomSwitch);
                census.Text("virtual_room", hotspot.VirtualRoom);
                census.Text("set_virtual_room", hotspot.SetVirtualRoom);
                census.Integer("behavior", (int)hotspot.Behavior);
                census.Hex("state_read", hotspot.StateRead);
                for (int transitionIndex = 0; transitionIndex < 4; transitionIndex++)
                {
                    string key = $"state_transition[{transitionIndex}]";
                    census.Text(key, hotspot.StateTransitions[transitionIndex]);
                }
            }
        }
        {
            using CensusScope scope = new(census, "flashlight_set");
            census.Integer("count", room.FlashlightSets.Count());
            for (int flashlightSetIndex = 0; flashlightSetIndex < room.FlashlightSets.Count(); flashlightSetIndex++)
            {
                FlashLightSetInfo set = room.FlashlightSets[flashlightSetIndex];
                using CensusScope element = new(census, $"[{flashlightSetIndex}]");
                census.Vector("color", set.Color);
                census.Real("scale", set.Scale);
                census.Real("gap", set.Gap);
                census.Real("blink", set.Blink);
                census.Real("end_pause", set.EndPause);
                census.Integer("kind", set.Kind);
                census.Integer("point_count", set.PointCount);
                census.Integer("line_lights", set.LineLights);
                for (int pointIndex = 0; pointIndex < set.PointCount && pointIndex < FlashLightSetInfo.MaxPoints; pointIndex++)
                {
                    using CensusScope point = new(census, $"point[{pointIndex}]");
                    census.Text("hardpoint", set.Hardpoints[pointIndex]);
                    census.Text("setpoint", set.Setpoints[pointIndex]);
                }
            }
        }
        {
            using CensusScope scope = new(census, "ambient_script");
            census.Integer("count", room.AmbientScripts.Count());
            for (int ambientScriptIndex = 0; ambientScriptIndex < room.AmbientScripts.Count(); ambientScriptIndex++)
            {
                AmbientScriptInfo script = room.AmbientScripts[ambientScriptIndex];
                using CensusScope element = new(census, $"[{ambientScriptIndex}]");
                census.Integer("type", (long)script.Type);
                census.Text("name", script.Name);
                census.Hex("priority", script.Priority);
            }
        }
        census.Text("camera_name", room.CameraName);
    }

    internal static void WriteBases(CensusWriter census)
    {
        census.Section("common.base");
        BaseDataList bases = BaseDataList.Required;
        int index = 0;
        foreach (BaseData? @base in bases.Bases)
        {
            using CensusScope scope = new(census, $"base[{index++}]");
            census.Hex("id", @base.BaseId.Value);
            census.Hex("start_location", @base.StartLocation.Value);
            census.Real("price_variance", @base.PriceVariance);
            census.Real("ship_repair_cost", @base.ShipRepairCost);
            {
                using CensusScope market = new(census, "market");
                census.Integer("count", @base.Market.Count);
                foreach ((GoodId id, MarketGoodInfo good) in @base.Market)
                {
                    using CensusScope element = new(census, $"0x{id:x8}");
                    census.Hex("good", good.GoodId.Value);
                    census.Real("price", good.Price);
                    census.Integer("min", good.Minimum);
                    census.Integer("stock", good.Stock);
                    census.Integer("trans_type", (long)good.Transaction);
                    census.Real("rep", good.RequiredLevel);
                    census.Real("rank", good.RequiredReputation);
                }
            }
            using CensusScope rooms = new(census, "room");
            census.Integer("count", @base.RoomDataList.Count);
            int roomIndex = 0;
            foreach (RoomData? room in @base.RoomDataList)
            {
                using CensusScope element = new(census, $"[{roomIndex++}]");
                CommonCensus.WriteRoom(census, room);
            }
        }
        {
            using CensusScope scope = new(census, "base");
            census.Integer("count", index);
        }

        using CensusScope roomMapScope = new(census, "room_map");
        census.Integer("count", bases.RoomMap.Count);
        foreach ((RoomId id, RoomData room) in bases.RoomMap)
        {
            string key = $"0x{id:x8}";
            census.Hex(key, room.BaseId.Value);
        }
    }

    internal static void WriteZone(CensusWriter census, Universe.Zone zone)
    {
        census.Hex("id", zone.GetId());
        census.Hex("system", zone.GetSystem().Value);
        census.Vector("pos", zone.GetPosition());
        census.Matrix("orient", zone.GetOrientation());
        census.Integer("shape", (long)zone.GetShape());
        census.Hex("properties", (uint)zone.GetProperties());
        census.Flag("has_fog", zone.HasFog());
        census.Vector("fog_color", zone.GetFogColor());
        census.Vector("size", zone.GetSize());
        census.Real("radius", zone.GetRadius());
        census.Real("edge_fraction", zone.GetEdgeFraction());
        census.Flag("changes_flight", zone.ChangesFlight());
        census.Real("drag_modifier", zone.GetDragModifier());
        census.Real("damage", zone.GetDamage());
        census.Real("interference", zone.GetInterference());
        {
            WeightedVector<ReputationGroupId>? population = zone.GetPopulation();
            using CensusScope scope = new(census, "population");
            census.Integer("count", population != null ? population.Count : -1);
            if (population != null)
            {
                for (int populationIndex = 0; populationIndex < population.Count; populationIndex++)
                {
                    using CensusScope element = new(census, $"[{(uint)populationIndex}]");
                    census.Hex("value", population[populationIndex].value.Value);
                    census.Real("weight", population[populationIndex].weight);
                }
            }
        }
        census.Flag("path_label", zone.HasPathLabel());
        census.Hex("music", zone.GetMusic().GetId());
        CacheString spacedust = new();
        int maxParticles = 0;
        bool hasSpacedust = zone.GetSpacedust(ref spacedust, ref maxParticles);
        census.Flag("has_spacedust", hasSpacedust);
        census.Text("spacedust", spacedust);
        census.Integer("spacedust_maxparticles", maxParticles);
        census.Integer("visit", (byte)zone.GetVisit());
        census.Integer("ids_name", zone.GetName());
        census.Integer("ids_info", zone.GetIdsInfo());
    }

    internal static void WriteUniverse(CensusWriter census)
    {
        census.Section("common.universe");
        int systemCount = 0;
        for (Universe.StarSystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            systemCount++;
            using CensusScope scope = new(census, $"system 0x{system.GetId():x8}");
            census.Text("nickname", system.GetNickname());
            census.Text("msg_id_prefix", system.GetMessageIdPrefix());
            census.Integer("strid_name", system.GetName());
            census.Integer("ids_info", system.GetIdsInfo());
            census.Text("file", system.GetFile());
            census.Vector("pos", system.GetPosition());
            census.Integer("visit", (byte)system.GetVisit());
            census.Real("nav_map_scale", system.GetNavMapScale());
            census.Hex("music", system.GetMusic());
            {
                using CensusScope list = new(census, "connection");
                int count = system.GetConnectionCount();
                census.Integer("count", count);
                for (int connectionIndex = 0; connectionIndex < count; connectionIndex++)
                {
                    Universe.StarSystem.Connection connection = new();
                    connection.Zero();
                    system.GetConnection(connectionIndex, connection);
                    using CensusScope element = new(census, $"[{connectionIndex}]");
                    census.Hex("system", connection.DestinationSystem.Value);
                    census.Hex("destination", connection.GateNickname.GetId());
                    census.Hex("gate", connection.Gate.Value);
                    census.Vector("pos", connection.Position);
                    census.Integer("visit", (byte)connection.Visit);
                    census.Integer("type", (long)connection.Type);
                }
            }
            {
                using CensusScope list = new(census, "zone");
                List<Universe.StarSystem.ZoneEntry>? zones = system.GetZones();
                census.Integer("count", zones != null ? zones.Count : 0);
                if (zones != null)
                {
                    int index = 0;
                    foreach (Universe.StarSystem.ZoneEntry zone in zones)
                    {
                        using CensusScope element = new(census, $"[{index++}]");
                        CommonCensus.WriteZone(census, zone.Zone);
                    }
                }
            }
            {
                using CensusScope list = new(census, "object");
                uint count = system.GetObjectCount();
                census.Integer("count", count);
                for (uint objectIndex = 0; objectIndex < count; objectIndex++)
                {
                    Universe.StarSystem.SystemObject @object = new();
                    if (!system.GetObject((int)objectIndex, @object))
                    {
                        continue;
                    }
                    using CensusScope element = new(census, $"[{objectIndex}]");
                    census.Text("nickname", @object.Nickname);
                    census.Vector("pos", @object.Position);
                    census.Hex("arch", @object.ArchetypeId.Value);
                    census.Integer("ids_name", @object.IdsName);
                    census.Integer("ids_info", @object.IdsInfo);
                    census.Text("reputation", @object.Reputation);
                    census.Hex("dock_with", @object.DockWith.Value);
                    census.Hex("goto_system", @object.GotoSystem.Value);
                    census.Hex("base", @object.BaseId.Value);
                    census.Text("next_ring", @object.NextRing);
                    census.Text("prev_ring", @object.PreviousRing);
                    census.Integer("visit", (byte)@object.Visit);
                }
            }
        }
        {
            using CensusScope scope = new(census, "system");
            census.Integer("count", systemCount);
            census.Integer("num_systems", Universe.GetSystemCount());
        }

        int baseCount = 0;
        for (Universe.Base? @base = Universe.GetFirstBase(); @base != null; @base = Universe.GetNextBase())
        {
            baseCount++;
            using CensusScope scope = new(census, $"base 0x{(@base.GetId()):x8}");
            census.Text("nickname", @base.GetNickname());
            census.Integer("strid_name", @base.GetName());
            census.Text("file", @base.GetFile());
            census.Hex("system", @base.GetSystem().Value);
            census.Text("bgcs_base_run_by", @base.GetBaseRunBy());
            census.Hex("ship_sml_01", @base.GetSmallShip1().Value);
            census.Hex("ship_sml_02", @base.GetSmallShip2().Value);
            census.Hex("ship_sml_03", @base.GetSmallShip3().Value);
            census.Hex("ship_mdm_01", @base.GetMediumShip1().Value);
            census.Hex("ship_mdm_02", @base.GetMediumShip2().Value);
            census.Hex("ship_mdm_03", @base.GetMediumShip3().Value);
            census.Hex("ship_lrg_01", @base.GetLargeShip1().Value);
            census.Hex("ship_lrg_02", @base.GetLargeShip2().Value);
            census.Hex("ship_lrg_03", @base.GetLargeShip3().Value);
            census.Hex("terrain_tiny", @base.GetTerrainTiny().Value);
            census.Hex("terrain_sml", @base.GetTerrainSmall().Value);
            census.Hex("terrain_mdm", @base.GetTerrainMedium().Value);
            census.Hex("terrain_lrg", @base.GetTerrainLarge().Value);
            census.Hex("terrain_dyna_01", @base.GetTerrainDynamic1().Value);
            census.Hex("terrain_dyna_02", @base.GetTerrainDynamic2().Value);
            census.Flag("autosave_forbidden", @base.IsAutosaveForbidden());
            census.Hex("space_object", @base.GetSpaceObject().Value);
            census.Integer("visit", (byte)@base.GetVisit());
        }
        using CensusScope baseCountScope = new(census, "base");
        census.Integer("count", baseCount);
        census.Integer("num_bases", Universe.GetBaseCount());
    }

    internal class GroupCollector : Reputation.GroupCallback
    {
        public override bool Process(ReputationGroupId group)
        {
            Groups.Add(group);
            return true;
        }

        public List<ReputationGroupId> Groups = [];
    }

    internal static void WriteReputation(CensusWriter census)
    {
        census.Section("common.reputation");

        CommonCensus.GroupCollector collect = new();
        Reputation.Enumerate(collect);
        foreach (ReputationGroupId group in collect.Groups)
        {
            using CensusScope scope = new(census, $"group 0x{group:x8}");
            string nickname = "";
            Reputation.GetNickname(ref nickname, group);
            census.Text("nickname", nickname);
            census.Integer("ids_name", Reputation.GetName(group));
            census.Integer("ids_short_name", Reputation.GetShortName(group));
            census.Integer("ids_info", Reputation.GetInfoCard(group));
            census.Flag("story_faction", Reputation.IsStoryFaction(group));

            SortedDictionary<ReputationGroupId, float>? feelings = Reputation.GroupFeelings(group);
            using CensusScope list = new(census, "rep");
            census.Integer("count", feelings != null ? feelings.Count : -1);
            if (feelings != null)
            {
                foreach ((ReputationGroupId other, float feeling) in feelings)
                {
                    census.Real($"0x{other:x8}", feeling);
                }
            }
        }
        using CensusScope groupCountScope = new(census, "group");
        census.Integer("count", collect.Groups.Count);
        census.Integer("group_count", Reputation.GroupCount());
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

    internal static readonly string?[] s_bodyPartKeys = ["body", "head", "left_hand", "right_hand"];

    internal static void WriteCostumes(CensusWriter census)
    {
        census.Section("common.costume");
        CostumeDescriptions? costumes = CostumeDescriptions.Get();
        if (costumes == null)
        {
            census.Flag("costumes.loaded", false);
            return;
        }

        CommonCensus.WriteStringList(census, "animation", costumes.Animations);
        CommonCensus.WriteStringList(census, "preload", costumes.Preloads);
        {
            using CensusScope scope = new(census, "switch_table");
            census.Integer("count", costumes.SwitchTables.Count);
            int index = 0;
            foreach (DetailSwitchTable table in costumes.SwitchTables)
            {
                using CensusScope element = new(census, $"[{index++}]");
                census.Real("fov", table.Fov);
                census.Integer("entries", table.Table.Count);
                for (int entryIndex = 0; entryIndex < table.Table.Count; entryIndex++)
                {
                    using CensusScope entry = new(census, $"entry[{(uint)entryIndex}]");
                    census.Real("distance", table.Table[entryIndex].distance);
                    census.Real("value", table.Table[entryIndex].value);
                }
            }
        }

        for (int type = 0; type < CostumeDescription.PartCount; type++)
        {
            using CensusScope scope = new(census, $"bodypart.{CommonCensus.s_bodyPartKeys[type]}");
            census.Integer("count", costumes.Bodyparts[type].Count);
            foreach ((uint id, Bodypart part) in costumes.Bodyparts[type])
            {
                using CensusScope element = new(census, $"0x{id:x8}");
                census.Hex("id", part.Id);
                census.Text("mesh", part.Mesh);
                census.Integer("gender", (int)part.Gender);
                census.Integer("switch_table", CommonCensus.IndexIn(costumes.SwitchTables, part.SwitchTable));
            }
        }
        {
            using CensusScope scope = new(census, "accessory");
            census.Integer("count", costumes.Accessories.Count);
            foreach ((uint id, AccessoryDescription item) in costumes.Accessories)
            {
                using CensusScope element = new(census, $"0x{id:x8}");
                census.Hex("id", item.Id);
                census.Text("mesh", item.Mesh);
                census.Text("hardpoint", item.AccessoryHardpoint);
                census.Text("body_hardpoint", item.CharacterHardpoint);
                CommonCensus.WriteStringList(census, "material", item.Materials);
            }
        }
        {
            using CensusScope scope = new(census, "costume");
            census.Integer("count", costumes.Costumes.Count);
            foreach ((uint id, CostumeDescription item) in costumes.Costumes)
            {
                using CensusScope element = new(census, $"0x{id:x8}");
                census.Hex("id", item.Id);
                census.Integer("gender", (int)item.Gender);
                for (int type = 0; type < CostumeDescription.PartCount; type++)
                {
                    census.Hex(CommonCensus.s_bodyPartKeys[type], item.Parts[type] is { } part ? part.Id : 0);
                }
                census.Integer("accessories", item.AccessoryCount);
                for (int accessoryIndex = 0; accessoryIndex < item.AccessoryCount && accessoryIndex < Costume.MaxAccessories; accessoryIndex++)
                {
                    string key = $"accessory[{accessoryIndex}]";
                    census.Hex(key, item.Accessories[accessoryIndex] is { } accessory ? accessory.Id : 0);
                }
            }
        }
    }

    internal static void WriteNewCharacters(CensusWriter census)
    {
        census.Section("common.newchar");

        SortedSet<uint> packages = [];
        SortedSet<uint> pilots = [];
        SortedSet<BaseId> bases = [];
        IReadOnlyCollection<NewCharacterOptions.Faction> factions = NewCharacterOptions.TheDatabase.Factions;
        foreach (NewCharacterOptions.Faction faction in factions)
        {
            using CensusScope scope = new(census, $"faction 0x{faction.Id:x8}");
            census.Hex("id", faction.Id);
            census.Text("nickname", faction.ReputationGroup);
            CommonCensus.WriteIds(census, "base", faction.Bases.Select(@base => @base.Value));
            CommonCensus.WriteIds(census, "package", faction.Packages);
            CommonCensus.WriteIds(census, "pilot", faction.Pilots);
            packages.UnionWith(faction.Packages);
            pilots.UnionWith(faction.Pilots);
            bases.UnionWith(faction.Bases);
        }
        {
            using CensusScope scope = new(census, "faction");
            census.Integer("count", factions.Count);
        }

        foreach (uint id in packages)
        {
            NewCharacterOptions.Package? package = NewCharacterOptions.TheDatabase.FindPackage(id);
            using CensusScope scope = new(census, $"package 0x{id:x8}");
            census.Flag("found", package != null);
            if (package != null)
            {
                census.Integer("strid_desc", package.DescriptionStringId);
                census.Text("ship", package.Ship);
                census.Text("loadout", package.Loadout);
                census.Integer("money", package.Money);
            }
        }
        foreach (uint id in pilots)
        {
            NewCharacterOptions.Pilot? pilot = NewCharacterOptions.TheDatabase.FindPilot(id);
            using CensusScope scope = new(census, $"pilot 0x{id:x8}");
            census.Flag("found", pilot != null);
            if (pilot != null)
            {
                census.Text("body", pilot.BaseCostume);
                CommonCensus.WriteStringList(census, "body_anim", pilot.BodyAnims);
                census.Text("comm", pilot.CommCostume);
                CommonCensus.WriteStringList(census, "comm_anim", pilot.CommAnims);
                census.Text("voice", pilot.Voice);
            }
        }
        foreach (BaseId id in bases)
        {
            NewCharacterOptions.Base? @base = NewCharacterOptions.TheDatabase.FindBase(id);
            using CensusScope scope = new(census, $"base 0x{id:x8}");
            census.Flag("found", @base != null);
            if (@base != null)
            {
                census.Text("nickname", @base.Nickname);
            }
        }
    }

    internal static void WritePetals(CensusWriter census)
    {
        census.Section("common.petal");
        PetalInterfaceDatabase petals = PetalDatabase.Get();
        for (PetalCategory category = PetalCategory.Room; category <= PetalCategory.Prop; category++)
        {
            SortedDictionary<uint, PetalInterfaceDatabase.PetalRecord> records = petals.GetRecords(category);
            using CensusScope scope = new(census, $"petal[{(int)category}]");
            census.Integer("count", records.Count);
            foreach ((uint id, PetalInterfaceDatabase.PetalRecord record) in records)
            {
                using CensusScope element = new(census, $"0x{id:x8}");
                census.Text("name", record.Name);
                List<CacheString> hardpoints = [];
                foreach (UniqueCacheString hardpoint in record.Hardpoints)
                {
                    hardpoints.Add(hardpoint);
                }
                CommonCensus.WriteStrings(census, "hardpoint", hardpoints);
            }
        }
    }

    internal static void WriteStateGraphs(CensusWriter census)
    {
        census.Section("common.state_graph");
        int count = 0;
        for (;; count++)
        {
            BehaviorStateGraph? graph = StateGraphs.FindStateGraph(count);
            if (graph == null)
            {
                break;
            }
            using CensusScope scope = new(census, $"state_graph[{count}]");
            census.Integer("id", graph.Id);
            census.Integer("escort", (long)graph.Kind);
            census.Text("name", graph.Name);
            for (int fromState = 0; fromState < Ai.BehaviorTypes.Count; fromState++)
            {
                for (int toState = 0; toState < Ai.BehaviorTypes.Count; toState++)
                {
                    if (graph.Weights[fromState][toState] != 0.0f)
                    {
                        string key = $"weight[{fromState}][{toState}]";
                        census.Real(key, graph.Weights[fromState][toState]);
                    }
                }
            }
        }
        using CensusScope countScope = new(census, "state_graph");
        census.Integer("count", count);
    }

    internal static void WriteWeaponModifiersAndConstants(CensusWriter census)
    {
        census.Section("common.weapon_mod");
        SortedDictionary<uint, SortedDictionary<uint, float>> modifiers = WeaponModifierDatabase.CensusWeaponModifiers();
        foreach ((uint weapon, SortedDictionary<uint, float> shields) in modifiers)
        {
            using CensusScope scope = new(census, $"weapon_type 0x{weapon:x8}");
            census.Integer("count", shields.Count);
            foreach ((uint shield, float modifier) in shields)
            {
                string key = $"shield 0x{shield:x8}";
                census.Real(key, modifier);
            }
        }
        {
            using CensusScope scope = new(census, "weapon_type");
            census.Integer("count", modifiers.Count);
        }

        census.Section("common.constants");
        GameConstants.WriteCensus(census);
    }
}
