using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Platform;

namespace Liberty.Client.Flight;

public class GateTunnel
{
    public Vector PointAt(float progress)
    {
        float z = CenterZ.Evaluate(progress);
        float y = CenterY.Evaluate(progress);
        float x = CenterX.Evaluate(progress);
        return Transform * new Vector(x, y, z);
    }

    public void ReleaseLight()
    {
        if (Light != null)
        {
            if (Light.Enabled)
            {
                Light.Disable();
            }
            Light.Release();
            Light = null;
        }
    }

    public IdString Nickname = new();
    public int LayerCount;
    public GateTunnelLayer[] Layers = Arrays.New<GateTunnelLayer>(2);
    public bool WriteDepthBuffer;
    public int ControlPointCount;
    public float XRange;
    public float YRange;
    public float ZRange;
    public float MinRadius;
    public float MaxRadius;
    public float FarRadiusFactor;
    public float MinSpeed;
    public float MaxSpeed;
    public float TimeToMaxSpeed;
    public float LengthSteps;
    public float RingSteps;
    public float MinRotation;
    public float MaxRotation;
    public Vector MinRgb;
    public Vector MaxRgb;
    public GateTunnelSpline CenterX = new();
    public GateTunnelSpline CenterY = new();
    public GateTunnelSpline CenterZ = new();
    public GateTunnelSpline Radius = new();
    public GateTunnelSpline Rotation = new();
    public GateTunnelSpline Intensity = new();
    public GateTunnelSpline Red = new();
    public GateTunnelSpline Green = new();
    public GateTunnelSpline Blue = new();
    public Transform Transform = Transform.Identity;
    public ClientShip? Ship;
    public float TimeInTunnel;
    public int CurrentSpan;
    public float Progress;
    public Vector ShipPosition;
    public Matrix3 ShipOrientation;
    public GateTunnelState State;
    public GameLight? Light;
    public Vector LightDirection;

    public static void UnloadAll()
    {
        foreach (GateTunnel tunnel in GateTunnel.s_tunnels)
        {
            tunnel?.Delete();
        }
        GateTunnel.s_tunnels.Clear();
    }

    public static void LoadAll(string file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            return;
        }

