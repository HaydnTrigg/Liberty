using System;
using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class StarEffects
{
    public class Star
    {
        public static ShapeMap Shapes = new();

        public SpaceObject SolarObject;

        public float Scale;

        public StarPart? CenterPart;

        public readonly StarPart GlowPart;

        public readonly StarLensGlow LensGlow;

        public readonly StarLensFlare LensFlare;

        public readonly StarSpineSet SpineSet;

        public float IntensityFadeIn;

        public float IntensityFadeOut;

        public float OcclusionFadeIn;

        public float OcclusionFadeOut;

        public float OcclusionFade;

        public float GlowHidden;

        public float FrameTime;

        public float Visibility;

        public Vector ViewPosition;

        public float ScreenDepth;

        public Vector ScreenPoint;

        public float ScreenRadius;

        internal static bool s_drawParts = true;
        internal static bool s_drawSpines = true;
        internal static bool s_drawGlow = true;
        internal static bool s_drawLensFlare = true;

        public Star(ClientSolar solar)
        {
            SolarObject = solar;
            Scale = 1000.0f;
            LensGlow = new StarLensGlow();
            LensFlare = new StarLensFlare();
            SpineSet = new StarSpineSet();
            IntensityFadeIn = 1.0f;
            IntensityFadeOut = 1.0f;
            OcclusionFadeIn = 2.0f;
            OcclusionFadeOut = 2.0f;
            GlowPart = new StarPart();
            CenterPart = null;
            GlowHidden = 0.0f;
            OcclusionFade = 0.0f;
            Visibility = 1.0f;
            ViewPosition = new Vector(0.0f, 0.0f, 0.0f);
            ScreenPoint = new Vector(0.0f, 0.0f, 0.0f);
            ScreenRadius = 0.0f;
            LensGlow.SetDetail(s_sunDetail);
        }

        protected virtual void Destruct()
        {
            CenterPart = null;
            LensFlare.Delete();
        }

        public void Delete() => Destruct();

        public virtual void Load(string file, string name)
        {
            bool lensFlareFound = false;
            bool lensGlowFound = false;
            bool spinesFound = false;
            bool starGlowFound = false;
            ReadSection(file, "star", name, (IniFileReader ini) =>
            {
                if (ini.IsValue("radius"))
                {
                    Scale = (float)ini.GetValueNumber(0);
                }
                else if (!starGlowFound && ini.IsValue("star_glow"))
                {
                    starGlowFound = GlowPart.Load(file, ini.GetValueString()) == SectionLoadResult.Found;
                }
                else if (ini.IsValue("star_center"))
                {
                    CenterPart = new StarPart();
                    if (CenterPart.Load(file, ini.GetValueString()) != SectionLoadResult.Found)
                    {
                        CenterPart = null;
                    }
                }
                else if (!lensFlareFound && ini.IsValue("lens_flare"))
                {
                    lensFlareFound = LensFlare.Load(file, ini.GetValueString()) == SectionLoadResult.Found;
                }
                else if (!lensGlowFound && ini.IsValue("lens_glow"))
                {
                    lensGlowFound = LensGlow.Load(file, ini.GetValueString()) == SectionLoadResult.Found;
                }
                else if (!spinesFound && ini.IsValue("spines"))
                {
                    spinesFound = SpineSet.Load(file, ini.GetValueString()) == SectionLoadResult.Found;
                }
                else if (ini.IsValue("intensity_fade_in"))
                {
                    IntensityFadeIn = (float)ini.GetValueNumber(0);
                    if (IntensityFadeIn == 0.0)
                    {
                        IntensityFadeIn = 1e-7f;
                    }
                }
                else if (ini.IsValue("intensity_fade_out"))
                {
                    IntensityFadeOut = (float)ini.GetValueNumber(0);
                    if (IntensityFadeOut == 0.0)
                    {
                        IntensityFadeOut = 1e-7f;
                    }
                }
                else if (ini.IsValue("zone_occlusion_fade_in"))
                {
                    OcclusionFadeIn = (float)ini.GetValueNumber(0);
                    if (OcclusionFadeIn == 0.0)
                    {
                        OcclusionFadeIn = 1e-7f;
                    }
                }
                else if (ini.IsValue("zone_occlusion_fade_out"))
                {
                    OcclusionFadeOut = (float)ini.GetValueNumber(0);
                    if (OcclusionFadeOut == 0.0)
                    {
                        OcclusionFadeOut = 1e-7f;
                    }
                }
            });
            LensGlow.Build();
        }

        public virtual void Update(float seconds)
        {
            FrameTime = seconds;
            float target = 1.0f - GlowHidden;
            if (target > Visibility)
            {
                Visibility += seconds / IntensityFadeIn;
                if (Visibility > target)
                {
                    Visibility = target;
                }
            }
            else if (target < Visibility)
            {
                Visibility -= seconds / IntensityFadeOut;
                if (Visibility < target)
                {
                    Visibility = target;
                }
            }

            if (GlowPart.Shape == null)
            {
                StarPart.FindShape(GlowPart);
            }
            if (CenterPart != null && CenterPart.Shape == null)
            {
                StarPart.FindShape(CenterPart);
            }
        }

        public virtual void DrawParts(global::Liberty.Engine.Cameras.IRenderCamera camera, float alpha, float size)
        {
            if (!s_drawParts)
            {
                return;
            }
            OpenGl.Disable(GlCapability.CullFace);
            OpenGl.Disable(GlCapability.DepthTest);
            OpenGl.DepthMask(false);
            float nearClip = camera.ZNear;
            float farClip = camera.ZFar;
            EngineCamera engineCamera = (EngineCamera)camera;
            engineCamera.SetClip(nearClip, CameraDistances.MaxZFar);
            OpenGl.SetCamera(camera);

            Vector position = SolarObject.GetPosition();
            Vector view = position - camera.Position;
            view.Normalize();
            Vector right = Vector.Cross(view, camera.Orientation.GetJ());
            right.Normalize();
            Vector upAxis = Vector.Cross(right, view);
            float partSize = Scale * size;
            GlowPart.Draw(position, partSize, upAxis, right, alpha);
            if (CenterPart != null)
            {
                CenterPart.Draw(position, partSize, upAxis, right, alpha * alpha);
            }

            engineCamera.SetClip(nearClip, farClip);
            OpenGl.SetCamera(camera);
            OpenGl.DepthMask(true);
            OpenGl.Enable(GlCapability.DepthTest);
            OpenGl.Enable(GlCapability.CullFace);
        }

        public virtual void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            DrawParts(camera, 1.0f, 1.0f);
        }

        public float GetOcclusion(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            ClientGameObject? player = Space.GetPlayer();
            if (player != null)
            {
                bool inLane = false;
                player.IsUsingTradelane(ref inLane);
                if (inLane)
                {
                    return 1.0f;
                }
            }

            Vector from = camera.Position;
            Vector starPosition = SolarObject.GetPosition();
            Vector point = default;
            foreach (INebula? nebula in CurrentSystem.GetNebulae())
            {
                if (nebula.RequiredZone.Intersect(from, starPosition, ref point))
                {
                    return 1.0f;
                }
            }
            foreach (AsteroidField? asteroidField in AsteroidFields.GetAll())
            {
                if (asteroidField.RequiredZone.Intersect(from, starPosition, ref point))
                {
                    return 1.0f;
                }
            }
            return 0.0f;
        }

        public virtual void DrawFirst(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            if (!ClientConfig.IsOptionOn(ConfigOption.Effects) || !ClientConfig.IsOptionOn(ConfigOption.Sun) || !ClientConfig.IsOptionOn(ConfigOption.SunEffects))
            {
                return;
            }
            if (s_sunDetail <= 0.0f)
            {
                return;
            }

            float occlusion = GetOcclusion(camera);
            if (occlusion > OcclusionFade)
            {
                OcclusionFade += FrameTime / OcclusionFadeOut;
                if (OcclusionFade > occlusion)
                {
                    OcclusionFade = occlusion;
                }
            }
            else if (occlusion < OcclusionFade)
            {
                OcclusionFade -= FrameTime / OcclusionFadeIn;
                if (OcclusionFade < occlusion)
                {
                    OcclusionFade = occlusion;
                }
            }
            if (OcclusionFade >= 1.0f)
            {
                return;
            }

            Vector position = SolarObject.GetPosition();
            ViewPosition = camera.InverseTransform * position;
            GlowHidden = 1.0f - LensGlow.GetValue();
            if (!camera.PointToScreen(ref ScreenPoint.X, ref ScreenPoint.Y, ref ScreenDepth, position))
            {
                if (GlowHidden < 1.0f)
                {
                    LensGlow.Fade(FrameTime);
                }
                return;
            }

            ScreenPoint.Z = 0.0f;
            if (ScreenDepth < 0.1f)
            {
                ScreenDepth = 0.1f;
            }
            ScreenRadius = camera.HorizontalProjectionConstant * camera.ZNear * (Scale / ScreenDepth);
            global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
            int width = pane.Right - pane.Left + 1;
            int height = pane.Bottom - pane.Top + 1;
            if (ViewPosition.Z >= 0.0f)
            {
                return;
            }
            OpenGl.Ortho((float)pane.Left, (float)pane.Right, (float)pane.Bottom, (float)pane.Top, -1.0f, 0.0f);

            Vector point = ScreenPoint;
            bool OnScreen(float margin)
            {
                return point.X > -margin && width + margin > point.X && point.Y > -margin && height + margin > point.Y;
            }

            float glowSize = LensGlow.RadiusScale * ScreenRadius * 2.0f;
            if (glowSize < 50.0f)
            {
                glowSize = 50.0f;
            }
            bool glowVisible = OnScreen(glowSize);

            float spineSize = 0.0f;
            foreach (StarSpine spine in SpineSet.Spines)
            {
                spineSize = spineSize < spine.Length ? spine.Length : spineSize;
            }
            spineSize *= ScreenRadius;
            bool spinesVisible = OnScreen(spineSize);

            if (!spinesVisible && !glowVisible)
            {
                if (GlowHidden < 1.0f)
                {
                    LensGlow.Fade(5.0f);
                }
                return;
            }
            if (glowVisible)
            {
                LensGlow.UpdateVisibility(camera, this, FrameTime);
            }
            else if (GlowHidden < 1.0f)
            {
                LensGlow.Fade(FrameTime);
            }

            OpenGl.Enable(GlCapability.Blend);
            OpenGl.Disable(GlCapability.CullFace);
            OpenGl.Disable(GlCapability.DepthTest);
            if (spinesVisible && s_drawSpines)
            {
                SpineSet.Draw(this, 1.0f - OcclusionFade);
            }
            if (glowVisible && s_drawGlow)
            {
                LensGlow.Draw(this, 1.0f - OcclusionFade);
            }
            OpenGl.Enable(GlCapability.DepthTest);
            OpenGl.Enable(GlCapability.CullFace);
            OpenGl.Disable(GlCapability.Blend);
            OpenGl.SetCamera(camera);
        }

        public virtual void DrawSecond(global::Liberty.Engine.Cameras.IRenderCamera camera, float alpha)
        {
            if (s_sunDetail <= 0.0f)
            {
                return;
            }
            alpha *= 1.0f - this.OcclusionFade;
            if (alpha * Visibility > 0.0f && ViewPosition.Z < 0.0f)
            {
                OpenGl.Enable(GlCapability.Blend);
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.One);
                OpenGl.Disable(GlCapability.CullFace);
                OpenGl.Disable(GlCapability.DepthTest);
                global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
                OpenGl.Ortho((float)pane.Left, (float)pane.Right, (float)pane.Bottom, (float)pane.Top, -1.0f, 0.0f);
                if (s_drawLensFlare)
                {
                    LensFlare.Draw(camera, this, alpha);
                }
                OpenGl.Enable(GlCapability.DepthTest);
                OpenGl.Enable(GlCapability.CullFace);
                OpenGl.Disable(GlCapability.Blend);
                OpenGl.SetCamera(camera);
            }
        }

        public Vector GetCenter()
        {
            return SolarObject.GetPosition();
        }

        public float GetRadius()
        {
            float centerRadius = CenterPart != null ? CenterPart.Radius : 0.0f;
            return (centerRadius < GlowPart.Radius ? GlowPart.Radius : centerRadius) * Scale;
        }
    }

    public static List<StarEffects.Star> GetStars()
    {
        return s_stars;
    }

    public static StarEffects.Star Create(ClientSolar solar)
    {
        StarEffects.Star star = new(solar);
        s_stars.Add(star);
        return star;
    }

    public static void DestroyAll()
    {
        foreach (StarEffects.Star star in s_stars)
        {
            star.Delete();
        }
        s_stars.Clear();
    }

    public static void LoadShapes()
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, "solar\\StarArch.ini", global::Liberty.Files.FileSystems.DataFolder.Files);
        if (RenderHost.Started)
        {
            uint allow;
            RenderHost.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.TextureAllow32Bit, out allow);
            RenderHost.Pipeline.SetPipelineState(global::Liberty.Graphics.PipelineState.TextureAllow32Bit, 1u);
            StarEffects.Star.Shapes.Load(path, null);
            RenderHost.Pipeline.SetPipelineState(global::Liberty.Graphics.PipelineState.TextureAllow32Bit, allow);
        }
    }

    public static void UnloadShapes()
    {
        StarEffects.Star.Shapes.Unload();
    }

    internal static List<StarEffects.Star> s_stars = [];

    internal static float s_sunDetail;

    internal static bool HasTextureAlpha(Shape? shape)
    {
        PixelFormatId format = new PixelFormatId();
        if (shape != null && RenderHost.Pipeline.GetTextureFormat(shape.GetPipelineHandle(0), out format.Format) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return format.IsCompressed() || format.HasAlpha();
        }
        return false;
    }

    internal static SectionLoadResult ReadSection(string file, string? section, string? nickname, global::System.Action<IniFileReader> read)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            return SectionLoadResult.CannotOpen;
        }
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader(section))
            {
                continue;
            }
            while (ini.ReadValue())
            {
                if (!ini.IsValue("nickname"))
                {
                    continue;
                }
                if (!string.Equals(nickname, ini.GetValueString(), StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }
                while (ini.ReadValue())
                {
                    read(ini);
                }
                return SectionLoadResult.Found;
            }
        }
        return SectionLoadResult.NoSection;
    }

    internal static Vector ReadColor(IniFileReader ini, uint first)
    {
        float z = (float)ini.GetValueNumber(first + 2);
        float y = (float)ini.GetValueNumber(first + 1);
        float x = (float)ini.GetValueNumber(first);
        return new Vector(x, y, z);
    }

    internal static void SetDetail(float value)
    {
        float detail = (float)(value * 1.33333);
        if (detail > 1.0)
        {
            detail = 1.0f;
        }
        s_sunDetail = detail;
        foreach (StarEffects.Star star in s_stars)
        {
            star.LensGlow.SetDetail(detail);
        }
    }
}
