
namespace Liberty.Client;
using static Liberty.Client.HUDCamera_cpp;

public partial class HUDCamera
{
    public HUDCamera()
    {
        unknownFC = false;
        unknownFE = true;
    }

    public override string? get_name()
    {
        return "HUDCamera";
    }

    public override void set_target(IObjRW? @object)
    {
        target.CopyFrom(@object);
        GameObject? ship = (GameObject?)target.get();
        HUD_SetTarget(ship != null && ship.kind == (int)OBJDB_SHIP ? ship : null);
    }

    public override void set_view_pane(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        base.set_view_pane(pane);
        HUD_SetPane(pane);
    }

    public override bool activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        HUD_SetButtonsShown(true);
        KeyMap_ActivateMap("IDR_COCKPIT");
        int[] events = { USER_RADIO, USER_X_ROTATE, USER_X_UNROTATE, USER_Y_ROTATE, USER_Y_UNROTATE, USER_Z_ROTATE,
            USER_Z_UNROTATE, USER_FIRE_WEAPONS, USER_TURN_SHIP };
        foreach (int @event in events)
            ((Event.Handler)this).add(@event);
        return base.activate(pane);
    }

    public override void deactivate()
    {
        KeyMap_DeactivateMap("IDR_COCKPIT");
        HUD_SetButtonsShown(false);
        base.deactivate();
    }

    public override void update(float dt)
    {
        CShip? ship = CShip.cast((GameObject?)target.get());
        if (ship != null)
        {
            if (ship.is_control_excluded(CEqObj.EXCLUDE_PLAYER))
            {
                if (!Timing_IsSuspended())
                {
                    Mouse_SetEnabled(false);
                    if (!Letterbox_IsOn())
                        Letterbox_Set(1.0f, 3.0f);
                }
            }
            else
            {
                Mouse_SetEnabled(true);
                if (Letterbox_IsOn())
                    Letterbox_Set(0.0f, 3.0f);
            }
        }

        if (firing && (ship == null || !KeyMap_IsCmdKeyDown(USER_FIRE_WEAPONS) || ship.is_control_excluded(CEqObj.EXCLUDE_PLAYER) ||
            neuroNetDialogOpen))
            firing = false;

        Vector aim = targetableObjects!.get_aim();
        if (ship != null)
        {
            CEquipTraverser traverser = new CEquipTraverser((int)CEquip.GUN_TYPE);
            for (CEGun? gun = CEGun.cast(ship.equipManager.Traverse(traverser)); gun != null;
                gun = CEGun.cast(ship.equipManager.Traverse(traverser)))
                gun.SetTargetPoint(aim);
        }

        if (firing)
        {
            Win3D_Broadcast(FIRING_COMMAND, 0, 0);
            if (firingStarted)
            {
                firingStarted = false;
                target.get()!.fire_weapons(default, 0, aim, (int)clientID);
            }
            else
            {
                global::System.Span<ushort> guns = stackalloc ushort[32];
                uint count = 0;
                CEquipTraverser traverser = new CEquipTraverser((int)CEquip.GUN_TYPE);
                for (CEGun? gun = CEGun.cast(ship!.equipManager.Traverse(traverser)); gun != null;
                    gun = CEGun.cast(ship.equipManager.Traverse(traverser)))
                {
                    if (count < 32 && gun.MunitionArch()!.seeker == Archetype.Munition.SeekerType.None && gun.IsActive())
                        guns[(int)count++] = gun.GetID();
                }
                if (count != 0)
                    target.get()!.fire_weapons(guns, count, aim, (int)clientID);
            }
        }

        UpdateVisited();
        HUD_Warnings_Update(dt);

        Vector look = lookKeysPositive + lookKeysNegative;
        if (fast_length(look - lastKeys) > 0.5f)
            lookRamp = 0.0f;
        lastKeys = look;
        look.X = 1.0f < look.X ? 1.0f : look.X < -1.0f ? -1.0f : look.X;
        look.Y = 1.0f < look.Y ? 1.0f : look.Y < -1.0f ? -1.0f : look.Y;
        look.Z = 1.0f < look.Z ? 1.0f : look.Z < -1.0f ? -1.0f : look.Z;
        if (look.MagnitudeSquared() < 0.01)
            lookRamp = 0.0f;
        else
        {
            float ramp = lookRamp + LOOK_RAMP_RATE * dt;
            lookRamp = 1.0f < ramp ? 1.0f : ramp;
        }

        if ((global::Liberty.Platform.Keyboard.GetKeyState(VK_SHIFT) & 0x8000) != 0)
        {
            IObjRW? other = null;
            target.get()!.get_target(ref other);
            if (other != null)
            {
                Vector direction = other.get_position() - target.get()!.get_position();
                direction.Normalize();
                Vector back = -target.get()!.get_orientation().GetK();
                float scale = (float)((1.0 - global::System.MathF.Pow(Vector.Dot(back, direction), LOOK_TARGET_EXPONENT)) * 1.5);
                look *= 1.0f < scale ? 1.0f : scale < 0.1f ? 0.1f : scale;
            }
        }
        else
            look *= lookRamp;

        if (!look.Equal(lastLook, 0.001f))
        {
            HUD_SetDirection(-look.Y, -look.X, -look.Z);
            lastLook = look;
        }
        base.update(dt);
    }

    public virtual bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable())
            return false;

        ShipKeyCommand command = new ShipKeyCommand();
        switch (@event)
        {
            case USER_RADIO:
                command.@event = @event;
                break;
            case USER_X_ROTATE:
                lookKeysPositive.X = KeyMap_GetState()!.down ? 1.0f : 0.0f;
                break;
            case USER_X_UNROTATE:
                lookKeysNegative.X = KeyMap_GetState()!.down ? -1.0f : 0.0f;
                break;
            case USER_Y_ROTATE:
                lookKeysPositive.Y = KeyMap_GetState()!.down ? 1.0f : 0.0f;
                break;
            case USER_Y_UNROTATE:
                lookKeysNegative.Y = KeyMap_GetState()!.down ? -1.0f : 0.0f;
                break;
            case USER_Z_ROTATE:
                lookKeysPositive.Z = KeyMap_GetState()!.down ? 1.0f : 0.0f;
                break;
            case USER_Z_UNROTATE:
                lookKeysNegative.Z = KeyMap_GetState()!.down ? -1.0f : 0.0f;
                break;
            case USER_FIRE_WEAPONS:
                if (!Mouse_IsArrowCursor())
                {
                    firing = KeyMap_GetState()!.down;
                    firingStarted = true;
                }
                break;
            case USER_TURN_SHIP:
                HUD_ToggleHidden();
                break;
            default:
                return false;
        }

        if (command.@event == 0)
            return false;
        GameObject? @object = (GameObject?)target.get();
        Ship? ship = @object != null && @object.kind == (int)OBJDB_SHIP ? (Ship)@object : null;
        if (ship == null)
            return false;
        ship.key_command(command);
        return true;
    }

    public override int filter_key_command(ShipKeyCommand? command)
    {
        if (!neuroNetDialogOpen && HUD_KeyCommand(command))
            return 1;
        return 0;
    }

    public override int handle_key_event(global::System.ReadOnlySpan<int> @event)
    {
        if (neuroNetDialogOpen)
            return 0;
        return HUD_KeyEvent(@event) ? 1 : 0;
    }

    public override void render(uint flags, uint unknown)
    {
        if (target.get() != null && GetConfigOption((int)CONFIG_INTERFACE) != 0 && GetConfigOption((int)CONFIG_HUD) != 0)
        {
            glCamera(this);
            HUD_Render(this, (float)Timing_GetDelta());
        }
    }

    public void update_shake()
    {
        if (cameraShake > 0.0f)
        {
            cameraShake -= SHAKE_DECAY;
            if (cameraShake < 0.0001f)
                cameraShake = 0.0f;
        }

        Ship? ship = (Ship?)(GameObject?)target.get();
        if (ship != null)
        {
            if (ship.hullHit)
            {
                cameraShake = HULL_HIT_SHAKE;
                ship.hullHit = false;
            }
            if (ship.shieldHit)
            {
                cameraShake = cameraShake < SHIELD_HIT_SHAKE ? SHIELD_HIT_SHAKE : cameraShake;
                ship.shieldHit = false;
            }
            if (ship.jumpState != 0 && ship.jumpEffect != null)
            {
                float jumpShake = ship.jumpEffect.get_shake();
                cameraShake = cameraShake < jumpShake ? jumpShake : cameraShake;
            }
        }
    }

    public void shake(ref Matrix3 orientation)
    {
        update_shake();
        if (cameraShake > 0.0f)
        {
            orientation.YRotateLeft(RandRange(-cameraShake, cameraShake));
            orientation.ZRotateLeft(RandRange(-cameraShake, cameraShake));
        }
    }
}

