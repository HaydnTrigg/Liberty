
namespace Liberty.Client;
using static Liberty.Client.GateTunnel_cpp;

public partial class GateTunnelList : StdVector<GateTunnel?>
{
    protected virtual void Destruct()
    {
        foreach (GateTunnel? tunnel in this)
        {
            tunnel?.Delete();
        }
        clear();
    }

    public void Delete() => Destruct();
}

public partial class SplineValues
{
    public SplineValues()
    {
    }

    public void set(int count, global::System.ReadOnlySpan<float> from, int stride)
    {
        values.resize(count);
        for (int i = 0; i < count; i++)
        {
            values[i] = from[i * stride];
        }
        BuildSpans(values.data(), count - 1, spans);
    }

    public float evaluate(float t)
    {
        int count = spans.size();
        if (t == 1.0f)
        {
            return values[count];
        }

        double product = count * t;
        double whole = global::System.Math.Truncate(product);
        float part = (float)(product - whole);
        return spans[DoubleToInt(whole)].evaluate(part);
    }
}

public partial class GateTunnelSpline
{
    public void init(int count, float min, float max, int zeroFirst, int zeroLast)
    {
        StdVector<float> drawn = new(count);

        tMin = min;
        tMax = max;
        for (int i = 0; i < count; i++)
        {
            drawn[i] = DrawValue(tMin, tMax);
        }
        for (int i = 0; i < zeroFirst; i++)
        {
            drawn[i] = 0.0f;
        }
        for (int i = count - zeroLast; i < count; i++)
        {
            drawn[i] = 0.0f;
        }
        set(count, drawn.data(), 1);
    }

    public float shift(int keep)
    {
        int count = values.size();
        if (keep < 8 || count < 8)
        {
            return 0.0f;
        }

        int i;
        for (i = 0; i < keep; i++)
        {
            values[i] = values[count - keep + i];
        }
        for (; i < count; i++)
        {
            values[i] = DrawValue(tMin, tMax);
        }
        BuildSpans(values.data(), count - 1, spans);

        return -(float)(count - keep) / (count - 1);
    }
}

public partial class GateTunnel
{
    public GateTunnel()
    {
        lightDirection = new Vector(0.0f, 1.0f, 0.0f);
        nickname = new ID_String("default");
        minRadius = maxRadius = 50.0f;
        minRGB = new Vector(0.0f, 0.0f, 0.0f);
        maxRGB = new Vector(0.0f, 0.0f, 0.0f);
        writeDepthBuffer = true;
        controlPoints = 11;
        xRange = yRange = zRange = 0.0f;
        farRadiusFactor = 1.0f;
        minSpeed = 0.00003f;
        maxSpeed = 0.06f;
        timeToMaxSpeed = 8.0f;
        tSteps = 200.0f;
        sSteps = 12.0f;
        minRotation = -MathConstants.Pi;
        maxRotation = MathConstants.Pi;
        layerCount = 0;
        light = null;
        set_state(0);
    }

    protected virtual void Destruct()
    {
        for (int i = 0; i < layerCount; i++)
        {
            layers[i].release();
        }
        release_light();
        for (int i = layers.Length - 1; i >= 0; i--)
        {
            layers[i].Delete();
        }
    }

    public void Delete() => Destruct();

    public void set_state(int newState)
    {
        state = newState;
        switch (newState)
        {
            case 0:
                on_state0();
                break;
            case 1:
                on_state1();
                break;
            case 2:
                on_state2();
                break;
            case 3:
                on_state3();
                break;
        }
    }

    public void set_ship(Ship? jumping)
    {
        ship = jumping;
    }

    public virtual void on_state0()
    {
        state = 0;
        span = 0;
        progress = 0.0f;
        time = 0.0f;
        ship = null;
    }

