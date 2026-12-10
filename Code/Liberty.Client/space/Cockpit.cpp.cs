
namespace Liberty.Client;
using static Liberty.Client.Cockpit_cpp;

public partial class FirstPersonCamera
{
    public FirstPersonCamera()
    {
        cockpitPosition = new Vector(0.0f, 0.0f, 0.0f);
        cockpitOrientation = Matrix3.Identity;
        cameraPosition = new Vector(0.0f, 0.0f, 0.0f);
        cameraOrientation = Matrix3.Identity;
        eyePosition = new Vector(0.0f, 0.0f, 0.0f);
        unknown16C = Matrix3.Identity;
        unknownFC = false;
        unknownFD = false;
        setCameraMode = true;
    }

    public void load(string? file)
    {
        using INI_Reader ini = new();
        string mesh = "";
        string materials = "";
        if (!ini.open(file, false))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: cockpit file not found '%s'\n", "Lancer/space/Cockpit.cpp", 187, file);
        }
        while (ini.read_header())
        {
            if (ini.is_header("Cockpit"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("mesh"))
                    {
                        mesh = Text.Fit(ini.get_value_string() ?? "", 260 - 1);
                    }
                    else if (ini.is_value("material_library"))
                    {
                        materials = Text.Fit(ini.get_value_string() ?? "", 260 - 1);
                    }
                }
            }
            else if (ini.is_header("Camera"))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                    "%s(%d) : *** WARNING: header [Camera] is no longer supported, found in file (%s)", "Lancer/space/Cockpit.cpp", 208, file);
            }
        }
        if (mesh.Length != 0)
        {
            cockpit.load(mesh, materials);
        }
        cockpit.set_position(new Vector(0.0f, 0.0f, 0.0f));
        cockpit.update();

        global::System.Runtime.CompilerServices.StrongBox<int> camera = new(-1);
        CompoundInstanceAnalyze(cockpit.instance, FindCamera, camera);
        if (camera.Value != -1)
        {
            cameraOrientation = DALib.Engine.GetOrientation(camera.Value);
            cameraPosition = DALib.Engine.GetPosition(camera.Value);
        }

        CheckAspect(this);
    }

    public override void set_target(IObjRW? @object)
    {
        base.set_target(@object);
        IObjRW? ship = target.get();
        if (ship != null)
        {
            set_transform(ship.get_transform());
            FindCockpit(ship, ref cockpitPosition, ref cockpitOrientation);

            Matrix3 orientation = transform.Orientation * cockpitOrientation;
            Vector position = ship.get_position();
            position += transform.Orientation * cockpitPosition;
            position += orientation * cameraPosition;
            eyePosition = position;
            set_transform(new Transform(orientation, position));
        }
        setCameraMode = true;
    }

    public override bool activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        return base.activate(pane);
    }

    public override void deactivate()
    {
        ((Event.Handler)this).remove_all();
        base.deactivate();
    }

    private static float update_lastSpeed = 0.0f;

    private static float update_sway = 0.0f;

    public override void update(float dt)
    {
        if (TargetShip(target.get()) != null)
        {
            IObjRW? ship = target.get();
            ref readonly Matrix3 orientation = ref ship!.get_orientation();
            Matrix3 frame = orientation * cockpitOrientation;
            Vector position = ship.get_position();
            IBehaviorManager? behavior = GetBehaviorManager(ship);
            if (setCameraMode && behavior != null)
            {
                behavior.set_camera_mode(IBehaviorManager.IBehaviorCameraMode.CAMERA_FIRST_PERSON);
            }
            position += orientation * cockpitPosition;
            eyePosition = position;
            cockpit.set_position(position);
            cockpit.set_orientation(frame);
            cockpit.update();

            Vector velocity = Matrix3.TransposeMultiply(orientation, ship.get_velocity());
            float acceleration = 0.0f;
            if (dt > 0.0)
            {
                acceleration = (velocity.Z - update_lastSpeed) / dt;
            }
            float targetSway = (float)((1.0 - 1.0 / (global::System.MathF.Abs(acceleration) + 1.0)) * cockpitSway);
            if (acceleration < 0.0f)
            {
                targetSway = -targetSway;
            }
            update_lastSpeed = velocity.Z;
            float step = (float)((targetSway - update_sway) * 0.01);
            float limit = (float)(dt * 3.0);
            if (step < -limit)
            {
                step = -limit;
            }
            else if (step > limit)
            {
                step = limit;
            }
            update_sway += step;

            frame = cockpit.get_orientation();
            position = cockpit.get_position() + frame * cameraPosition;

            Vector turn = Matrix3.TransposeMultiply(orientation, ship.get_angular_velocity());
            float angle = turn.Y * cockpitRoll;
            if (angle < -cockpitRollMax)
            {
                angle = -cockpitRollMax;
            }
            else if (angle > cockpitRollMax)
            {
                angle = cockpitRollMax;
            }
            Matrix3 roll = RotateMatrix(new Vector(0.0f, 0.0f, angle));

            Vector pivot = new Vector(0.0f, cockpitPivot, 0.0f);
            Vector offset = cameraPosition - cameraOrientation * pivot;
            Vector eye = roll * (pivot + new Vector(0.0f, 0.0f, -update_sway)) + offset;
            eyePosition = frame * eye + cockpit.get_position();

            if (PerfOptions.FindCallback("cockpit")!.applied < 0.999)
            {
                eyePosition = position;
                frame = frame * cameraOrientation * unknown16C;
            }
            else
            {
                frame = frame * cameraOrientation * unknown16C * roll;
            }
            shake(ref frame);
            set_transform(new Transform(frame, eyePosition));
        }
        base.update(dt);
        setCameraMode = false;
    }

    public override bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable())
        {
            return false;
        }
        return base.handle(@event);
    }

    public void release_cockpit()
    {
        cockpit.release();
    }

    public override int filter_key_command(ShipKeyCommand? command)
    {
        return base.filter_key_command(command);
    }

    public override void render(uint flags, uint unknown)
    {
        if (target.get() == null)
        {
            return;
        }

        render_Own(flags, unknown);
        float shown = PerfOptions.FindCallback("cockpit")!.applied;
        if (shown > 0.999 || GetConfigOption((int)CONFIG_HUD) != 0)
        {
            glClear(GL_DEPTH_BUFFER_BIT);
        }
        draw_stars_first();
        if (shown > 0.999)
        {
            float znear = ZNear;
            float zfar = ZFar;
            set_clip(cockpitZNear, cockpitZFar);
            glCamera(this);
            Ship? player = (Ship?)Space_GetPlayer();
            if (player != null && InJumpTunnel(player))
            {
                EngineLight.disable_all();
                if (player.jumpEffect != null)
                {
                    RGB? ambient = player.jumpEffect.get_ambient();
                    if (ambient != null)
                    {
                        EngineLight.set_ambient(ambient.Value);
                    }
                }
            }
            else
            {
                Vector center = default;
                float radius = cockpit.get_bounding_sphere(ref center);
                bool all = Effect_GetPerfOption() >= 0.999;
                float immersion = 0.0f;
                INebula? zone = player != null ? player.get_zone(ref immersion) : null;
                StarSys_LightObject(center, radius, this, zone, immersion, all);
            }
            ClientDALib.Pipeline!.SetDepthRange(0.75f, 1.0f);
            if (cockpit.is_valid())
            {
                cockpit.draw(this, 0x100);
            }
            ClientDALib.Pipeline!.SetDepthRange(0.0f, 0.75f);
            set_clip(znear, zfar);
        }
        base.render(flags, unknown);
        draw_stars_second();
    }
}