internal static partial class HUDCamera_cpp
{
    internal const int FIRING_COMMAND = 0x3006;
    internal const float SOLAR_QUERY_RANGE = 20000.0f;
    internal const float SOLAR_MIN_RANGE = 10000.0f;
    internal const float SOLAR_SHORT_RANGE = 7000.0f;
    internal const byte SOLAR_SHORT_RANGE_VISIT = 0x10;
    internal const float ZONE_RANGE = 7500.0f;
    internal const byte ZONE_VISITED = 0x29;
    internal const float SHAKE_DECAY = 0.001f;
    internal const float HULL_HIT_SHAKE = 0.02f;
    internal const float SHIELD_HIT_SHAKE = 0.005f;
    internal const float LOOK_RAMP_RATE = 2.0f;
    internal const float LOOK_TARGET_EXPONENT = 2.0f;
    internal static float visitTimer = 0.0f;
    internal static bool firing = false;
    internal static bool firingStarted = false;
    internal static float lookRamp = 0.0f;
    internal static Vector lookKeysPositive = new(0.0f, 0.0f, 0.0f);
    internal static Vector lookKeysNegative = new(0.0f, 0.0f, 0.0f);
    internal static Vector lastKeys = new(0.0f, 0.0f, 0.0f);
    internal static Vector lastLook = new(0.0f, 0.0f, 0.0f);