    public virtual void on_state1()
    {
        time = 0.0f;
        make_center_line(0);
        radius.init(controlPoints, minRadius, maxRadius, 0, 0);
        rotation.init(controlPoints, minRotation, maxRotation, 3, 0);
        make_colors(0);
        intensity.init(controlPoints, 0.5f, 1.0f, 0, 0);

        release_light();
        light = new GameLight();
        light.set_type(EngineLight.DIRECTIONAL, false);
        light.set_position(new Vector(0.0f, 0.0f, 0.0f));
        RGB white = new RGB { r = 255, g = 255, b = 255 };
        light.set_color(white);
        light.set_range(500000.0f);

        double z = frand();
        double x = frand();
        lightDirection = new Vector((float)(x * 2.0 - 1.0), -5.0f, (float)(z * 2.0 - 1.0));
        lightDirection.Normalize();
        light.set_direction(lightDirection);

        if (!light.enable())
        {
            light.release();
            light = null;
        }
        else if (light.on)
        {
            light.disable();
        }
    }

    public virtual void on_state2()
    {
        time = 0.0f;
    }

    public virtual void on_state3()
    {
        release_light();
    }

    public void make_center_line(int keep)
    {
        if (keep > 0)
        {
            centerX.shift(keep);
            centerY.shift(keep);
            return;
        }

        centerX.init(controlPoints, xRange * -0.5f, xRange * 0.5f, 3, 0);
        centerY.init(controlPoints, yRange * -0.5f, yRange * 0.5f, 3, 0);
        StdVector<float> z = new(controlPoints);
        for (int i = 0; i < controlPoints; i++)
        {
            z[i] = -(i * zRange / controlPoints) - 5.0f;
        }
        centerZ.set(controlPoints, z.data(), 1);
    }

    public void make_colors(int keep)
    {
        if (keep > 0)
        {
            red.shift(SpansKept());
            green.shift(SpansKept());
            blue.shift(SpansKept());
        }
        else
        {
            red.init(controlPoints, minRGB.X, maxRGB.X, 0, 0);
            green.init(controlPoints, minRGB.Y, maxRGB.Y, 0, 0);
            blue.init(controlPoints, minRGB.Z, maxRGB.Z, 0, 0);
        }
    }

