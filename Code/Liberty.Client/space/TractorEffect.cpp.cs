
namespace Liberty.Client;
using static Liberty.Client.TractorEffect_cpp;

public partial class TractorEffect
{
    public bool init(CliTractor? tractor)
    {
        owner = tractor;

        byte[] rgb = ((Archetype_Client.CliEQTractor)tractor.tractor().EquipArch().cliObj).color;
        color = new Vector(rgb[0], rgb[1], rgb[2]) * (1.0f / 255.0f);

        line = effectShapes.find_shape("line");
        if (line == null)
        {
            return false;
        }

        bulb = effectShapes.find_shape("bulb");
        if (bulb == null)
        {
            return false;
        }

        add();
        return true;
    }

    public override float get_sphere(ref Vector center)
    {
        CETractor tractor = owner.tractor();

        center = tractor.GetSourcePos();
        return tractor.TractorArch().maxLength;
    }

    public override bool update_visibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        return visible(camera);
    }

    public override bool draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        CETractor tractor = owner.tractor();
        if (!tractor.IsFunctioning())
        {
            return false;
        }

        Vector source = tractor.GetSourcePos();

        BeamSegment beam = new BeamSegment();
        beam.color = color;
        beam.width = 0.2f;
        beam.texture = line.texture;
        beam.eye = camera.Position;
        beam.thickness = 1.0f;

        glDepthMask(0);
        glDisable(GL_CULL_FACE);
        glCamera(camera);

        int count = 0;
        foreach (TractorArm arm in tractor.arms)
        {
            if (count > MAX_ARM)
            {
                break;
            }

            CLoot? loot = arm.GetTarget();
            if (loot == null)
            {
                continue;
            }

            Vector tip = arm.GetTipPos();
            Vector dir = tip - source;
            float length = dir.Magnitude();
            dir /= length;

            Vector pos = loot.get_position();
            Vector offset = pos - source;
            float distance = offset.Magnitude();
            Vector center = default;
            float radius = loot.get_physical_radius_r(ref center);
            radius = (float)(radius * 0.2);
            distance -= radius;

            length -= distance;
            Vector end = tip;
            if (length > 0.0f)
            {
                Vector to = offset;
                if (offset.MagnitudeSquared() != 0.0f)
                {
                    to.Resize(distance);
                }
                end = source + to;
            }

            float randomY = RandomFloat(0.5f);
            float randomX = RandomFloat(0.5f);
            end += new Vector(randomX, randomY, 0.0f);

            beam.start = source;
            beam.end = end;
            beam.segment = 5.0f;
            beam.bulb = false;
            Beam_Draw(beam);

            if (length > 0.0f)
            {
                float angle = (float)(length / radius * (MathConstants.Pi * 0.8));
                Matrix3 orientation = LookMatrixYup(offset);
                pos -= dir * 0.3f;

                for (int i = 0; i < 5; i++)
                {
                    float a = RandomFloat(2 * MathConstants.Pi);
                    Vector v = new Vector(global::System.MathF.Cos(a) * global::System.MathF.Sin(angle), global::System.MathF.Sin(a) * global::System.MathF.Sin(angle), global::System.MathF.Cos(angle));
                    v = orientation * v + pos;

                    beam.start = end;
                    beam.end = v;
                    beam.segment = 1.0f;
                    beam.bulb = true;
                    beam.center = pos;
                    Beam_Draw(beam);
                }
            }
            ++count;
        }

        glDepthMask(1);
        glEnable(GL_CULL_FACE);
        glDisable(GL_BLEND);
        return true;
    }
}

internal static partial class TractorEffect_cpp
{
    internal const int MAX_ARM = 10;
}