    internal static void UpdateVisited()
    {
        if (Letterbox_IsOn())
            return;
        visitTimer += (float)Timing_GetDelta();
        if (visitTimer < 1.0f)
            return;
        visitTimer -= 1.0f;

        GameObject? player = Space_GetPlayer();
        if (player == null)
            return;
        Vector position = player.get_position();

        ISpatialPartition? spatial = clientObjDB!.get_spatial(OBJ_SOLARS);
        ISpatialPartition.Result_2048 found = new ISpatialPartition.Result_2048();
        if (spatial!.query(new Geometry.Sphere(position, SOLAR_QUERY_RANGE), found) > 0)
        {
            for (uint i = 0; i < found.size(); i++)
            {
                CSolar? solar = CSolar.cast(((GameObject)found[i]!).CBase_state.cobj);
                byte visit = solar!.GetVisitValue();
                if ((visit & (VISITED_SEEN | VISITED_NEVER)) != 0)
                    continue;
                float radius = solar.get_radius();
                float distance = (solar.get_position() - position).Magnitude() - radius;
                float sevenRadii = radius * 7.0f;
                float range1 = sevenRadii < SOLAR_MIN_RANGE ? SOLAR_MIN_RANGE : sevenRadii;
                if ((visit & SOLAR_SHORT_RANGE_VISIT) != 0)
                    range1 = SOLAR_SHORT_RANGE;
                if (distance < range1)
                    Player_SetVisitedState(solar.get_id(), (byte)(visit | VISITED_SEEN), true);
            }
        }

        ISpatialPartition? tree = Universe.get_system(Player_GetSystem())!.get_zone_tree();
        if (tree != null)
        {
            ISpatialPartition.Result_2048 zones = new ISpatialPartition.Result_2048();
            if (tree.query(new Geometry.Sphere(position, ZONE_RANGE), zones) > 0)
            {
                for (uint i = 0; i < zones.size(); i++)
                {
                    Universe.IZone zone = (Universe.IZone)zones[i]!;
                    byte visit = zone.get_visit();
                    if ((visit & (VISITED_SEEN | VISITED_NEVER)) == 0 && zone.in_zone(position, ZONE_RANGE))
                        Player_SetVisitedState(zone.get_id(), (byte)(visit | ZONE_VISITED), true);
                }
            }
        }

        CShip? ship = CShip.cast(player.CBase_state.cobj);
        float range = defaultScannerRange;
        CEquip? scanner = ship!.equipManager.FindFirst(CEquip.SCANNER_TYPE);
        if (scanner != null)
            range = ((CEScanner)scanner).GetRadarRange();
        for (GameObject? @object = ObjDB_First((int)OBJDB_SHIP); @object != null; @object = @object.next)
        {
            if (@object.get_scanned() || @object == player)
                continue;
            CShip? other = CShip.cast(@object.CBase_state.cobj);
            if (other!.is_cloaked() != 0)
                continue;
            if ((other.get_position() - position).MagnitudeSquared() < range * range)
            {
                @object.set_scanned(true);
                uint affiliation = 0;
                if (Reputation.Vibe.GetAffiliation(other.get_vibe(), ref affiliation, false) == 0)
                {
                    byte state = 0;
                    Player_GetVisitedState(affiliation, ref state);
                    if ((state & VISITED_SEEN) == 0)
                        Player_SetVisitedState(affiliation, (byte)(state | VISITED_FACTION | VISITED_SEEN), true);
                }
            }
        }
    }
}