    public void update(float dt)
    {
        if (state == 0)
        {
            return;
        }

        if (state == 2 || state == 3)
        {
            time += dt;
            float ratio = time / timeToMaxSpeed;
            float f = 1.0f < ratio ? 1.0f : ratio;
            if (moveShip)
            {
                progress += (minSpeed + (maxSpeed - minSpeed) * f) * dt;
                span = FloatToInt((controlPoints - 1) * progress);
            }

            int limit = controlPoints - spansBehind - spansExtra - 1;
            if (span >= limit)
            {
                int keep = SpansKept();
                make_center_line(keep);
                rotation.shift(keep);
                radius.shift(keep);
                make_colors(keep);
                intensity.shift(keep);
                span = 3;
                progress = progress - (float)limit / (controlPoints - 1) + 3.0f / (controlPoints - 1);
            }

            if (moveShip)
            {
                shipPosition = point_at(progress);
                Vector there = point_at(progress + lookAhead);
                Vector k = there - shipPosition;
                k.Normalize();
                k = -k;
                Vector i = -Vector.Cross(k, new Vector(0.0f, 1.0f, 0.0f));
                Vector j = Vector.Cross(k, i);
                i.Normalize();
                shipOrientation.SetI(i);
                j.Normalize();
                shipOrientation.SetJ(j);
                k.Normalize();
                shipOrientation.SetK(k);
                if (ship != null)
                {
                    CShip.cast(ship)!.beam_object(shipPosition, shipOrientation, false);
                }
            }
        }

        if (light != null && light.on)
        {
            Vector color = new Vector(0.8f, 0.8f, 1.0f);
            float flicker = (float)frand();
            color *= (float)(1.0 - CRuntime.rand() * flicker / 32768.0f);
            light.set_color(new RGBA(color * 255.0f));

            lightDirection *= lightDrift;
            double z = frand();
            double y = frand();
            double x = frand();
            lightDirection += new Vector((float)(x * 2.0 - 1.0), (float)(y * 2.0 - 1.0), (float)(z * 2.0 - 1.0));
            lightDirection.Normalize();
            light.set_direction(lightDirection);
        }

        for (int n = 0; n < layerCount; n++)
        {
            layers[n].uOffset += dt * layers[n].du;
            layers[n].vOffset += dt * layers[n].dv;
        }
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (state == 0)
        {
            return;
        }

        if (light != null && !light.on)
        {
            light.enable();
        }

        glCamera(camera);
        glDisable(GL_CULL_FACE);
        glDepthMask(writeDepthBuffer ? 1u : 0u);
        glEnable(GL_BLEND);
        ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressWrap);
        ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressWrap);
        for (int i = 0; i < layerCount; i++)
        {
            tSteps = -tSteps;
            draw_layer(0.1f, -0.01f, layers[i], i);
            tSteps = -tSteps;
        }
        glEnable(GL_CULL_FACE);
        glDepthMask(1);
        glDisable(GL_BLEND);
    }

    public Transform frame_at(float t)
    {
        float next = (float)(t + 0.000005);
        if (next > 1.0f)
        {
            next = (float)(t - 0.000005);
        }

        Vector here = point_at(t);
        Vector there = point_at(next);
        Vector k = there - here;
        k.Normalize();
        k = -k;
        Vector i = -Vector.Cross(k, new Vector(0.0f, 1.0f, 0.0f));
        Vector j = Vector.Cross(k, i);
        Transform frame = Transform.Identity;
        frame.Orientation.SetI(i);
        frame.Orientation.SetJ(j);
        frame.Orientation.SetK(k);
        frame.Translation = here;
        return frame;
    }

    public void draw_layer(float a, float b, GateTunnelLayer? layer, int index)
    {
        float dt = 1.0f / tSteps;
        float ds = 1.0f / sSteps;
        if (index == 0)
        {
            glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        }
        else if (index == 1)
        {
            glBlendFunc(GL_ONE, GL_ONE_MINUS_SRC_ALPHA);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/space/GateTunnel.cpp", 694,
                "Only two render layers in the jumpgate supported");
            return;
        }

        uint texture = layer.get_rp_handle(0);

        float startIn = a + progress;
        startIn = startIn < 1.0f ? startIn : 1.0f;
        float start = 0.0f < startIn ? startIn : 0.0f;
        float endIn = b + progress;
        endIn = endIn < 1.0f ? endIn : 1.0f;
        float end = 0.0f < endIn ? endIn : 0.0f;
        float range = global::System.MathF.Abs(end - start);

        float t = start;
        while (dt > 0.0f ? t < end : t > end)
        {
            dt *= stripGrowth;
            float next = t + dt;
            float t1 = 0.0f < next ? next : 0.0f;
            t1 = dt > 0.0f ? (t1 < end ? t1 : end) : (end < t1 ? t1 : end);

            float far0 = global::System.MathF.Abs(t - progress) / range;
            far0 = 0.0f < far0 ? far0 : 0.0f;
            far0 = far0 < 1.0f ? far0 : 1.0f;
            float far1 = global::System.MathF.Abs(t1 - progress) / range;
            far1 = 0.0f < far1 ? far1 : 0.0f;
            far1 = far1 < 1.0f ? far1 : 1.0f;

            float radius0 = radius.evaluate(t) * layer.radiusFactor;
            radius0 = (radius0 * farRadiusFactor - radius0) * far0 + radius0;
            float radius1 = radius.evaluate(t1) * layer.radiusFactor;
            radius1 = (radius1 * farRadiusFactor - radius1) * far1 + radius1;

            Transform frame0 = frame_at(t);
            Transform frame1 = frame_at(t1);

            float nearAlpha = layer.nearAlpha;
            float farAlpha = layer.farAlpha;
            if (dt < 0.0f)
            {
                (nearAlpha, farAlpha) = (farAlpha, nearAlpha);
            }
            float ahead0 = global::System.MathF.Abs(t - start) / range + alphaAhead;
            ahead0 = 1.0f < ahead0 ? 1.0f : ahead0;
            float ahead1 = global::System.MathF.Abs(t1 - start) / range + alphaAhead;
            ahead1 = 1.0f < ahead1 ? 1.0f : ahead1;
            float alpha0 = (farAlpha - nearAlpha) * ahead0 + nearAlpha;
            float alpha1 = (farAlpha - nearAlpha) * ahead1 + nearAlpha;
            alpha0 = alpha0 * alpha0 * alpha0;
            alpha1 = alpha1 * alpha1 * alpha1;

            Vector color0 = layer.color;
            Vector color1 = layer.color;
            color0.X += red.evaluate(t);
            color0.Y += green.evaluate(t);
            color0.Z += blue.evaluate(t);
            color1.X += red.evaluate(t1);
            color1.Y += green.evaluate(t1);
            color1.Z += blue.evaluate(t1);
            color0 *= intensity.evaluate(t);
            color1 *= intensity.evaluate(t1);

            glBindTexture(texture);
            glBegin(GL_TRIANGLE_STRIP);
            for (float s = 0.0f; s <= 1.0f; s += ds)
            {
                float angle = s * 6.2831855f;
                Vector ring0 = frame0.Rotate(new Vector(radius0 * global::System.MathF.Cos(angle), radius0 * global::System.MathF.Sin(angle), 0.0f));
                Vector ring1 = frame1.Rotate(new Vector(radius1 * global::System.MathF.Cos(angle), radius1 * global::System.MathF.Sin(angle), 0.0f));

                glTexCoord2f(s + layer.uOffset, t * layer.vScale + layer.vOffset);
                glColor4f(color0.X, color0.Y, color0.Z, alpha0);
                Vector v0 = frame0.Translation + ring0;
                glVertex3fv(v0);

                glTexCoord2f(s + layer.uOffset, t1 * layer.vScale + layer.vOffset);
                glColor4f(color1.X, color1.Y, color1.Z, alpha1);
                Vector v1 = frame1.Translation + ring1;
                glVertex3fv(v1);
            }
            glEnd();
            t = next;
        }
    }
}