        GateTunnel? tunnel = null;
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("gate_tunnel"))
            {
                tunnel = new GateTunnel();
                GateTunnel.Read(ini, tunnel);
                GateTunnel.s_tunnels.Add(tunnel);
            }
            else if (ini.IsHeader("layer") && tunnel != null)
            {
                if (tunnel.LayerCount < 2)
                {
                    GateTunnel.ReadLayer(ini, tunnel.Layers[tunnel.LayerCount++]);
                }
                else
                {
                    GameLog.Warning($"more than two layers specified in gate tunnel {tunnel.Nickname.GetString()}");
                }
            }
        }
    }

    public static GateTunnel? Find(in IdString nickname)
    {
        foreach (GateTunnel tunnel in GateTunnel.s_tunnels)
        {
            if (tunnel.Nickname.Id == nickname.Id)
            {
                return tunnel;
            }
        }

        GameLog.Warning($"GateTunnel {nickname.GetString()} not found");
        return null;
    }

    public static void WriteCensus(CensusWriter census)
    {
        bool load = GateTunnel.s_tunnels.Count == 0;
        if (load)
        {
            string path = "";
            GamePaths.GetFileSystemPath(ref path, ClientConfig.Current.GateTunnels, null);
            LoadAll(path);
        }

        census.Section("client.gate_tunnel");
        for (int tunnelIndex = 0; tunnelIndex < GateTunnel.s_tunnels.Count; tunnelIndex++)
        {
            GateTunnel tunnel = GateTunnel.s_tunnels[tunnelIndex];
            using CensusScope scope = new(census, $"gate_tunnel[{(uint)tunnelIndex}]");
            census.Hex("nickname", tunnel.Nickname.Id);
            census.Flag("write_depth_buffer", tunnel.WriteDepthBuffer);
            census.Integer("num_spline_control_points", tunnel.ControlPointCount);
            census.Real("x_range", tunnel.XRange);
            census.Real("y_range", tunnel.YRange);
            census.Real("z_range", tunnel.ZRange);
            census.Real("min_radius", tunnel.MinRadius);
            census.Real("max_radius", tunnel.MaxRadius);
            census.Real("far_radius_factor", tunnel.FarRadiusFactor);
            census.Real("min_speed", tunnel.MinSpeed);
            census.Real("max_speed", tunnel.MaxSpeed);
            census.Real("time_to_max_speed", tunnel.TimeToMaxSpeed);
            census.Real("num_t_steps", tunnel.LengthSteps);
            census.Real("num_s_steps", tunnel.RingSteps);
            census.Real("min_rotation", tunnel.MinRotation);
            census.Real("max_rotation", tunnel.MaxRotation);
            census.Vector("min_rgb", tunnel.MinRgb);
            census.Vector("max_rgb", tunnel.MaxRgb);
            census.Integer("layer.count", tunnel.LayerCount);
            for (int layerIndex = 0; layerIndex < tunnel.LayerCount; layerIndex++)
            {
                GateTunnelLayer layer = tunnel.Layers[layerIndex];
                using CensusScope element = new(census, $"layer[{layerIndex}]");
                census.Vector("color", layer.Color);
                census.Real("near_alpha", layer.NearAlpha);
                census.Real("far_alpha", layer.FarAlpha);
                census.Real("radius_factor", layer.RadiusFactor);
                census.Real("u_offset", layer.UOffset);
                census.Real("v_offset", layer.VOffset);
                census.Real("du", layer.USpeed);
                census.Real("dv", layer.VSpeed);
                census.Real("v_scale", layer.VScale);
            }
        }
        {
            using CensusScope scope = new(census, "gate_tunnel");
            census.Integer("count", GateTunnel.s_tunnels.Count);
        }

        if (load)
        {
            UnloadAll();
        }
    }

    internal const int SpansBehind = 3;
    internal const int SpansAhead = 3;
    internal const int SpansExtra = 1;
    internal const float LightDrift = 6.0f;
    internal const bool MoveShip = true;
    internal const float LookAhead = 0.02f;
    internal const float StripGrowth = 1.1f;
    internal const float AlphaAhead = 0.05f;
    internal static List<GateTunnel> s_tunnels = [];

    internal static int SpansKept()
    {
        return SpansAhead + SpansExtra + SpansBehind + 1;
    }

    internal static Vector ReadColor(IniFileReader ini)
    {
        float z = ini.GetValueInt(2) * (1.0f / 255.0f);
        float y = ini.GetValueInt(1) * (1.0f / 255.0f);
        float x = ini.GetValueInt(0) * (1.0f / 255.0f);
        return new Vector(x, y, z);
    }

    internal static void ReadLayer(IniFileReader ini, GateTunnelLayer layer)
    {
        layer.Color = new Vector(0.5f, 0.5f, 0.5f);
        layer.NearAlpha = 1.0f;
        layer.FarAlpha = 0.0f;
        layer.RadiusFactor = 1.0f;
        layer.UOffset = 0.0f;
        layer.VOffset = 0.0f;
        layer.USpeed = 0.09f;
        layer.VSpeed = 0.07f;
        layer.VScale = 10.0f;

        while (ini.ReadValue())
        {
            if (ini.IsValue("color"))
            {
                layer.Color = ReadColor(ini);
            }
            else if (ini.IsValue("near_alpha"))
            {
                layer.NearAlpha = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("far_alpha"))
            {
                layer.FarAlpha = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("radius_factor"))
            {
                layer.RadiusFactor = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("u_offset"))
            {
                layer.UOffset = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("v_offset"))
            {
                layer.VOffset = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("du"))
            {
                layer.USpeed = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("dv"))
            {
                layer.VSpeed = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("v_scale"))
            {
                layer.VScale = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("texture"))
            {
                Shape? shape = ShapeMap.Effects.FindShape(ini.GetValueString());
                if (shape != null)
                {
                    layer.Set(shape.Texture);
                }
                else
                {
                    GameLog.Warning($"Couldn't find Effect shape {ini.GetValueString()} for the Gate Tunnel");
                }
            }
        }
    }

    internal static void Read(IniFileReader ini, GateTunnel tunnel)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                tunnel.Nickname = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("write_depth_buffer"))
            {
                tunnel.WriteDepthBuffer = ini.GetValueFloat(0) != 0.0f;
            }
            else if (ini.IsValue("num_spline_control_points"))
            {
                int requestedCount = FloatToInt(ini.GetValueFloat(0));
                int minimumCount = SpansKept() + 1;
                tunnel.ControlPointCount = minimumCount < requestedCount ? requestedCount : minimumCount;
            }
            else if (ini.IsValue("x_range"))
            {
                tunnel.XRange = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("y_range"))
            {
                tunnel.YRange = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("z_range"))
            {
                tunnel.ZRange = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("min_radius"))
            {
                tunnel.MinRadius = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("max_radius"))
            {
                tunnel.MaxRadius = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("far_radius_factor"))
            {
                tunnel.FarRadiusFactor = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("min_speed"))
            {
                tunnel.MinSpeed = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("max_speed"))
            {
                tunnel.MaxSpeed = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("time_to_max_speed"))
            {
                tunnel.TimeToMaxSpeed = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("num_t_steps"))
            {
                tunnel.LengthSteps = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("num_s_steps"))
            {
                tunnel.RingSteps = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("min_rotation"))
            {
                tunnel.MinRotation = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("max_rotation"))
            {
                tunnel.MaxRotation = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("min_rgb"))
            {
                tunnel.MinRgb = ReadColor(ini);
            }
            else if (ini.IsValue("max_rgb"))
            {
                tunnel.MaxRgb = ReadColor(ini);
            }
        }

        tunnel.MakeCenterLine(0);
        tunnel.Radius.Init(tunnel.ControlPointCount, tunnel.MinRadius, tunnel.MaxRadius, 0, 0);
        tunnel.Rotation.Init(tunnel.ControlPointCount, tunnel.MinRotation, tunnel.MaxRotation, 3, 0);
        tunnel.MakeColors(0);
        tunnel.Intensity.Init(tunnel.ControlPointCount, 0.5f, 1.0f, 0, 0);
    }

    public GateTunnel()
    {
        LightDirection = new Vector(0.0f, 1.0f, 0.0f);
        Nickname = new IdString("default");
        MinRadius = MaxRadius = 50.0f;
        MinRgb = new Vector(0.0f, 0.0f, 0.0f);
        MaxRgb = new Vector(0.0f, 0.0f, 0.0f);
        WriteDepthBuffer = true;
        ControlPointCount = 11;
        XRange = YRange = ZRange = 0.0f;
        FarRadiusFactor = 1.0f;
        MinSpeed = 0.00003f;
        MaxSpeed = 0.06f;
        TimeToMaxSpeed = 8.0f;
        LengthSteps = 200.0f;
        RingSteps = 12.0f;
        MinRotation = -MathConstants.Pi;
        MaxRotation = MathConstants.Pi;
        LayerCount = 0;
        Light = null;
        SetState(GateTunnelState.JumpDone);
    }

    protected virtual void Destruct()
    {
        for (int layerIndex = 0; layerIndex < LayerCount; layerIndex++)
        {
            Layers[layerIndex].Release();
        }
        ReleaseLight();
        for (int layerIndex = Layers.Length - 1; layerIndex >= 0; layerIndex--)
        {
            Layers[layerIndex].Delete();
        }
    }

    public void Delete() => Destruct();

    public void SetState(GateTunnelState newState)
    {
        State = newState;
        switch (newState)
        {
            case GateTunnelState.JumpDone:
                OnJumpDone();
                break;
            case GateTunnelState.JumpOut:
                OnJumpOut();
                break;
            case GateTunnelState.TunnelOut:
                OnTunnelOut();
                break;
            case GateTunnelState.TunnelIn:
                OnTunnelIn();
                break;
        }
    }

    public void SetShip(ClientShip? ship)
    {
        Ship = ship;
    }

    public virtual void OnJumpDone()
    {
        State = GateTunnelState.JumpDone;
        CurrentSpan = 0;
        Progress = 0.0f;
        TimeInTunnel = 0.0f;
        Ship = null;
    }

    public virtual void OnJumpOut()
    {
        TimeInTunnel = 0.0f;
        MakeCenterLine(0);
        Radius.Init(ControlPointCount, MinRadius, MaxRadius, 0, 0);
        Rotation.Init(ControlPointCount, MinRotation, MaxRotation, 3, 0);
        MakeColors(0);
        Intensity.Init(ControlPointCount, 0.5f, 1.0f, 0, 0);

        ReleaseLight();
        Light = new GameLight();
        Light.SetType(LightType.Directional, false);
        Light.SetPosition(new Vector(0.0f, 0.0f, 0.0f));
        Rgb white = new Rgb { R = 255, G = 255, B = 255 };
        Light.SetColor(white);
        Light.SetRange(500000.0f);

        double z = SpaceRandom.NextFraction();
        double x = SpaceRandom.NextFraction();
        LightDirection = new Vector((float)(x * 2.0 - 1.0), -5.0f, (float)(z * 2.0 - 1.0));
        LightDirection.Normalize();
        Light.SetDirection(LightDirection);

        if (!Light.Enable())
        {
            Light.Release();
            Light = null;
        }
        else if (Light.Enabled)
        {
            Light.Disable();
        }
    }

    public virtual void OnTunnelOut()
    {
        TimeInTunnel = 0.0f;
    }

    public virtual void OnTunnelIn()
    {
        ReleaseLight();
    }

    public void MakeCenterLine(int keep)
    {
        if (keep > 0)
        {
            CenterX.Shift(keep);
            CenterY.Shift(keep);
            return;
        }

        CenterX.Init(ControlPointCount, XRange * -0.5f, XRange * 0.5f, 3, 0);
        CenterY.Init(ControlPointCount, YRange * -0.5f, YRange * 0.5f, 3, 0);
        float[] depths = new float[ControlPointCount];
        for (int pointIndex = 0; pointIndex < ControlPointCount; pointIndex++)
        {
            depths[pointIndex] = -(pointIndex * ZRange / ControlPointCount) - 5.0f;
        }
        CenterZ.Set(ControlPointCount, depths, 1);
    }

    public void MakeColors(int keep)
    {
        if (keep > 0)
        {
            Red.Shift(SpansKept());
            Green.Shift(SpansKept());
            Blue.Shift(SpansKept());
        }
        else
        {
            Red.Init(ControlPointCount, MinRgb.X, MaxRgb.X, 0, 0);
            Green.Init(ControlPointCount, MinRgb.Y, MaxRgb.Y, 0, 0);
            Blue.Init(ControlPointCount, MinRgb.Z, MaxRgb.Z, 0, 0);
        }
    }

    public void Update(float seconds)
    {
        if (State == GateTunnelState.JumpDone)
        {
            return;
        }

        if (State == GateTunnelState.TunnelOut || State == GateTunnelState.TunnelIn)
        {
            TimeInTunnel += seconds;
            float ratio = TimeInTunnel / TimeToMaxSpeed;
            float speedFraction = 1.0f < ratio ? 1.0f : ratio;
            if (MoveShip)
            {
                Progress += (MinSpeed + (MaxSpeed - MinSpeed) * speedFraction) * seconds;
                CurrentSpan = FloatToInt((ControlPointCount - 1) * Progress);
            }

            int limit = ControlPointCount - SpansBehind - SpansExtra - 1;
            if (CurrentSpan >= limit)
            {
                int keep = SpansKept();
                MakeCenterLine(keep);
                Rotation.Shift(keep);
                Radius.Shift(keep);
                MakeColors(keep);
                Intensity.Shift(keep);
                CurrentSpan = 3;
                Progress = Progress - (float)limit / (ControlPointCount - 1) + 3.0f / (ControlPointCount - 1);
            }

            if (MoveShip)
            {
                ShipPosition = PointAt(Progress);
                Vector there = PointAt(Progress + LookAhead);
                Vector axisK = there - ShipPosition;
                axisK.Normalize();
                axisK = -axisK;
                Vector axisI = -Vector.Cross(axisK, new Vector(0.0f, 1.0f, 0.0f));
                Vector axisJ = Vector.Cross(axisK, axisI);
                axisI.Normalize();
                ShipOrientation.SetI(axisI);
                axisJ.Normalize();
                ShipOrientation.SetJ(axisJ);
                axisK.Normalize();
                ShipOrientation.SetK(axisK);
                if (Ship != null)
                {
                    Ship.CommonShip().BeamObject(ShipPosition, ShipOrientation, false);
                }
            }
        }

        if (Light != null && Light.Enabled)
        {
            Vector color = new Vector(0.8f, 0.8f, 1.0f);
            float flicker = (float)SpaceRandom.NextFraction();
            color *= (float)(1.0 - GameRandom.NextSingle() * flicker);
            Light.SetColor(new Rgba(color * 255.0f));

            LightDirection *= LightDrift;
            double z = SpaceRandom.NextFraction();
            double y = SpaceRandom.NextFraction();
            double x = SpaceRandom.NextFraction();
            LightDirection += new Vector((float)(x * 2.0 - 1.0), (float)(y * 2.0 - 1.0), (float)(z * 2.0 - 1.0));
            LightDirection.Normalize();
            Light.SetDirection(LightDirection);
        }

        for (int layerIndex = 0; layerIndex < LayerCount; layerIndex++)
        {
            Layers[layerIndex].UOffset += seconds * Layers[layerIndex].USpeed;
            Layers[layerIndex].VOffset += seconds * Layers[layerIndex].VSpeed;
        }
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (State == GateTunnelState.JumpDone)
        {
            return;
        }

        if (Light != null && !Light.Enabled)
        {
            Light.Enable();
        }

        OpenGl.SetCamera(camera);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.DepthMask(WriteDepthBuffer);
        OpenGl.Enable(GlCapability.Blend);
        RenderHost.Pipeline.SetTextureAddressU(0, global::Liberty.Graphics.TextureAddress.Wrap);
        RenderHost.Pipeline.SetTextureAddressV(0, global::Liberty.Graphics.TextureAddress.Wrap);
        for (int layerIndex = 0; layerIndex < LayerCount; layerIndex++)
        {
            LengthSteps = -LengthSteps;
            DrawLayer(0.1f, -0.01f, Layers[layerIndex], layerIndex);
            LengthSteps = -LengthSteps;
        }
        OpenGl.Enable(GlCapability.CullFace);
        OpenGl.DepthMask(true);
        OpenGl.Disable(GlCapability.Blend);
    }

    public Transform FrameAt(float progress)
    {
        float next = (float)(progress + 0.000005);
        if (next > 1.0f)
        {
            next = (float)(progress - 0.000005);
        }

        Vector here = PointAt(progress);
        Vector there = PointAt(next);
        Vector axisK = there - here;
        axisK.Normalize();
        axisK = -axisK;
        Vector axisI = -Vector.Cross(axisK, new Vector(0.0f, 1.0f, 0.0f));
        Vector axisJ = Vector.Cross(axisK, axisI);
        Transform frame = Transform.Identity;
        frame.Orientation.SetI(axisI);
        frame.Orientation.SetJ(axisJ);
        frame.Orientation.SetK(axisK);
        frame.Translation = here;
        return frame;
    }

    public void DrawLayer(float behind, float ahead, GateTunnelLayer layer, int layerIndex)
    {
        float step = 1.0f / LengthSteps;
        float ringStep = 1.0f / RingSteps;
        if (layerIndex == 0)
        {
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
        }
        else if (layerIndex == 1)
        {
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
        }
        else
        {
            GameLog.Warning("Only two render layers in the jumpgate supported");
            return;
        }

        uint texture = layer.GetPipelineHandle(0);

        float startIn = behind + Progress;
        startIn = startIn < 1.0f ? startIn : 1.0f;
        float start = 0.0f < startIn ? startIn : 0.0f;
        float endIn = ahead + Progress;
        endIn = endIn < 1.0f ? endIn : 1.0f;
        float end = 0.0f < endIn ? endIn : 0.0f;
        float range = global::System.MathF.Abs(end - start);

        float stripStart = start;
        while (step > 0.0f ? stripStart < end : stripStart > end)
        {
            step *= StripGrowth;
            float next = stripStart + step;
            float stripEnd = 0.0f < next ? next : 0.0f;
            stripEnd = step > 0.0f ? (stripEnd < end ? stripEnd : end) : (end < stripEnd ? stripEnd : end);

            float farStart = global::System.MathF.Abs(stripStart - Progress) / range;
            farStart = 0.0f < farStart ? farStart : 0.0f;
            farStart = farStart < 1.0f ? farStart : 1.0f;
            float farEnd = global::System.MathF.Abs(stripEnd - Progress) / range;
            farEnd = 0.0f < farEnd ? farEnd : 0.0f;
            farEnd = farEnd < 1.0f ? farEnd : 1.0f;

            float radiusStart = Radius.Evaluate(stripStart) * layer.RadiusFactor;
            radiusStart = (radiusStart * FarRadiusFactor - radiusStart) * farStart + radiusStart;
            float radiusEnd = Radius.Evaluate(stripEnd) * layer.RadiusFactor;
            radiusEnd = (radiusEnd * FarRadiusFactor - radiusEnd) * farEnd + radiusEnd;

            Transform frameStart = FrameAt(stripStart);
            Transform frameEnd = FrameAt(stripEnd);

            float nearAlpha = layer.NearAlpha;
            float farAlpha = layer.FarAlpha;
            if (step < 0.0f)
            {
                (nearAlpha, farAlpha) = (farAlpha, nearAlpha);
            }
            float aheadStart = global::System.MathF.Abs(stripStart - start) / range + AlphaAhead;
            aheadStart = 1.0f < aheadStart ? 1.0f : aheadStart;
            float aheadEnd = global::System.MathF.Abs(stripEnd - start) / range + AlphaAhead;
            aheadEnd = 1.0f < aheadEnd ? 1.0f : aheadEnd;
            float alphaStart = (farAlpha - nearAlpha) * aheadStart + nearAlpha;
            float alphaEnd = (farAlpha - nearAlpha) * aheadEnd + nearAlpha;
            alphaStart = alphaStart * alphaStart * alphaStart;
            alphaEnd = alphaEnd * alphaEnd * alphaEnd;

            Vector colorStart = layer.Color;
            Vector colorEnd = layer.Color;
            colorStart.X += Red.Evaluate(stripStart);
            colorStart.Y += Green.Evaluate(stripStart);
            colorStart.Z += Blue.Evaluate(stripStart);
            colorEnd.X += Red.Evaluate(stripEnd);
            colorEnd.Y += Green.Evaluate(stripEnd);
            colorEnd.Z += Blue.Evaluate(stripEnd);
            colorStart *= Intensity.Evaluate(stripStart);
            colorEnd *= Intensity.Evaluate(stripEnd);

            OpenGl.BindTexture(texture);
            OpenGl.Begin(PrimitiveMode.TriangleStrip);
            for (float around = 0.0f; around <= 1.0f; around += ringStep)
            {
                float angle = around * 6.2831855f;
                Vector ringStart = frameStart.Rotate(new Vector(radiusStart * global::System.MathF.Cos(angle), radiusStart * global::System.MathF.Sin(angle), 0.0f));
                Vector ringEnd = frameEnd.Rotate(new Vector(radiusEnd * global::System.MathF.Cos(angle), radiusEnd * global::System.MathF.Sin(angle), 0.0f));

                OpenGl.TexCoord2f(around + layer.UOffset, stripStart * layer.VScale + layer.VOffset);
                OpenGl.Color4f(colorStart.X, colorStart.Y, colorStart.Z, alphaStart);
                Vector vertexStart = frameStart.Translation + ringStart;
                OpenGl.Vertex3fv(vertexStart);

                OpenGl.TexCoord2f(around + layer.UOffset, stripEnd * layer.VScale + layer.VOffset);
                OpenGl.Color4f(colorEnd.X, colorEnd.Y, colorEnd.Z, alphaEnd);
                Vector vertexEnd = frameEnd.Translation + ringEnd;
                OpenGl.Vertex3fv(vertexEnd);
            }
            OpenGl.End();
            stripStart = next;
        }
    }
}
