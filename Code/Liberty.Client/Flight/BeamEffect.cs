using System;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Graphics;
using Liberty.Rendering;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Flight;

public class BeamEffect : Effect
{
    public override float GetSphere(ref Vector center)
    {
        Transform world = GetWorldTransform();
        center = world.Translation;
        return Radius;
    }

    public override bool IsActive() => true;

    public static readonly PrimitiveBuilder<PipelineVertex> Builder = new();
    public BeamArchetype? BeamLook;
    public bool Shown;
    public bool Hit;
    public bool PlayerShot;
    public float Radius;
    public float Elapsed;
    public float FadeTimeLeft;
    public float PassTime;

    public BeamEffect(EffectType kind) : base(kind)
    {
        Radius = 50.0f;
        Elapsed = -1.0f;
        FadeTimeLeft = -1.0f;
        PassTime = 0.1f;
        s_aliveCount++;
    }

    public override void Delete()
    {
        s_aliveCount--;
        base.Delete();
    }

    public override bool StartEffect(EffectArchetype? archetype)
    {
        EffectArchetype started = archetype ?? throw new InvalidOperationException("A beam effect has no archetype.");
        BeamLook = started.BeamEffect;
        if (BeamLook == null)
        {
            return false;
        }

        Kind = EffectType.CodeProjectileEffect;
        if (EffectTypes.Get(Kind) is { } effectType)
        {
            Priority = effectType.Priority;
        }
        Stopped = false;
        AddToKindList();
        if (s_texture == null)
        {
            s_texture = ShapeMap.Effects.FindShape("code_beam");
            if (s_texture == null)
            {
                Log.Warning("texture ( code_beam ) for BeamEffect not found");
                base.Stop();
                return false;
            }
        }
        return true;
    }

    public override void Stop()
    {
        if (Hit)
        {
            base.Stop();
            return;
        }
        AddToKindList();
        Detach();
        if (FadeTimeLeft < 0.0f || FadeTimeLeft > FadeTime)
        {
            FadeTimeLeft = FadeTime;
        }
    }

    public override bool UpdateVisibility(float seconds, IRenderCamera camera)
    {
        if (s_texture != null)
        {
            if (Priority >= EffectSystem.MinimumPriority)
            {
                Vector center = default;
                float radius = GetSphere(ref center);
                Vector view = camera.InverseTransform.RotateTranslate(center);
                float depth = -view.Z;
                if (depth + radius > camera.ZNear)
                {
                    EffectTypeInfo effectType = EffectTypes.Require(Kind);
                    float distance = (effectType.DrawDistanceRange[1] - effectType.DrawDistanceRange[0]) * (1.0f - EffectSystem.MinimumPriority) + effectType.DrawDistanceRange[0];
                    if (depth - radius < distance)
                    {
                        EngineCamera engineCamera = (EngineCamera)camera;
                        Shown = radius >= MathF.Abs(view.X) * engineCamera.Right.X + view.Z * engineCamera.Right.Z &&
                            radius >= MathF.Abs(view.Y) * engineCamera.Top.Y + view.Z * engineCamera.Top.Z;
                    }
                }
            }
            else
            {
                base.Stop();
            }
        }
        return Shown;
    }