public static partial class Globals
{
    public static void GateTunnel_Unload()
    {
        foreach (GateTunnel? tunnel in tunnels)
        {
            tunnel?.Delete();
        }
        tunnels.clear();
    }

    public static int GateTunnel_Load(string? file)
    {
        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            return 0;
        }

        GateTunnel? tunnel = null;
        while (ini.read_header())
        {
            if (ini.is_header("gate_tunnel"))
            {
                tunnel = new GateTunnel();
                ReadTunnel(ini, tunnel);
                tunnels.push_back(tunnel);
            }
            else if (ini.is_header("layer") && tunnel != null)
            {
                if (tunnel.layerCount < 2)
                {
                    ReadLayer(ini, tunnel.layers[tunnel.layerCount++]);
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: more than two layers specified in gate tunnel %s",
                        "Lancer/space/GateTunnel.cpp", 385, tunnel.nickname.get_string());
                }
            }
        }
        return 0;
    }

    public static GateTunnel? GateTunnel_Get(in ID_String name)
    {
        foreach (GateTunnel? tunnel in tunnels)
        {
            if (tunnel.nickname.id == name.id)
            {
                return tunnel;
            }
        }

        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: GateTunnel %s not found", "Lancer/space/GateTunnel.cpp", 402, name.get_string());
        return null;
    }

    public static void CensusGateTunnels(CensusWriter census)
    {
        bool load = tunnels.empty();
        if (load)
        {
            string path = "";
            GetFileSysPath(ref path, clientConfig.gate_tunnels, null);
            GateTunnel_Load(path);
        }

        census.section("client.gate_tunnel");
        for (int i = 0; i < tunnels.size(); i++)
        {
            GateTunnel tunnel = tunnels[i]!;
            using CensusScope scope = new(census, "gate_tunnel[%u]", (uint)i);
            census.hex("nickname", tunnel.nickname.id);
            census.flag("write_depth_buffer", tunnel.writeDepthBuffer);
            census.integer("num_spline_control_points", tunnel.controlPoints);
            census.real("x_range", tunnel.xRange);
            census.real("y_range", tunnel.yRange);
            census.real("z_range", tunnel.zRange);
            census.real("min_radius", tunnel.minRadius);
            census.real("max_radius", tunnel.maxRadius);
            census.real("far_radius_factor", tunnel.farRadiusFactor);
            census.real("min_speed", tunnel.minSpeed);
            census.real("max_speed", tunnel.maxSpeed);
            census.real("time_to_max_speed", tunnel.timeToMaxSpeed);
            census.real("num_t_steps", tunnel.tSteps);
            census.real("num_s_steps", tunnel.sSteps);
            census.real("min_rotation", tunnel.minRotation);
            census.real("max_rotation", tunnel.maxRotation);
            census.vector("min_rgb", tunnel.minRGB);
            census.vector("max_rgb", tunnel.maxRGB);
            census.integer("layer.count", tunnel.layerCount);
            for (int j = 0; j < tunnel.layerCount; j++)
            {
                GateTunnelLayer layer = tunnel.layers[j];
                using CensusScope element = new(census, "layer[%d]", j);
                census.vector("color", layer.color);
                census.real("near_alpha", layer.nearAlpha);
                census.real("far_alpha", layer.farAlpha);
                census.real("radius_factor", layer.radiusFactor);
                census.real("u_offset", layer.uOffset);
                census.real("v_offset", layer.vOffset);
                census.real("du", layer.du);
                census.real("dv", layer.dv);
                census.real("v_scale", layer.vScale);
            }
        }
        {
            using CensusScope scope = new(census, "gate_tunnel");
            census.integer("count", tunnels.size());
        }

        if (load)
        {
            GateTunnel_Unload();
        }
    }
}