public partial class ThirdPersonCamera
{
    public ThirdPersonCamera()
    {
        cockpitPosition = new Vector(0.0f, 0.0f, 0.0f);
        cockpitOrientation = Matrix3.Identity;
        offset = new Vector(0.0f, 7.0f, 60.0f);
        extraOffset = new Vector(0.0f, 0.0f, 0.0f);
        unknownFC = false;
        unknownFD = false;
        lastSpeed = 0.0f;
        laggedSpeed = 0.0f;
        lag = 0.0f;
        levelCamera = true;
        distancePerSpeed = 0.05f;
        catchUpRate = 40.0f;
        lastView = Matrix3.Identity;
        horizontalTurnAngle = 0.2f;
        verticalTurnUpAngle = 0.1f;
        verticalTurnDownAngle = 0.2f;
        turnLookAheadSlerpAmount = 0.5f;
        up = new Vector(0.0f, 1.0f, 0.0f);
        unknown210 = 0.0f;
        levelRate = 2.0f;
        viewDirection = new Vector(0.0f, 0.0f, -1.0f);
        angularSpeed = 0.0f;
        viewKept = false;
        angularSlerpMultiplier = 2.0f;
        angularAcceleration = MathConstants.Pi / 64;
    }

    public override string? get_name()
    {
        return "ThirdPerson";
    }