    public override bool Update(float seconds, IRenderCamera? camera)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            return false;
        }
        if (!FrameTiming.IsGameSuspended())
        {
            if (Elapsed >= 0.0f)
            {
                Elapsed += seconds;
            }
            else
            {
                Elapsed = 0.0f;
            }
            if (FadeTimeLeft > 0.0f)
            {
                FadeTimeLeft -= seconds;
                if (FadeTimeLeft <= 0.0f)
                {
                    base.Stop();
                    return false;
                }
            }
        }
        return true;
    }

    public static void DrawBatch(IRenderCamera camera)
    {
        RenderPipeline? pipeline = RenderHost.Pipeline;
        pipeline.Stage(0).TextureCoordinateIndex = 0;
        MaterialStates.Modulate(ref pipeline.Stage(0));
        MaterialStates.Disable(ref pipeline.Stage(1));
        MaterialStates.VertexColor(ref pipeline.States);
        pipeline.SetTexture(0, Require(s_texture).GetPipelineHandle(0));
        pipeline.States.Clipping = true;
        pipeline.States.CullMode = CullMode.None;
        pipeline.States.ZEnable = true;
        pipeline.States.ZWriteEnable = false;
        pipeline.States.AlphaBlendEnable = true;
        pipeline.States.SourceBlend = BlendFactor.One;
        pipeline.States.DestinationBlend = BlendFactor.One;
        bool lighting = pipeline.States.Lighting;
        pipeline.States.Lighting = false;
        PipelineExtensions.SetModelView(pipeline, camera.InverseTransform);

        Builder.SetPipeline(pipeline);
        Builder.EndIndexed();
        Builder.SetPipeline(null);

        pipeline.States.Lighting = lighting;
        pipeline.States.AlphaBlendEnable = false;
        pipeline.States.ZWriteEnable = true;
        pipeline.States.CullMode = CullMode.Clockwise;
        pipeline.States.ColorVertex = false;
    }

    public override void Draw(IRenderCamera? camera)
    {
        Shown = false;
        if (!ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            return;
        }

        Transform world = Transform.Identity;
        GetWorldTransform(ref world);
        float traveled = 1.0f;
        if (Elapsed < PassTime)
        {
            traveled = Elapsed / PassTime;
        }
        float fade = 1.0f;
        if (FadeTimeLeft > 0.0f)
        {
            fade = FadeTimeLeft / FadeTime;
            if (fade <= 0.0f)
            {
                return;
            }
        }

        if (!Hit && traveled != 0.0f)
        {
            switch (RequiredLook.Type)
            {
                case BeamType.Spear:
                    DrawSpear(world, traveled, fade);
                    break;
                case BeamType.Bolt:
                    DrawBolt(world, traveled, fade);
                    break;
            }
            return;
        }
        DrawSpear(world, 0.0f, fade);
    }

    public void DrawSpear(in Transform world, float traveled, float fade)
    {
        float width = RequiredLook.CoreWidth;
        if (traveled == 0.0f && PlayerShot && !Space.IsInside())
        {
            width = RequiredLook.FlashSize;
        }
        float head = RequiredLook.HeadWidth;
        if (head < width)
        {
            head = width;
        }
        float tip = RequiredLook.TipLength - width;
        float tail = RequiredLook.TailLength - width;

        Vector coreX = new Vector(width, 0.0f, 0.0f);
        Vector coreY = new Vector(0.0f, width, 0.0f);
        Vector headX = new Vector(head, 0.0f, 0.0f);
        Vector headY = new Vector(0.0f, head, 0.0f);
        Vector front = new Vector(0.0f, 0.0f, -(tip * traveled + width));
        Vector back = new Vector(0.0f, 0.0f, tail * traveled + width);
        Vector center = world.Translation;
        Vector coreRight = world * coreX;
        Vector coreLeft = world * -coreX;
        Vector coreUp = world * coreY;
        Vector coreDown = world * -coreY;
        Vector headRight = world * headX;
        Vector headLeft = world * -headX;
        Vector headUp = world * headY;
        Vector headDown = world * -headY;
        Vector tipPoint = world * front;
        Vector tailPoint = world * back;

        float headStart = 0.0f, headEnd = 0.0f;
        TextureRange(RequiredLook.HeadTexture == BeamHeadTexture.Ball, 0.0f, 0.5f, 0.5f, 1.0f, ref headStart, ref headEnd);
        float middle = (headStart + headEnd) * 0.5f;
        float trailStart = 0.0f, trailEnd = 0.0f;
        TextureRange(RequiredLook.TrailTexture == BeamTrailTexture.Thin, 0.0f, 0.45f, 0.55f, 1.0f, ref trailStart, ref trailEnd);
        float headBrightness = fade * RequiredLook.HeadBrightness;
        float trailBrightness = fade * RequiredLook.TrailBrightness;

        Builder.Color3f(headBrightness * RequiredLook.CoreColor.X, headBrightness * RequiredLook.CoreColor.Y, headBrightness * RequiredLook.CoreColor.Z);
        Builder.TexCoord2f(0.75f, middle);
        ushort headCenterVertex = Builder.Vertex3f(center.X, center.Y, center.Z);
        Builder.Color3f(headBrightness * RequiredLook.OuterColor.X, headBrightness * RequiredLook.OuterColor.Y, headBrightness * RequiredLook.OuterColor.Z);
        Builder.TexCoord2f(0.5f, headStart);
        ushort headRightVertex = Builder.Vertex3f(headRight.X, headRight.Y, headRight.Z);
        Builder.TexCoord2f(0.5f, headEnd);
        ushort headUpVertex = Builder.Vertex3f(headUp.X, headUp.Y, headUp.Z);
        Builder.TexCoord2f(1.0f, headEnd);
        ushort headLeftVertex = Builder.Vertex3f(headLeft.X, headLeft.Y, headLeft.Z);
        Builder.TexCoord2f(1.0f, headStart);
        ushort headDownVertex = Builder.Vertex3f(headDown.X, headDown.Y, headDown.Z);

        Builder.Color3f(trailBrightness * RequiredLook.CoreColor.X, trailBrightness * RequiredLook.CoreColor.Y, trailBrightness * RequiredLook.CoreColor.Z);
        Builder.TexCoord2f(0.0f, trailStart);
        ushort trailCenterVertex = Builder.Vertex3f(center.X, center.Y, center.Z);
        Builder.Color3f(trailBrightness * RequiredLook.TipColor.X, trailBrightness * RequiredLook.TipColor.Y, trailBrightness * RequiredLook.TipColor.Z);
        Builder.TexCoord2f(0.25f, trailEnd);
        ushort tipVertex = Builder.Vertex3f(tipPoint.X, tipPoint.Y, tipPoint.Z);
        Builder.Color3f(trailBrightness * RequiredLook.TailColor.X, trailBrightness * RequiredLook.TailColor.Y, trailBrightness * RequiredLook.TailColor.Z);
        Builder.TexCoord2f(0.25f, trailEnd);
        ushort tailVertex = Builder.Vertex3f(tailPoint.X, tailPoint.Y, tailPoint.Z);
        Builder.Color3f(trailBrightness * RequiredLook.OuterColor.X, trailBrightness * RequiredLook.OuterColor.Y, trailBrightness * RequiredLook.OuterColor.Z);
        Builder.TexCoord2f(0.25f, trailStart);
        ushort coreRightVertex = Builder.Vertex3f(coreRight.X, coreRight.Y, coreRight.Z);
        ushort coreLeftVertex = Builder.Vertex3f(coreLeft.X, coreLeft.Y, coreLeft.Z);
        ushort coreUpVertex = Builder.Vertex3f(coreUp.X, coreUp.Y, coreUp.Z);
        ushort coreDownVertex = Builder.Vertex3f(coreDown.X, coreDown.Y, coreDown.Z);

        Builder.IndexTriangle(headCenterVertex, headRightVertex, headUpVertex);
        Builder.IndexTriangle(headCenterVertex, headLeftVertex, headUpVertex);
        Builder.IndexTriangle(headCenterVertex, headLeftVertex, headDownVertex);
        Builder.IndexTriangle(headCenterVertex, headRightVertex, headDownVertex);
        Builder.IndexTriangle(trailCenterVertex, tipVertex, coreRightVertex);
        Builder.IndexTriangle(trailCenterVertex, tipVertex, coreLeftVertex);
        Builder.IndexTriangle(trailCenterVertex, tipVertex, coreUpVertex);
        Builder.IndexTriangle(trailCenterVertex, tipVertex, coreDownVertex);
        Builder.IndexTriangle(trailCenterVertex, tailVertex, coreRightVertex);
        Builder.IndexTriangle(trailCenterVertex, tailVertex, coreLeftVertex);
        Builder.IndexTriangle(trailCenterVertex, tailVertex, coreUpVertex);
        Builder.IndexTriangle(trailCenterVertex, tailVertex, coreDownVertex);
    }

    public void DrawBolt(in Transform world, float traveled, float fade)
    {
        float width = RequiredLook.CoreWidth;
        if (traveled == 0.0f)
        {
            width = RequiredLook.FlashSize;
        }
        float head = RequiredLook.HeadWidth;
        if (head < width)
        {
            head = width;
        }
        float tip = RequiredLook.TipLength - width;
        float tail = RequiredLook.TailLength - width;
        float core = RequiredLook.CoreLength;
        if (tip < 0.0f)
        {
            tip = 0.0f;
        }
        if (tail < 0.0f)
        {
            tail = 0.0f;
        }
        if (core < 0.0f)
        {
            core = 0.0f;
        }

        Vector coreX = new Vector(width, 0.0f, 0.0f);
        Vector coreY = new Vector(0.0f, width, 0.0f);
        Vector headX = new Vector(head, 0.0f, 0.0f);
        Vector headY = new Vector(0.0f, head, 0.0f);
        Vector offset = new Vector(0.0f, 0.0f, core * traveled);
        Vector front = new Vector(0.0f, 0.0f, -(tip * traveled + width));
        Vector back = new Vector(0.0f, 0.0f, tail * traveled + width);
        Vector center = world.Translation;
        Vector coreRight = world * coreX;
        Vector coreLeft = world * -coreX;
        Vector coreUp = world * coreY;
        Vector coreDown = world * -coreY;
        Vector headRight = world * headX;
        Vector headLeft = world * -headX;
        Vector headUp = world * headY;
        Vector headDown = world * -headY;
        Vector tipPoint = world * front;
        Vector tailPoint = world * (back + offset);
        Vector coreEnd = world * offset;
        Vector coreEndRight = world * (coreX + offset);
        Vector coreEndLeft = world * (-coreX + offset);
        Vector coreEndUp = world * (coreY + offset);
        Vector coreEndDown = world * (-coreY + offset);

        float headStart = 0.0f, headEnd = 0.0f;
        TextureRange(RequiredLook.HeadTexture == BeamHeadTexture.Ball, 0.0f, 0.5f, 0.5f, 1.0f, ref headStart, ref headEnd);
        float middle = (headStart + headEnd) * 0.5f;
        float trailStart = 0.0f, trailEnd = 0.0f;
        TextureRange(RequiredLook.TrailTexture == BeamTrailTexture.Thin, 0.0f, 0.45f, 0.55f, 1.0f, ref trailStart, ref trailEnd);
        float headBrightness = fade * RequiredLook.HeadBrightness;
        float trailBrightness = fade * RequiredLook.TrailBrightness;

        Builder.Color3f(headBrightness * RequiredLook.CoreColor.X, headBrightness * RequiredLook.CoreColor.Y, headBrightness * RequiredLook.CoreColor.Z);
        Builder.TexCoord2f(0.75f, middle);
        ushort headCenterVertex = Builder.Vertex3f(center.X, center.Y, center.Z);
        Builder.Color3f(headBrightness * RequiredLook.OuterColor.X, headBrightness * RequiredLook.OuterColor.Y, headBrightness * RequiredLook.OuterColor.Z);
        Builder.TexCoord2f(0.5f, headStart);
        ushort headRightVertex = Builder.Vertex3f(headRight.X, headRight.Y, headRight.Z);
        Builder.TexCoord2f(1.0f, headStart);
        ushort headUpVertex = Builder.Vertex3f(headUp.X, headUp.Y, headUp.Z);
        Builder.TexCoord2f(1.0f, headEnd);
        ushort headLeftVertex = Builder.Vertex3f(headLeft.X, headLeft.Y, headLeft.Z);
        Builder.TexCoord2f(0.5f, headEnd);
        ushort headDownVertex = Builder.Vertex3f(headDown.X, headDown.Y, headDown.Z);

        Builder.Color3f(trailBrightness * RequiredLook.CoreColor.X, trailBrightness * RequiredLook.CoreColor.Y, trailBrightness * RequiredLook.CoreColor.Z);
        Builder.TexCoord2f(0.0f, trailEnd);
        ushort trailCenterVertex = Builder.Vertex3f(center.X, center.Y, center.Z);
        Builder.Color3f(trailBrightness * RequiredLook.TipColor.X, trailBrightness * RequiredLook.TipColor.Y, trailBrightness * RequiredLook.TipColor.Z);
        Builder.TexCoord2f(0.25f, trailStart);
        ushort tipVertex = Builder.Vertex3f(tipPoint.X, tipPoint.Y, tipPoint.Z);
        Builder.Color3f(trailBrightness * RequiredLook.OuterColor.X, trailBrightness * RequiredLook.OuterColor.Y, trailBrightness * RequiredLook.OuterColor.Z);
        Builder.TexCoord2f(0.25f, trailEnd);
        ushort coreRightVertex = Builder.Vertex3f(coreRight.X, coreRight.Y, coreRight.Z);
        ushort coreLeftVertex = Builder.Vertex3f(coreLeft.X, coreLeft.Y, coreLeft.Z);
        ushort coreUpVertex = Builder.Vertex3f(coreUp.X, coreUp.Y, coreUp.Z);
        ushort coreDownVertex = Builder.Vertex3f(coreDown.X, coreDown.Y, coreDown.Z);
        Builder.Color3f(trailBrightness * RequiredLook.SecondaryCoreColor.X, trailBrightness * RequiredLook.SecondaryCoreColor.Y,
            trailBrightness * RequiredLook.SecondaryCoreColor.Z);
        Builder.TexCoord2f(0.0f, trailStart);
        ushort coreEndVertex = Builder.Vertex3f(coreEnd.X, coreEnd.Y, coreEnd.Z);
        Builder.Color3f(trailBrightness * RequiredLook.TailColor.X, trailBrightness * RequiredLook.TailColor.Y, trailBrightness * RequiredLook.TailColor.Z);
        Builder.TexCoord2f(0.25f, trailEnd);
        ushort tailVertex = Builder.Vertex3f(tailPoint.X, tailPoint.Y, tailPoint.Z);
        Builder.Color3f(trailBrightness * RequiredLook.SecondaryOuterColor.X, trailBrightness * RequiredLook.SecondaryOuterColor.Y,
            trailBrightness * RequiredLook.SecondaryOuterColor.Z);
        Builder.TexCoord2f(0.25f, trailStart);
        ushort coreEndRightVertex = Builder.Vertex3f(coreEndRight.X, coreEndRight.Y, coreEndRight.Z);
        ushort coreEndLeftVertex = Builder.Vertex3f(coreEndLeft.X, coreEndLeft.Y, coreEndLeft.Z);
        ushort coreEndUpVertex = Builder.Vertex3f(coreEndUp.X, coreEndUp.Y, coreEndUp.Z);
        ushort coreEndDownVertex = Builder.Vertex3f(coreEndDown.X, coreEndDown.Y, coreEndDown.Z);

        Builder.IndexTriangle(headCenterVertex, headRightVertex, headUpVertex);
        Builder.IndexTriangle(headCenterVertex, headLeftVertex, headUpVertex);
        Builder.IndexTriangle(headCenterVertex, headLeftVertex, headDownVertex);
        Builder.IndexTriangle(headCenterVertex, headRightVertex, headDownVertex);
        Builder.IndexTriangle(trailCenterVertex, tipVertex, coreRightVertex);
        Builder.IndexTriangle(trailCenterVertex, tipVertex, coreLeftVertex);
        Builder.IndexTriangle(trailCenterVertex, tipVertex, coreUpVertex);
        Builder.IndexTriangle(trailCenterVertex, tipVertex, coreDownVertex);
        Builder.IndexQuad(trailCenterVertex, coreEndVertex, coreEndRightVertex, coreRightVertex);
        Builder.IndexQuad(trailCenterVertex, coreEndVertex, coreEndLeftVertex, coreLeftVertex);
        Builder.IndexQuad(trailCenterVertex, coreEndVertex, coreEndUpVertex, coreUpVertex);
        Builder.IndexQuad(trailCenterVertex, coreEndVertex, coreEndDownVertex, coreDownVertex);
        Builder.IndexTriangle(coreEndVertex, tailVertex, coreEndRightVertex);
        Builder.IndexTriangle(coreEndVertex, tailVertex, coreEndLeftVertex);
        Builder.IndexTriangle(coreEndVertex, tailVertex, coreEndUpVertex);
        Builder.IndexTriangle(coreEndVertex, tailVertex, coreEndDownVertex);
    }

    public void SetSpeed(float speed)
    {
        if (BeamLook != null)
        {
            PassTime = (BeamLook.CoreLength + BeamLook.TailLength + 7.5f) / speed;
        }
        else
        {
            PassTime = 50.0f / speed;
        }
    }

    internal const float FadeTime = 0.3f;
    internal static Shape? s_texture;
    private BeamArchetype RequiredLook => BeamLook ?? throw new InvalidOperationException("The beam effect has no look.");
    internal static int s_aliveCount;

    internal static void TextureRange(bool first, float firstStart, float firstEnd, float secondStart, float secondEnd, ref float start, ref float end)
    {
        if (first)
        {
            start = firstStart;
            end = firstEnd;
        }
        else
        {
            start = secondStart;
            end = secondEnd;
        }
    }
}