internal static partial class GateTunnel_cpp
{
    internal const int spansBehind = 3;
    internal const int spansAhead = 3;
    internal const int spansExtra = 1;
    internal const float lightDrift = 6.0f;
    internal const bool moveShip = true;
    internal const float lookAhead = 0.02f;
    internal const float stripGrowth = 1.1f;
    internal const float alphaAhead = 0.05f;
    internal static GateTunnelList tunnels = new();

    internal static int SpansKept()
    {
        return spansAhead + spansExtra + spansBehind + 1;
    }

    internal static void BuildSpans(global::System.ReadOnlySpan<float> x, int n, StdVector<SplineSpan> spans)
    {
        spans.clear();

        StdVector<float> gamma = new(n + 1);
        StdVector<float> delta = new(n + 1);
        StdVector<float> d = new(n + 1);

        gamma[0] = 0.5f;
        for (int i = 1; i < n; i++)
        {
            gamma[i] = 1.0f / (4.0f - gamma[i - 1]);
        }
        gamma[n] = 1.0f / (2.0f - gamma[n - 1]);

        delta[0] = (x[1] - x[0]) * gamma[0] * 3.0f;
        for (int i = 1; i < n; i++)
        {
            delta[i] = ((x[i + 1] - x[i - 1]) * 3.0f - delta[i - 1]) * gamma[i];
        }
        delta[n] = ((x[n] - x[n - 1]) * 3.0f - delta[n - 1]) * gamma[n];

        d[n] = delta[n];
        for (int i = n - 1; i >= 0; i--)
        {
            d[i] = delta[i] - gamma[i] * d[i + 1];
        }

        spans.resize(n);
        for (int i = 0; i < n; i++)
        {
            spans[i].c0 = x[i];
            spans[i].c1 = d[i];
            spans[i].c2 = (x[i + 1] - x[i]) * 3.0f - d[i] * 2.0f - d[i + 1];
            spans[i].c3 = (x[i] - x[i + 1]) * 2.0f + d[i] + d[i + 1];
        }
    }

    internal static float DrawValue(float min, float max)
    {
        return (max - min) * (CRuntime.rand() * (1.0f / CRuntime.RAND_MAX)) + min;
    }

    internal static Vector ReadColor(INI_Reader ini)
    {
        float z = ini.get_value_int(2) * (1.0f / 255.0f);
        float y = ini.get_value_int(1) * (1.0f / 255.0f);
        float x = ini.get_value_int(0) * (1.0f / 255.0f);
        return new Vector(x, y, z);
    }