    public void load(string? file)
    {
        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: third person cockpit file not found '%s'\n", "Lancer/space/Cockpit.cpp",
                470, file);
        }
        while (ini.read_header())
        {
            if (ini.is_header("ThirdPerson"))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: [ThirdPerson] is obsolete in file %s\n", "Lancer/space/Cockpit.cpp",
                    477, file);
            }
        }

        CheckAspect(this);
    }

    public override bool activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        ((Event.Handler)this).add(USER_TOGGLE_LEVEL_CAMERA);
        return base.activate(pane);
    }

    public override void set_target(IObjRW? @object)
    {
        base.set_target(@object);
        extraOffset = new Vector(0.0f, 0.0f, 0.0f);
        IObjRW? ship = target.get();
        if (ship != null)
        {
            CShip? cship = TargetShip(ship);
            if (cship != null)
            {
                Archetype_Client.CliShip? cli = (Archetype_Client.CliShip?)cship.get_archetype()!.cliObj;
                if (cli != null)
                {
                    angularSlerpMultiplier = cli.cameraAngularSlerpMultiplier;
                    angularAcceleration = cli.cameraAngularAcceleration;
                    horizontalTurnAngle = cli.cameraHorizontalTurnAngle;
                    verticalTurnUpAngle = cli.cameraVerticalTurnUpAngle;
                    verticalTurnDownAngle = cli.cameraVerticalTurnDownAngle;
                    turnLookAheadSlerpAmount = cli.cameraTurnLookAheadSlerpAmount;
                    offset = new Vector(0.0f, cli.cameraOffsetX, cli.cameraOffsetY);
                }
            }

            targetOrientation = ship.get_orientation();
            unknown17C = ship.get_orientation();
            up = targetOrientation.GetJ();
            set_transform(ship.get_transform());
            FindCockpit(ship, ref cockpitPosition, ref cockpitOrientation);

            Transform view = Transform.Identity;
            compute_view(ref view, 0.0f, true);
            eyePosition = view.Translation;
            set_transform(view);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/Cockpit.cpp", 529, "no object linked to third person camera");
        }
        viewKept = true;
    }

    public override void update(float dt)
    {
        if (!viewKept)
        {
            Transform view = Transform.Identity;
            if (compute_view(ref view, dt, false))
            {
                set_transform(view);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/Cockpit.cpp", 545,
                    "third person camera unable to calculate viewer transform, missin linked Ship*");
            }
        }
        base.update(dt);
        viewKept = false;
    }

    public bool compute_view(ref Transform view, float dt, bool reset)
    {
        if (TargetShip(target.get()) == null)
        {
            return false;
        }

        GameObject ship = (GameObject)target.get()!;
        ref readonly Matrix3 orientation = ref ship.get_orientation();
        Matrix3 m = orientation;
        Vector position = ship.get_position();
        float speed = ship.get_velocity().Magnitude();
        IBehaviorManager? behavior = GetBehaviorManager(ship);
        if (reset)
        {
            lastSpeed = speed;
            laggedSpeed = speed;
            lag = 0.0f;
            viewDirection = new Vector(0.0f, 0.0f, -1.0f);
            lastView = ship.get_orientation();
            up = lastView.GetJ();
            if (behavior != null)
            {
                behavior.set_camera_mode(IBehaviorManager.IBehaviorCameraMode.CAMERA_THIRD_PERSON);
                behavior.submit_camera_up(lastView.GetJ());
            }
        }

        float distance = speed * distancePerSpeed;
        float acceleration = dt > 0.00001f ? (speed - lastSpeed) / dt : 0.0f;
        lag += (speed - laggedSpeed) * dt;
        if (lag < 0.0f)
        {
            lag = 0.0f;
        }
        float catchUp = (lag * lag * 0.02f + 1.0f) * catchUpRate;
        if (lag > 0.01 || acceleration > catchUp)
        {
            laggedSpeed += catchUp * dt;
            float most = lag * 0.04f;
            most = most * most * speed + speed;
            if (laggedSpeed > most)
            {
                laggedSpeed = most;
            }
        }
        else
        {
            laggedSpeed = speed;
        }
        distance += lag;
        Vector p = cockpitPosition;
        p += offset + extraOffset + new Vector(0.0f, 0.0f, distance);

        if (levelCamera && behavior != null && behavior.get_camera_level_status())
        {
            if (behavior.get_user_turning_input_state())
            {
                behavior.submit_camera_up(lastView.GetJ());
                Quaternion from = new Quaternion(Upright(m, up));
                Quaternion to = new Quaternion(Upright(m, lastView.GetJ()));
                Matrix3 turned = new Matrix3(Quaternion.Slerp(from, to, dt * levelRate));
                m = turned;
                up = turned.GetJ();
            }
            else
            {
                Vector shipUp = behavior.get_ship_up_direction();
                Ship jumping = (Ship)ship;
                if (InJumpTunnel(jumping) && (shipUp.X != 0.0f || shipUp.Y != 1.0f || shipUp.Z != 0.0f))
                {
                    shipUp = new Vector(0.0f, 1.0f, 0.0f);
                    behavior.set_ship_up_direction(new Vector(0.0f, 1.0f, 0.0f));
                }
                Matrix3 level = Upright(m, shipUp);
                float tilt = Vector.Dot(shipUp, up);
                float agreement = Vector.Dot(level.GetJ(), orientation.GetJ());
                if (tilt > -0.99f)
                {
                    if (global::System.MathF.Abs(tilt) < 0.9999f)
                    {
                        Quaternion to = new Quaternion(level);
                        Quaternion from = new Quaternion(Upright(m, up));
                        if (tilt < 0.0f)
                        {
                            tilt = 0.0f;
                        }
                        level = new Matrix3(Quaternion.Slerp(from, to, (tilt + 1.0f) * levelRate * dt * 0.5f));
                        shipUp = level.GetJ();
                    }
                    up = shipUp;
                    m = level;
                    behavior.submit_camera_up(level.GetJ());
                }
                else if (agreement > 0.995)
                {
                    up = shipUp;
                }
            }
        }

        if (reset)
        {
            lastView = m;
            position += m * p;
        }
        else
        {
            Quaternion previous = new Quaternion(m);
            Vector axis = default;
            ship.get_axis_throttle(ref axis);
            axis = Matrix3.TransposeMultiply(m, axis);
            Matrix3 turn;
            turn = Matrix3.Identity;
            if (axis.X > 0.0f)
            {
                turn.XRotateRight(-(axis.X * verticalTurnUpAngle));
                turn.YRotateRight(-(axis.Y * horizontalTurnAngle));
            }
            else
            {
                turn.XRotateRight(-(axis.X * verticalTurnDownAngle));
                turn.YRotateRight((float)(-(axis.Y * horizontalTurnAngle) * (global::System.MathF.Abs(axis.X) * pitchYawGain + 1.0)));
            }
            m = m * turn;

            Matrix3 aim = Facing(m.GetJ(), orientation * viewDirection, m);
            Quaternion aimed = new Quaternion(aim);
            Quaternion turned = new Quaternion(m);
            float cosine = Vector.Dot(aim.GetK(), m.GetK());
            if (cosine < 0.0)
            {
                cosine = 0.0f;
            }
            else if (cosine > 1.0)
            {
                cosine = 1.0f;
            }
            float angle = global::System.MathF.Acos(cosine);
            float spin = (1.0f / dt) * angle;
            if (spin - angularSpeed > angularAcceleration)
            {
                spin = angularAcceleration + angularSpeed;
            }
            float t = 1.0f;
            if (angle > 0.0001)
            {
                t = (dt / angle) * spin;
            }
            if (t > angularSlerpMultiplier)
            {
                t = angularSlerpMultiplier;
                spin = (1.0f / dt) * t * angle;
            }
            angularSpeed = spin;
            m = new Matrix3(Quaternion.Slerp(aimed, turned, t));
            position += m * p;
            viewDirection = -Matrix3.TransposeMultiply(orientation, m.GetK());
            lastView = m;
            Quaternion now = new Quaternion(m);
            m = new Matrix3(Quaternion.Slerp(now, previous, turnLookAheadSlerpAmount));
        }

        eyePosition = position;
        lastSpeed = speed;
        shake(ref m);
        view.Orientation = m;
        view.Translation = eyePosition;
        return true;
    }

    public override bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable())
        {
            return false;
        }
        if (base.handle(@event))
        {
            return true;
        }

        if (@event != USER_TOGGLE_LEVEL_CAMERA)
        {
            return false;
        }
        levelCamera = !levelCamera;
        IBehaviorManager? behavior = GetBehaviorManager(target.get());
        if (behavior != null)
        {
            behavior.update_level_camera(levelCamera);
        }
        return true;
    }

    public override void deactivate()
    {
        ((Event.Handler)this).remove_all();
        base.deactivate();
    }

    public override int filter_key_command(ShipKeyCommand? command)
    {
        return base.filter_key_command(command);
    }

    public override void render(uint flags, uint unknown)
    {
        if (target.get() != null)
        {
            render_Own(flags, unknown);
            if (GetConfigOption((int)CONFIG_HUD) != 0)
            {
                glClear(GL_DEPTH_BUFFER_BIT);
            }
            base.render(flags, unknown);
        }
    }

    public void release_cockpit()
    {
    }
}

