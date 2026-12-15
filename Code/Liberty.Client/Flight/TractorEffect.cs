using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Bases;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class TractorEffect : Effect
{
    public TractorEffect() : base(EffectType.TractorBeam)
    {
        Color = new Vector(0.0f, 0.0f, 0.0f);
        LineShape = null;
        BulbShape = null;
    }

    public override bool IsActive()
    {
        return true;
    }

    public override bool Update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        return true;
    }

    [AllowNull]
    public ClientTractor Tractor { get => field ?? throw new InvalidOperationException("The beam has no tractor."); set; }
    public Vector Color;
    public Shape? LineShape;
    public Shape? BulbShape;

    internal const int MaxArmIndex = 10;

    public bool Init(ClientTractor tractor)
    {
        Tractor = tractor;

        byte[] rgb = tractor.RequiredTractor.GetArchetype().RequireClientObject<ArchetypeClient.Tractor>().Color;
        Color = new Vector(rgb[0], rgb[1], rgb[2]) * (1.0f / 255.0f);

        LineShape = ShapeMap.Effects.FindShape("line");
        if (LineShape == null)
        {
            return false;
        }

        BulbShape = ShapeMap.Effects.FindShape("bulb");
        if (BulbShape == null)
        {
            return false;
        }

        AddToKindList();
        return true;
    }

    public override float GetSphere(ref Vector center)
    {
        TractorEquip tractor = Tractor.RequiredTractor;

        center = tractor.GetSourcePosition();
        return tractor.TractorArchetype().MaxLength;
    }

    public override bool UpdateVisibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        return Visible(camera);
    }

    public override void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        TractorEquip tractor = Tractor.RequiredTractor;
        if (!tractor.IsFunctioning())
        {
            return;
        }

        Vector source = tractor.GetSourcePosition();

        BeamSegment beam = new BeamSegment();
        beam.Color = Color;
        beam.Wander = 0.2f;
        beam.Texture = Require(LineShape).Texture;
        beam.Eye = camera.Position;
        beam.Thickness = 1.0f;

        OpenGl.DepthMask(false);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.SetCamera(camera);

        int count = 0;
        foreach (TractorArm arm in tractor.Arms)
        {
            if (count > MaxArmIndex)
            {
                break;
            }

            Loot? loot = arm.GetTarget();
            if (loot == null)
            {
                continue;
            }

            Vector tip = arm.GetTipPosition();
            Vector direction = tip - source;
            float length = direction.Magnitude();
            direction /= length;

            Vector position = loot.GetPosition();
            Vector offset = position - source;
            float distance = offset.Magnitude();
            Vector center = default;
            float radius = loot.GetPhysicalRadius(ref center);
            radius = (float)(radius * 0.2);
            distance -= radius;

            length -= distance;
            Vector end = tip;
            if (length > 0.0f)
            {
                Vector nearSide = offset;
                if (offset.MagnitudeSquared() != 0.0f)
                {
                    nearSide.Resize(distance);
                }
                end = source + nearSide;
            }

            float randomY = SpaceRandom.NextBelow(0.5f);
            float randomX = SpaceRandom.NextBelow(0.5f);
            end += new Vector(randomX, randomY, 0.0f);

            beam.Start = source;
            beam.End = end;
            beam.PieceLength = 5.0f;
            beam.Bulb = false;
            BeamSegment.Draw(beam);

            if (length > 0.0f)
            {
                float angle = (float)(length / radius * (MathConstants.Pi * 0.8));
                Matrix3 orientation = OrientationMatrices.LookYUp(offset);
                position -= direction * 0.3f;

                for (int arcIndex = 0; arcIndex < 5; arcIndex++)
                {
                    float aroundAngle = SpaceRandom.NextBelow(2 * MathConstants.Pi);
                    Vector arcEnd = new Vector(global::System.MathF.Cos(aroundAngle) * global::System.MathF.Sin(angle), global::System.MathF.Sin(aroundAngle) * global::System.MathF.Sin(angle), global::System.MathF.Cos(angle));
                    arcEnd = orientation * arcEnd + position;

                    beam.Start = end;
                    beam.End = arcEnd;
                    beam.PieceLength = 1.0f;
                    beam.Bulb = true;
                    beam.Center = position;
                    BeamSegment.Draw(beam);
                }
            }
            ++count;
        }

        OpenGl.DepthMask(true);
        OpenGl.Enable(GlCapability.CullFace);
        OpenGl.Disable(GlCapability.Blend);
    }
}