    internal static void ReadLayer(INI_Reader ini, GateTunnelLayer? layer)
    {
        layer.color = new Vector(0.5f, 0.5f, 0.5f);
        layer.nearAlpha = 1.0f;
        layer.farAlpha = 0.0f;
        layer.radiusFactor = 1.0f;
        layer.uOffset = 0.0f;
        layer.vOffset = 0.0f;
        layer.du = 0.09f;
        layer.dv = 0.07f;
        layer.vScale = 10.0f;

        while (ini.read_value())
        {
            if (ini.is_value("color"))
            {
                layer.color = ReadColor(ini);
            }
            else if (ini.is_value("near_alpha"))
            {
                layer.nearAlpha = ini.get_value_float(0);
            }
            else if (ini.is_value("far_alpha"))
            {
                layer.farAlpha = ini.get_value_float(0);
            }
            else if (ini.is_value("radius_factor"))
            {
                layer.radiusFactor = ini.get_value_float(0);
            }
            else if (ini.is_value("u_offset"))
            {
                layer.uOffset = ini.get_value_float(0);
            }
            else if (ini.is_value("v_offset"))
            {
                layer.vOffset = ini.get_value_float(0);
            }
            else if (ini.is_value("du"))
            {
                layer.du = ini.get_value_float(0);
            }
            else if (ini.is_value("dv"))
            {
                layer.dv = ini.get_value_float(0);
            }
            else if (ini.is_value("v_scale"))
            {
                layer.vScale = ini.get_value_float(0);
            }
            else if (ini.is_value("texture"))
            {
                Shape? shape = effectShapes.find_shape(ini.get_value_string());
                if (shape != null)
                {
                    layer.set(shape.texture);
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Couldn't find Effect shape %s for the Gate Tunnel",
                        "Lancer/space/GateTunnel.cpp", 265, ini.get_value_string());
                }
            }
        }
    }

    internal static void ReadTunnel(INI_Reader ini, GateTunnel? tunnel)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                tunnel.nickname = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("write_depth_buffer"))
            {
                tunnel.writeDepthBuffer = ini.get_value_float(0) != 0.0f;
            }
            else if (ini.is_value("num_spline_control_points"))
            {
                int read = FloatToInt(ini.get_value_float(0));
                int least = SpansKept() + 1;
                tunnel.controlPoints = least < read ? read : least;
            }
            else if (ini.is_value("x_range"))
            {
                tunnel.xRange = ini.get_value_float(0);
            }
            else if (ini.is_value("y_range"))
            {
                tunnel.yRange = ini.get_value_float(0);
            }
            else if (ini.is_value("z_range"))
            {
                tunnel.zRange = ini.get_value_float(0);
            }
            else if (ini.is_value("min_radius"))
            {
                tunnel.minRadius = ini.get_value_float(0);
            }
            else if (ini.is_value("max_radius"))
            {
                tunnel.maxRadius = ini.get_value_float(0);
            }
            else if (ini.is_value("far_radius_factor"))
            {
                tunnel.farRadiusFactor = ini.get_value_float(0);
            }
            else if (ini.is_value("min_speed"))
            {
                tunnel.minSpeed = ini.get_value_float(0);
            }
            else if (ini.is_value("max_speed"))
            {
                tunnel.maxSpeed = ini.get_value_float(0);
            }
            else if (ini.is_value("time_to_max_speed"))
            {
                tunnel.timeToMaxSpeed = ini.get_value_float(0);
            }
            else if (ini.is_value("num_t_steps"))
            {
                tunnel.tSteps = ini.get_value_float(0);
            }
            else if (ini.is_value("num_s_steps"))
            {
                tunnel.sSteps = ini.get_value_float(0);
            }
            else if (ini.is_value("min_rotation"))
            {
                tunnel.minRotation = ini.get_value_float(0);
            }
            else if (ini.is_value("max_rotation"))
            {
                tunnel.maxRotation = ini.get_value_float(0);
            }
            else if (ini.is_value("min_rgb"))
            {
                tunnel.minRGB = ReadColor(ini);
            }
            else if (ini.is_value("max_rgb"))
            {
                tunnel.maxRGB = ReadColor(ini);
            }
        }

        tunnel.make_center_line(0);
        tunnel.radius.init(tunnel.controlPoints, tunnel.minRadius, tunnel.maxRadius, 0, 0);
        tunnel.rotation.init(tunnel.controlPoints, tunnel.minRotation, tunnel.maxRotation, 3, 0);
        tunnel.make_colors(0);
        tunnel.intensity.init(tunnel.controlPoints, 0.5f, 1.0f, 0, 0);
    }
}