public partial class TurretCamera
{
    public TurretCamera()
    {
        offset = new Vector(0.0f, 5.0f, 25.0f);
        viewYaw = 0.0f;
        yaw = 0.0f;
        viewPitch = 0.0f;
        pitch = 0.0f;
        yawKey = 0.0f;
        pitchKey = 0.0f;
        keySpeed = 0.75f;
        yawRotateSpeed = 2.0f;
        pitchRotateSpeed = 1.5f;
        accelSpeed = 5.0f;
        buttonHeld = 0.0f;
    }

    public override string? get_name()
    {
        return "Turret";
    }

    public void load(string? file)
    {
        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: turret camera file not found '%s'\n", "Lancer/space/Cockpit.cpp", 811,
                file);
        }
        while (ini.read_header())
        {
            if (ini.is_header("Turret"))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: [Turret] is obsolete in file %s\n", "Lancer/space/Cockpit.cpp", 818,
                    file);
            }
            else if (ini.is_header("TurretCamera"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("tether"))
                    {
                        float z = ini.get_value_float(2);
                        float y = ini.get_value_float(1);
                        float x = ini.get_value_float(0);
                        offset = new Vector(x, y, z);
                    }
                    else if (ini.is_value("yaw_rotate_speed"))
                    {
                        yawRotateSpeed = ini.get_value_float(0);
                    }
                    else if (ini.is_value("pitch_rotate_speed"))
                    {
                        pitchRotateSpeed = ini.get_value_float(0);
                    }
                    else if (ini.is_value("accel_speed"))
                    {
                        accelSpeed = ini.get_value_float(0);
                    }
                }
            }
        }
    }

    public override bool activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        ((Event.Handler)this).add(USER_LOOK_ROTATE_CAMERA_LEFT);
        ((Event.Handler)this).add(USER_LOOK_ROTATE_CAMERA_RIGHT);
        ((Event.Handler)this).add(USER_LOOK_ROTATE_CAMERA_UP);
        ((Event.Handler)this).add(USER_LOOK_ROTATE_CAMERA_DOWN);
        ((Event.Handler)this).add(USER_LOOK_ROTATE_CAMERA_RESET);
        return base.activate(pane);
    }

    public override void set_target(IObjRW? @object)
    {
        viewYaw = 0.0f;
        viewPitch = 0.0f;
        yaw = 0.0f;
        pitch = 0.0f;
        base.set_target(@object);
        Transform view = Transform.Identity;
        compute_view(ref view, 0.0f, true);
        set_transform(view);
    }

    public override void deactivate()
    {
        ((Event.Handler)this).remove_all();
        base.deactivate();
    }

    public override void update(float dt)
    {
        Transform view = Transform.Identity;
        compute_view(ref view, dt, false);
        set_transform(view);
        base.update(dt);
    }

    public bool compute_view(ref Transform view, float dt, bool reset)
    {
        IObjRW? ship = target.get();
        if (TargetShip(ship) == null)
        {
            return true;
        }

        ref readonly Matrix3 frame = ref ship!.get_orientation();
        float yawStep = 0.0f;
        float pitchStep = 0.0f;
        if ((mouseButtons & 1) == 1 || HUD_IsHidden())
        {
            buttonHeld += (float)Timing_GetDelta();
            if (buttonHeld >= 0.25f)
            {
                float centerX = screenWidth * 0.5f;
                float centerY = screenHeight * 0.5f;
                yawStep = (MousePosition.X - centerX) / centerX * yawRotateSpeed * dt;
                pitchStep = (MousePosition.Y - centerY) / centerY * pitchRotateSpeed * dt;
            }
        }
        else
        {
            buttonHeld = 0.0f;
            if (yawKey != 0.0f)
            {
                yawStep = yawRotateSpeed * yawKey * dt;
            }
            if (pitchKey != 0.0f)
            {
                pitchStep = pitchRotateSpeed * pitchKey * dt;
            }
        }

        if (yawStep != 0.0f || pitchStep != 0.0f)
        {
            yaw += yawStep;
            if (yaw > 2 * MathConstants.Pi)
            {
                yaw -= 2 * MathConstants.Pi;
                viewYaw -= 2 * MathConstants.Pi;
            }
            else if (yaw < 0.0f)
            {
                yaw += 2 * MathConstants.Pi;
                viewYaw += 2 * MathConstants.Pi;
            }

            pitch += pitchStep;
            if (pitch > MathConstants.Pi / 3)
            {
                pitch = MathConstants.Pi / 3;
            }
            else if (pitch < -MathConstants.Pi / 3)
            {
                pitch = -MathConstants.Pi / 3;
            }
        }

        float rate = dt * accelSpeed;
        if (rate > 1.0f)
        {
            viewYaw = yaw;
            viewPitch = pitch;
        }
        else
        {
            viewYaw += (yaw - viewYaw) * rate;
            viewPitch += (pitch - viewPitch) * rate;
        }

        Matrix3 orientation = frame;
        orientation.YRotateRight(-viewYaw);
        orientation.XRotateRight(-viewPitch);
        shake(ref orientation);
        Vector place = orientation * offset;
        place += ship.get_position();
        view = new Transform(orientation, place);
        return false;
    }

    public override bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable())
        {
            return false;
        }
        if (base.handle(@event))
        {
            return true;
        }

        bool down = KeyMap_GetState()!.down;
        switch (@event)
        {
            case USER_LOOK_ROTATE_CAMERA_LEFT:
                yawKey = down ? -keySpeed : 0.0f;
                break;

            case USER_LOOK_ROTATE_CAMERA_RIGHT:
                yawKey = down ? keySpeed : 0.0f;
                break;

            case USER_LOOK_ROTATE_CAMERA_UP:
                pitchKey = down ? -keySpeed : 0.0f;
                break;

            case USER_LOOK_ROTATE_CAMERA_DOWN:
                pitchKey = down ? keySpeed : 0.0f;
                break;

            case USER_LOOK_ROTATE_CAMERA_RESET:
                viewYaw = 0.0f;
                viewPitch = 0.0f;
                yaw = 0.0f;
                pitch = 0.0f;
                break;

            default:
                return false;
        }
        return true;
    }

    public override int filter_key_command(ShipKeyCommand? command)
    {
        return base.filter_key_command(command);
    }

    public override void render(uint flags, uint unknown)
    {
        if (target.get() != null)
        {
            render_Own(flags, unknown);
            if (GetConfigOption((int)CONFIG_HUD) != 0)
            {
                glClear(GL_DEPTH_BUFFER_BIT);
            }
            base.render(flags, unknown);
        }
    }

    public void release_cockpit()
    {
    }
}

public partial class RearViewCamera
{
    public RearViewCamera()
    {
        offset = new Vector(0.0f, 5.0f, 20.0f);
    }

    public override string? get_name()
    {
        return "RearView";
    }

    public void load(string? file)
    {
        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: rearview camera file not found '%s'\n", "Lancer/space/Cockpit.cpp", 1059,
                file);
        }
        while (ini.read_header())
        {
            if (ini.is_header("RearView"))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: [RearView] is obsolete in file %s\n", "Lancer/space/Cockpit.cpp", 1066,
                    file);
            }
            else if (ini.is_header("RearViewCamera"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("view_position"))
                    {
                        float z = ini.get_value_float(2);
                        float y = ini.get_value_float(1);
                        float x = ini.get_value_float(0);
                        offset = new Vector(x, y, z);
                    }
                }
            }
        }
    }

    public override bool activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        return base.activate(pane);
    }

    public override void deactivate()
    {
        ((Event.Handler)this).remove_all();
        base.deactivate();
    }

    public override int filter_key_command(ShipKeyCommand? command)
    {
        return base.filter_key_command(command);
    }

    public override void update(float dt)
    {
        if (TargetShip(target.get()) != null)
        {
            Matrix3 orientation = target.get()!.get_orientation();
            orientation.YRotateRight(MathConstants.Pi);
            shake(ref orientation);
            Vector place = orientation * offset;
            place += target.get()!.get_position();
            set_transform(new Transform(orientation, place));
        }
        base.update(dt);
    }

    public override void render(uint flags, uint unknown)
    {
        if (target.get() != null)
        {
            render_Own(flags, unknown);
            if (GetConfigOption((int)CONFIG_HUD) != 0)
            {
                glClear(GL_DEPTH_BUFFER_BIT);
            }
            base.render(flags, unknown);
        }
    }

    public void release_cockpit()
    {
    }
}

internal static partial class Cockpit_cpp
{
    internal const float cockpitSway = 0.3f;
    internal const float cockpitPivot = 1.5f;
    internal const float cockpitRoll = -4.0f;
    internal const float cockpitRollMax = 4.0f;
    internal const float pitchYawGain = 0.8f;
    internal const double cockpitAspect = 1.333;

    internal static Matrix3 Upright(in Matrix3 orientation, in Vector up)
    {
        Vector k = orientation.GetK();
        Vector i;
        if (global::System.MathF.Abs(Vector.Dot(up, k)) < 0.999)
        {
            i = Vector.Cross(up, k);
            i.Normalize();
        }
        else
        {
            i = orientation.GetI();
        }
        Vector j = Vector.Cross(k, i);
        Matrix3 result = default;
        result.SetI(i);
        result.SetJ(j);
        result.SetK(k);
        return result;
    }

    internal static Matrix3 Facing(in Vector up, in Vector direction, in Matrix3 orientation)
    {
        if (global::System.MathF.Abs(Vector.Dot(up, direction)) >= 0.9999)
        {
            return orientation;
        }
        Vector side = Vector.Cross(direction, up);
        side.Normalize();
        Vector top = Vector.Cross(side, direction);
        top.Normalize();
        Matrix3 result = default;
        result.SetI(side);
        result.SetJ(top);
        result.SetK(-direction);
        return result;
    }

    internal static void FindCamera(int part, object? found)
    {
        string? name = DALib.Engine.GetInstancePartName(part).Name;
        if (name == null)
        {
            name = "";
        }
        if (name.IndexOf("cam", global::System.StringComparison.Ordinal) != -1)
        {
            ((global::System.Runtime.CompilerServices.StrongBox<int>)found!).Value = part;
        }
    }

    internal static void FindCockpit(IObjRW? ship, ref Vector position, ref Matrix3 orientation)
    {
        int part = 0;
        global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
        if (FindHardpoint_PS(ship!.get_index(), "HpCockpit", ref part, ref hardpoint))
        {
            position = hardpoint.Point;
            orientation = hardpoint.Orientation;
        }
        else
        {
            position = new Vector(0.0f, 0.0f, -4.0f);
            orientation = Matrix3.Identity;
        }
    }

    internal static void CheckAspect(EngineCamera? camera)
    {
        float aspect = global::System.MathF.Tan(camera!.FovX * MathConstants.DegreesToRadians) / global::System.MathF.Tan(camera.FovY * MathConstants.DegreesToRadians);
        if (global::System.Math.Abs(aspect - cockpitAspect) >= 0.05)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: cockpit aspect (%f) is not PC-compatible?\n", "Lancer/space/Cockpit.cpp",
                145, aspect);
        }
    }

    internal static CShip? TargetShip(IObjRW? target)
    {
        return target != null ? CShip.cast((GameObject)target) : null;
    }

    internal static bool InJumpTunnel(Ship? ship)
    {
        return ship!.jumpState == 2 || ship.jumpState == 3;
    }
}
