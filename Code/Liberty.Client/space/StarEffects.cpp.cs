
namespace Liberty.Client;
using static Liberty.Client.StarEffects_cpp;

public partial class StarPart
{
    public string name { get; set => field = Text.Fit(value, 31); } = "";
    public float radius = 1.0f;
    public Vector innerColor = new(1.0f, 1.0f, 1.0f);
    public Vector outerColor = new(1.0f, 1.0f, 1.0f);
    public float alpha = 1.0f;
    public Shape? shape;
    public bool textureAlpha = false;
}

public partial class StarSpineKey
{
    public float x = 0.0f;
    public float y = 0.0f;
    public float u = 0.0f;
    public float v = 0.0f;
    public float value = 1.0f;
    public bool updated = false;
}

public partial class StarSpines
{
    public void set_detail(float detail)
    {
        shown = FloatToInt(count * (1.0f - detail) + 0.5f);
    }

    public StarSpineKey[] ring = Arrays.New<StarSpineKey>(13);
    public StarSpineKey[] inner = Arrays.New<StarSpineKey>(12);
    public int[] diagonals = new int[12];
    public Vector innerColor;
    public Vector color;
    public Vector outerColor;
    public float radiusScale;
    public int detail;
    public int count;
    public int shown;
    public string name { get; set => field = Text.Fit(value, 31); } = "";
    public Shape? shape;
    public bool textureAlpha;
    public float fadeIn;
    public float fadeOut;
    public float interiorTween;
    public float interiorRayTween;
    public int[] limits = new int[5];
}

public partial class StarFlareBead
{
    public float position;
    public float size;
    public float r;
    public float g;
    public float b;
    public float a;
}

public partial class StarLensFlare
{
    public StdVector<StarFlareBead?> beads = new();
    public string name { get; set => field = Text.Fit(value, 31); } = "";
    public Shape? shape;
    public float minSize = 5.0f;
    public float maxSize = 800.0f;
}

public partial class StarSpine
{
    public float x;
    public float y;
    public float length;
    public float width;
    public Vector innerColor;
    public Vector outerColor;
    public float alpha;
}

public partial class StarSpineSet
{
    public StdVector<StarSpine> spines = new(() => new StarSpine());
    public string name { get; set => field = Text.Fit(value, 31); } = "";
    public Shape? shape;
    public float minSize = 1.0f;
    public float maxSize = 1000.0f;
}

public partial class StarPart
{

    public int load(string? file, string? nickname)
    {
        return ReadSection(file, "star_glow", nickname, (INI_Reader ini) =>
        {
            if (ini.is_value("shape"))
            {
                name = ini.get_value_string() ?? "";
            }
            else if (ini.is_value("scale"))
            {
                radius = (float)ini.value_num(0);
            }
            else if (ini.is_value("inner_color"))
            {
                innerColor = ReadColor(ini, 0);
            }
            else if (ini.is_value("outer_color"))
            {
                outerColor = ReadColor(ini, 0);
            }
            else if (ini.is_value("alpha"))
            {
                alpha = (float)ini.value_num(0);
            }
        });
    }

    public void draw(in Vector position, float size, in Vector up, in Vector right, float alpha)
    {
        if (shape == null)
        {
            return;
        }
        glEnable(GL_BLEND);
        if (textureAlpha)
        {
            glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendSourceAlpha, global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha);
        }
        else
        {
            glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendOne, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
        }
        glBindTexture(shape.get_rp_handle(0));

        Vector x = right * size * radius;
        Vector y = up * size * radius;
        Vector topLeft = position - x + y;
        Vector topRight = position + x + y;
        Vector bottomRight = position + x - y;
        Vector bottomLeft = position - x - y;
        Vector middle = (topLeft + topRight + bottomRight + bottomLeft) * 0.25f;
        Vector top = (topLeft + topRight) * 0.5f;
        Vector side = (bottomRight + topRight) * 0.5f;
        Vector bottom = (bottomLeft + bottomRight) * 0.5f;
        Vector other = (bottomLeft + topLeft) * 0.5f;

        float u0 = shape.u0;
        float u1 = shape.u1;
        float uMiddle = (u0 + u1) * 0.5f;
        float v0 = shape.v0;
        float v1 = shape.v1;
        float vMiddle = (v0 + v1) * 0.5f;

        glBegin(GL_TRIANGLE_FAN);
        glColor4f(innerColor.X, innerColor.Y, innerColor.Z, alpha);
        glTexCoord2f(uMiddle, vMiddle);
        glVertex3fv(middle);
        glColor4f(outerColor.X, outerColor.Y, outerColor.Z, alpha);
        glTexCoord2f(u0, v0);
        glVertex3fv(topLeft);
        glTexCoord2f(uMiddle, v0);
        glVertex3fv(top);
        glTexCoord2f(u1, v0);
        glVertex3fv(topRight);
        glTexCoord2f(u1, vMiddle);
        glVertex3fv(side);
        glTexCoord2f(u1, v1);
        glVertex3fv(bottomRight);
        glTexCoord2f(uMiddle, v1);
        glVertex3fv(bottom);
        glTexCoord2f(u0, v1);
        glVertex3fv(bottomLeft);
        glTexCoord2f(u0, vMiddle);
        glVertex3fv(other);
        glTexCoord2f(u0, v0);
        glVertex3fv(topLeft);
        glEnd();
    }
}

public partial class StarSpineKey
{

    public void update(float hidden, float rise, float fall, float scale)
    {
        updated = true;
        float target = (1.0f - hidden) * scale;
        if (target > value)
        {
            value += rise;
            if (value > target)
            {
                value = target;
            }
        }
        else if (target < value)
        {
            value -= fall;
            if (value < target)
            {
                value = target;
            }
        }
        if (value < 0.0f)
        {
            value = 0.0f;
        }
        if (value > 1.0f)
        {
            value = 1.0f;
        }
    }

    public void draw(in Vector position, float size, in Vector color, float alpha)
    {
        glColor4f(color.X, color.Y, color.Z, spineAlpha * value * alpha);
        glTexCoord2f(u, v);
        glVertex3f(size * x + position.X, size * y + position.Y, 0.0f);
    }
}

public partial class StarSpines
{
    public StarSpines()
    {
        for (int i = 0; i < diagonals.Length; i++)
        {
            diagonals[i] = 1;
        }
        innerColor = new Vector(1.0f, 1.0f, 1.0f);
        color = new Vector(1.0f, 1.0f, 1.0f);
        outerColor = new Vector(1.0f, 1.0f, 1.0f);
        interiorRayTween = 1.0f;
        fadeIn = 0.25f;
        fadeOut = 0.25f;
        textureAlpha = false;
        shape = null;
        detail = 0;
        shown = 0;
        interiorTween = 0.5f;
        radiusScale = 2.0f;
        count = 5;
        limits[0] = 8;
        limits[1] = 15;
        limits[2] = 25;
        limits[3] = 40;
        limits[4] = 60;
    }

    public int load(string? file, string? nickname)
    {
        int result = ReadSection(file, "lens_glow", nickname, (INI_Reader ini) =>
        {
            if (ini.is_value("shape"))
            {
                name = ini.get_value_string() ?? "";
            }
            else if (ini.is_value("radius_scale"))
            {
                radiusScale = (float)ini.value_num(0);
            }
            else if (ini.is_value("inner_color"))
            {
                innerColor = ReadColor(ini, 0);
            }
            else if (ini.is_value("outer_color"))
            {
                outerColor = ReadColor(ini, 0);
            }
            else if (ini.is_value("glow_fade_in_seconds"))
            {
                fadeIn = (float)ini.value_num(0);
            }
            else if (ini.is_value("glow_fade_out_seconds"))
            {
                fadeOut = (float)ini.value_num(0);
            }
            else if (ini.is_value("interior_tween"))
            {
                interiorTween = (float)ini.value_num(0);
            }
            else if (ini.is_value("interior_ray_tween"))
            {
                interiorRayTween = (float)ini.value_num(0);
            }
            else if (ini.is_value("max_LOD"))
            {
                count = DoubleToInt(ini.value_num(0));
            }
        });
        color = innerColor * (float)(1.0 - interiorTween) + outerColor * interiorTween;
        return result;
    }

    public void build()
    {
        ring[0].u = 0.5f;
        ring[0].v = 0.5f;
        ring[0].x = 0.0f;
        ring[0].y = 0.0f;
        for (int i = 1; i < 13; i++)
        {
            double angle = (i - 1) * (MathConstants.Pi / 6.0);
            float c = (float)global::System.Math.Cos(angle);
            float s = (float)global::System.Math.Sin(angle);
            ring[i].x = c;
            ring[i].y = -s;
            ring[i].u = (float)((c + 1.0) * 0.5);
            ring[i].v = (float)(0.5 - s * 0.5);
        }

        float centre = 1.0f - interiorTween;
        float outside = interiorTween;
        for (int j = 0; j < 12; j++)
        {
            inner[j].x = outside * ring[j + 1].x + centre * ring[0].x;
            inner[j].y = outside * ring[j + 1].y + centre * ring[0].y;
            inner[j].u = outside * ring[j + 1].u + centre * ring[0].u;
            inner[j].v = outside * ring[j + 1].v + centre * ring[0].v;
        }
    }

    public void update_visibility(global::Liberty.Engine.Cameras.IRenderCamera? camera, StarEffects.Star? star, float dt)
    {
        float rise = dt / fadeIn;
        float fall = dt / fadeOut;
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        int width = pane.X1 - pane.X0 + 1;
        int height = pane.Y1 - pane.Y0 + 1;
        Vector point = star.screenPoint;
        float flare = star.screenRadius;

        for (int i = 0; i < 12; i++)
        {
            ring[i].updated = false;
            inner[i].updated = false;
        }
        ring[12].updated = false;

        detail = 5;
        for (int level = 0; level < 5; level++)
        {
            if (limits[level] > flare)
            {
                detail = level;
                break;
            }
        }
        detail = detail < shown ? 0 : detail - shown;
        if (detail > count)
        {
            detail = count;
        }

        float glowSize = flare * radiusScale;
        if (glowSize < 50.0f)
        {
            glowSize = 50.0f;
        }
        Vector from = camera.Position;
        float distance = (star.@object.get_position() - from).Magnitude();

        void update_key(StarSpineKey key, in Vector p, float scale)
        {
            if (p.X > -glowSize && width + glowSize > p.X && p.Y > -glowSize && height + glowSize > p.Y)
            {
                key.update(HiddenAt(star, camera, from, distance, p), rise, fall, scale);
            }
            else
            {
                key.update(1.0f, rise, fall, scale);
            }
        }

        Vector p = point;
        p.X += flare * ring[0].x;
        p.Y += flare * ring[0].y;
        update_key(ring[0], p, 1.0f);

        int step = 14;
        int step2 = 14;
        switch (detail)
        {
            case 1:
                step = 4;
                break;
            case 2:
                step = 2;
                break;
            case 3:
                step = 2;
                step2 = 2;
                break;
            case 4:
                step = 1;
                step2 = 2;
                break;
            case 5:
                step = 1;
                step2 = 1;
                break;
        }

        if (detail > 2)
        {
            float scale = (float)((ring[0].value + 1.0) * 0.5);
            for (int i = 0; i < 12; i += step2)
            {
                p = point;
                p.X += flare * inner[i].x * interiorRayTween;
                p.Y += flare * inner[i].y * interiorRayTween;
                update_key(inner[i], p, scale);
            }
        }
        if (detail > 0)
        {
            float scale = (float)((ring[0].value + 1.0) * 0.5);
            for (int i = 1; i < 13; i += step)
            {
                p = point;
                p.X += flare * ring[i].x;
                p.Y += flare * ring[i].y;
                if (detail > 2)
                {
                    scale = (float)((inner[i - 1].value + 1.0) * 0.5);
                }
                update_key(ring[i], p, scale);
            }
        }

        static float between(float a, float b)
        {
            return (float)(a > b ? b * 0.7 + a * 0.3 : b * 0.3 + a * 0.7);
        }

        switch (detail)
        {
            case 0:
                for (int i = 1; i < 13; i++)
                {
                    ring[i].value = ring[0].value;
                }
                break;
            case 1:
            case 2:
            case 3:
            case 4:
                while (step > 1)
                {
                    int half = step / 2;
                    for (int i = 1; i < 13; i += step)
                    {
                        int next = i + step;
                        if (next > 12)
                        {
                            next -= 12;
                        }
                        ring[i + half].value = between(ring[i].value, ring[next].value);
                    }
                    step = half;
                }
                if (detail == 2)
                {
                    for (int j = 0; j < 12; j += 2)
                    {
                        inner[j].value = (float)((ring[j + 1].value + ring[0].value) * 0.5);
                    }
                }
                if (detail > 2)
                {
                    while (step2 > 1)
                    {
                        int half = step2 / 2;
                        for (int j = 0; j < 12; j += step2)
                        {
                            int next = j + step2;
                            if (next > 11)
                            {
                                next -= 12;
                            }
                            inner[j + half].value = between(inner[j].value, inner[next].value);
                        }
                        step2 = half;
                    }
                }
                break;
        }
    }

    public void fade(float dt)
    {
        float rise = dt / fadeIn;
        float fall = dt / fadeOut;
        foreach (StarSpineKey key in ring)
        {
            key.update(1.0f, rise, fall, 1.0f);
        }
        foreach (StarSpineKey key in inner)
        {
            key.update(1.0f, rise, fall, 1.0f);
        }
    }

    public void draw(StarEffects.Star? star, float alpha)
    {
        if (shape == null)
        {
            shape = StarEffects.Star.shapes.find_shape(name);
            textureAlpha = HasTextureAlpha(shape);
        }
        if (shape == null)
        {
            return;
        }

        if (textureAlpha)
        {
            glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendSourceAlpha, global::Liberty.Graphics.D3D8Values.BlendOne);
        }
        else
        {
            glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendOne, global::Liberty.Graphics.D3D8Values.BlendOne);
        }
        if (glowSolid)
        {
            glDisable(GL_BLEND);
        }

        Vector point = star.screenPoint;
        float size = radiusScale * star.screenRadius;
        glBindTexture(shape.get_rp_handle(0));
        if (detail < 3)
        {
            glBegin(GL_TRIANGLE_FAN);
            ring[0].draw(point, size, innerColor, alpha);
            for (int i = 1; i < glowRing; i++)
            {
                ring[i].draw(point, size, outerColor, alpha);
            }
            ring[1].draw(point, size, outerColor, alpha);
            glEnd();
        }
        else
        {
            glBegin(GL_TRIANGLES);
            for (int i = glowFirst; i < glowSegments; i++)
            {
                int next = i + 1;
                if (next > 11)
                {
                    next -= 12;
                }
                int first = i + 1;
                if (first > 12)
                {
                    first -= 12;
                }
                int second = i + 2;
                if (second > 12)
                {
                    second -= 12;
                }
                ChooseDiagonal(ref diagonals[i], ring[first].value, ring[second].value, inner[i].value, inner[next].value);
                if (diagonals[i] == 0)
                {
                    inner[next].draw(point, size, color, alpha);
                    inner[i].draw(point, size, color, alpha);
                    ring[first].draw(point, size, outerColor, alpha);
                    inner[next].draw(point, size, color, alpha);
                    ring[first].draw(point, size, outerColor, alpha);
                    ring[second].draw(point, size, outerColor, alpha);
                }
                else
                {
                    inner[next].draw(point, size, color, alpha);
                    inner[i].draw(point, size, color, alpha);
                    ring[second].draw(point, size, outerColor, alpha);
                    inner[i].draw(point, size, color, alpha);
                    ring[first].draw(point, size, outerColor, alpha);
                    ring[second].draw(point, size, outerColor, alpha);
                }
            }
            glEnd();
            if (drawGlowCore != 0)
            {
                glBindTexture(shape.get_rp_handle(0));
                glBegin(GL_TRIANGLE_FAN);
                ring[0].draw(point, size, innerColor, alpha);
                for (int j = 0; j < glowCore; j++)
                {
                    inner[j].draw(point, size, color, alpha);
                }
                inner[0].draw(point, size, color, alpha);
                glEnd();
            }
        }
        if (glowSolid)
        {
            glEnable(GL_BLEND);
        }
    }

    public float get_value()
    {
        if (detail == 0)
        {
            return ring[0].value;
        }
        float centre = ring[0].value;
        float sum = 0.0f;
        for (int i = 1; i < 13; i++)
        {
            sum += ring[i].value;
        }
        if (detail < 3)
        {
            return (float)((sum / 12.0) * 0.8 + centre * 0.2);
        }
        for (int j = 0; j < 12; j++)
        {
            sum += inner[j].value;
        }
        return (float)((sum / 24.0) * 0.9 + centre * 0.1);
    }
}

public partial class StarLensFlare
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public int load(string? file, string? nickname)
    {
        return ReadSection(file, "lens_flare", nickname, (INI_Reader ini) =>
        {
            if (ini.is_value("bead"))
            {
                StarFlareBead bead = new StarFlareBead();
                bead.position = ini.get_value_float(0);
                bead.size = ini.get_value_float(1);
                bead.r = ini.get_value_float(2);
                bead.g = ini.get_value_float(3);
                bead.b = ini.get_value_float(4);
                bead.a = ini.get_value_float(5);
                beads.push_back(bead);
            }
            else if (ini.is_value("min_radius"))
            {
                minSize = ini.get_value_float(0);
            }
            else if (ini.is_value("max_radius"))
            {
                maxSize = ini.get_value_float(0);
            }
            else if (ini.is_value("shape"))
            {
                name = ini.get_value_string() ?? "";
            }
        });
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, StarEffects.Star? star, float alpha)
    {
        if (shape == null)
        {
            shape = StarEffects.Star.shapes.find_shape(name);
        }
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        Vector point = star.screenPoint;
        Vector middle = new Vector((float)((pane.X0 + pane.X1) * 0.5), (float)((pane.Y0 + pane.Y1) * 0.5), 0.0f);
        float visible = (float)(1.0 - (1.0 - star.visibility) * (1.0 - star.visibility));
        float size = star.screenRadius;
        if (size > maxSize)
        {
            size = maxSize;
        }
        else if (size < minSize)
        {
            size = minSize;
        }
        int width = pane.X1 - pane.X0;
        float scale = size * visible * alpha;
        Vector d = middle - point;
        float radius = (float)(width * 0.1);
        float limit = radius * radius;
        float distance = d.MagnitudeSquared();
        float fade = 1.0f;
        if (distance < limit)
        {
            fade = distance / limit;
        }
        Vector axis = d * 3.0f;
        if (shape == null)
        {
            return;
        }

        glBindTexture(shape.get_rp_handle(0));
        glBegin(GL_QUADS);
        foreach (StarFlareBead? bead in beads)
        {
            glColor4f(bead.r, bead.g, bead.b, fade * bead.a);
            Vector center = point + axis * bead.position;
            float h = scale * bead.size;
            glTexCoord2f(0.0f, 0.0f);
            glVertex3f(center.X - h, center.Y - h, 0.0f);
            glTexCoord2f(1.0f, 0.0f);
            glVertex3f(center.X + h, center.Y - h, 0.0f);
            glTexCoord2f(1.0f, 1.0f);
            glVertex3f(center.X + h, center.Y + h, 0.0f);
            glTexCoord2f(0.0f, 1.0f);
            glVertex3f(center.X - h, center.Y + h, 0.0f);
        }
        glEnd();
    }
}

public partial class StarSpineSet
{

    public int load(string? file, string? nickname)
    {
        float radiusScale = 1.0f;
        int result = ReadSection(file, "spines", nickname, (INI_Reader ini) =>
        {
            if (ini.is_value("radius_scale"))
            {
                radiusScale = ini.get_value_float(0);
            }
            else if (ini.is_value("shape"))
            {
                name = ini.get_value_string(0) ?? "";
            }
            else if (ini.is_value("min_radius"))
            {
                minSize = ini.get_value_float(0);
            }
            else if (ini.is_value("max_radius"))
            {
                maxSize = ini.get_value_float(0);
            }
            else if (ini.is_value("spine"))
            {
                StarSpine spine = new StarSpine();
                spine.x = 0.0f;
                spine.y = 0.0f;
                spine.length = ini.get_value_float(0);
                spine.width = ini.get_value_float(1);
                spine.innerColor = ReadColor(ini, 2);
                spine.outerColor = ReadColor(ini, 5);
                spine.alpha = ini.get_value_float(8);
                spines.push_back(spine);
            }
        });

        if (result == 0)
        {
            float angle = 0.0f;
            int count = spines.size();
            float step = 2.0f * MathConstants.Pi / count;
            for (int i = 0; i < count; i++)
            {
                spines[i].x = global::System.MathF.Cos(angle);
                spines[i].y = global::System.MathF.Sin(angle);
                angle += step;
            }
        }

        foreach (StarSpine spine in spines)
        {
            spine.length *= radiusScale;
            spine.width *= radiusScale;
        }
        return result;
    }

    public void draw(StarEffects.Star? star, float alpha)
    {
        glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendSourceAlpha, global::Liberty.Graphics.D3D8Values.BlendOne);
        if (shape == null)
        {
            shape = StarEffects.Star.shapes.find_shape(name);
        }
        if (shape == null)
        {
            return;
        }

        float size = star.screenRadius;
        if (size > maxSize)
        {
            size = maxSize;
        }
        else if (size < minSize)
        {
            size = minSize;
        }
        Vector point = star.screenPoint;
        StarSpines glow = star.spines;
        float tween = glow.interiorTween;
        float inner = tween * glow.radiusScale * size;
        float outer = (float)((tween + 1.0) * (size * glow.radiusScale) * 0.5);
        float centre = glow.ring[0].value;
        int count = spines.size();

        glBindTexture(shape.get_rp_handle(0));
        glBegin(GL_QUADS);
        for (int s = 0; s < count; s++)
        {
            StarSpine spine = spines[s];
            float length = size * spine.length;
            float width = (float)(size * spine.width * 0.5);
            float x = spine.x;
            float y = spine.y;

            Vector corner(float along, float across)
            {
                return new Vector(point.X + along * x + across * y, point.Y + across * x - along * y, 0.0f);
            }

            Vector p0 = corner(0.0f, -width);
            Vector p1 = corner(inner, -width);
            Vector p2 = corner(outer, -width);
            Vector p3 = corner(length, -width);
            Vector p4 = corner(0.0f, width);
            Vector p5 = corner(inner, width);
            Vector p6 = corner(outer, width);
            Vector p7 = corner(length, width);

            float t1 = inner / length;
            float t2 = outer / length;
            float spineValue = get_spine_value(s, count, star);
            float value = (float)(((1.0 - spineBlend) * star.visibility + spineValue * spineBlend) * spine.alpha * alpha);
            float u1 = shape.u0 * (1.0f - t1) + shape.u1 * t1;
            float u2 = shape.u0 * (1.0f - t2) + shape.u1 * t2;
            Vector c1 = (1.0f - t1) * spine.innerColor + t1 * spine.outerColor;
            Vector c2 = (1.0f - t2) * spine.innerColor + t2 * spine.outerColor;

            glTexCoord2f(shape.u0, shape.v0);
            glColor4f(spine.innerColor.X, spine.innerColor.Y, spine.innerColor.Z, 0.0f);
            glVertex3fv(p0);
            glTexCoord2f(u1, shape.v0);
            glColor4f(c1.X, c1.Y, c1.Z, value * centre);
            glVertex3fv(p1);
            glTexCoord2f(u1, shape.v1);
            glColor4f(c1.X, c1.Y, c1.Z, value * centre);
            glVertex3fv(p5);
            glTexCoord2f(shape.u0, shape.v1);
            glColor4f(spine.innerColor.X, spine.innerColor.Y, spine.innerColor.Z, 0.0f);
            glVertex3fv(p4);

            glTexCoord2f(u1, shape.v0);
            glColor4f(c1.X, c1.Y, c1.Z, value * centre);
            glVertex3fv(p1);
            glTexCoord2f(u2, shape.v0);
            glColor4f(c2.X, c2.Y, c2.Z, value);
            glVertex3fv(p2);
            glTexCoord2f(u2, shape.v1);
            glColor4f(c2.X, c2.Y, c2.Z, value);
            glVertex3fv(p6);
            glTexCoord2f(u1, shape.v1);
            glColor4f(c1.X, c1.Y, c1.Z, value * centre);
            glVertex3fv(p5);

            glTexCoord2f(u2, shape.v0);
            glColor4f(c2.X, c2.Y, c2.Z, value);
            glVertex3fv(p2);
            glTexCoord2f(shape.u1, shape.v0);
            glColor4f(spine.outerColor.X, spine.outerColor.Y, spine.outerColor.Z, value);
            glVertex3fv(p3);
            glTexCoord2f(shape.u1, shape.v1);
            glColor4f(spine.outerColor.X, spine.outerColor.Y, spine.outerColor.Z, value);
            glVertex3fv(p7);
            glTexCoord2f(u2, shape.v1);
            glColor4f(c2.X, c2.Y, c2.Z, value);
            glVertex3fv(p6);
        }
        glEnd();
    }

    public float get_spine_value(int index, int count, StarEffects.Star? star)
    {
        StarSpines glow = star.spines;
        float value = 0.0f;
        int weight;
        switch (count)
        {
            case 12:
            {
                int k = index + 1;
                if (k > 12)
                {
                    k -= 12;
                }
                value = glow.ring[k].value;
                weight = 1;
                if (glow.detail > 2)
                {
                    value += glow.inner[index].value;
                    weight = 2;
                }
                value /= weight;
                break;
            }
            case 4:
            case 6:
            {
                int k = count == 6 ? index * 2 : index * 3;
                int a0 = (k + 11) % 12 + 1;
                int a1 = k + 1;
                if (a1 > 12)
                {
                    a1 -= 12;
                }
                int a2 = k + 2;
                if (a2 > 12)
                {
                    a2 -= 12;
                }
                value = (float)(glow.ring[a1].value * 2.0);
                value += glow.ring[a0].value;
                value += glow.ring[a2].value;
                weight = 4;
                if (glow.detail > 2)
                {
                    int b0 = k - 1;
                    if (b0 < 0)
                    {
                        b0 += 12;
                    }
                    int b2 = k + 1;
                    if (b2 > 11)
                    {
                        b2 -= 12;
                    }
                    value += glow.inner[b0].value;
                    value += (float)(glow.inner[k].value * 3.0);
                    value += glow.inner[b2].value;
                    weight = 9;
                }
                value /= weight;
                break;
            }
            case 2:
            {
                int k = index * 6;
                int a0 = k - 1;
                if (a0 < 1)
                {
                    a0 += 12;
                }
                int a2 = k + 1;
                if (a2 > 12)
                {
                    a2 -= 12;
                }
                int a3 = k + 2;
                if (a3 > 12)
                {
                    a3 -= 12;
                }
                value = glow.ring[a0].value;
                value += (float)(glow.ring[(k + 11) % 12 + 1].value * 2.0);
                value += (float)(glow.ring[a2].value * 4.0);
                value += (float)(glow.ring[a3].value * 2.0);
                value += glow.ring[k + 3].value;
                weight = 10;
                if (glow.detail > 2)
                {
                    int b0 = k - 2;
                    if (b0 < 0)
                    {
                        b0 += 12;
                    }
                    int b1 = k - 1;
                    if (b1 < 0)
                    {
                        b1 += 12;
                    }
                    int b3 = k + 1;
                    if (b3 > 11)
                    {
                        b3 -= 12;
                    }
                    int b4 = k + 2;
                    if (b4 > 11)
                    {
                        b4 -= 12;
                    }
                    value += glow.inner[b0].value;
                    value += (float)(glow.inner[b1].value * 3.0);
                    value += (float)(glow.inner[k].value * 6.0);
                    value += (float)(glow.inner[b3].value * 3.0);
                    value += glow.inner[b4].value;
                    weight = 24;
                }
                value /= weight;
                break;
            }
        }
        return value;
    }
}

public static partial class StarEffects
{
    public partial class Star
    {
        public Star(Solar? solar)
        {
            @object = solar;
            scale = 1000.0f;
            spines = new StarSpines();
            lensFlare = new StarLensFlare();
            spineSet = new StarSpineSet();
            intensityFadeIn = 1.0f;
            intensityFadeOut = 1.0f;
            occlusionFadeIn = 2.0f;
            occlusionFadeOut = 2.0f;
            unknown30 = 3.14159265f;
            glowPart = new StarPart();
            centerPart = null;
            glowHidden = 0.0f;
            alpha = 0.0f;
            visibility = 1.0f;
            viewPosition = new Vector(0.0f, 0.0f, 0.0f);
            screenPoint = new Vector(0.0f, 0.0f, 0.0f);
            screenRadius = 0.0f;
            spines.set_detail(sunDetail);
        }

        protected virtual void Destruct()
        {
            glowPart = null;
            centerPart = null;
            spines = null;
            lensFlare?.Delete();
            lensFlare = null;
            spineSet = null;
        }

        public void Delete() => Destruct();

        public virtual int load(string? file, string? name)
        {
            bool lensFlareFound = false;
            bool lensGlowFound = false;
            bool spinesFound = false;
            bool starGlowFound = false;
            int result = ReadSection(file, "star", name, (INI_Reader ini) =>
            {
                if (ini.is_value("radius"))
                {
                    scale = (float)ini.value_num(0);
                }
                else if (!starGlowFound && ini.is_value("star_glow"))
                {
                    starGlowFound = glowPart.load(file, ini.get_value_string()) == 0;
                }
                else if (ini.is_value("star_center"))
                {
                    centerPart = new StarPart();
                    if (centerPart.load(file, ini.get_value_string()) != 0)
                    {
                        centerPart = null;
                    }
                }
                else if (!lensFlareFound && ini.is_value("lens_flare"))
                {
                    lensFlareFound = lensFlare.load(file, ini.get_value_string()) == 0;
                }
                else if (!lensGlowFound && ini.is_value("lens_glow"))
                {
                    lensGlowFound = spines.load(file, ini.get_value_string()) == 0;
                }
                else if (!spinesFound && ini.is_value("spines"))
                {
                    spinesFound = spineSet.load(file, ini.get_value_string()) == 0;
                }
                else if (ini.is_value("intensity_fade_in"))
                {
                    intensityFadeIn = (float)ini.value_num(0);
                    if (intensityFadeIn == 0.0)
                    {
                        intensityFadeIn = 1e-7f;
                    }
                }
                else if (ini.is_value("intensity_fade_out"))
                {
                    intensityFadeOut = (float)ini.value_num(0);
                    if (intensityFadeOut == 0.0)
                    {
                        intensityFadeOut = 1e-7f;
                    }
                }
                else if (ini.is_value("zone_occlusion_fade_in"))
                {
                    occlusionFadeIn = (float)ini.value_num(0);
                    if (occlusionFadeIn == 0.0)
                    {
                        occlusionFadeIn = 1e-7f;
                    }
                }
                else if (ini.is_value("zone_occlusion_fade_out"))
                {
                    occlusionFadeOut = (float)ini.value_num(0);
                    if (occlusionFadeOut == 0.0)
                    {
                        occlusionFadeOut = 1e-7f;
                    }
                }
            });
            spines.build();
            return result;
        }

        public virtual void update(float dt)
        {
            frameTime = dt;
            float target = 1.0f - glowHidden;
            if (target > visibility)
            {
                visibility += dt / intensityFadeIn;
                if (visibility > target)
                {
                    visibility = target;
                }
            }
            else if (target < visibility)
            {
                visibility -= dt / intensityFadeOut;
                if (visibility < target)
                {
                    visibility = target;
                }
            }

            if (glowPart.shape == null)
            {
                FindPartShape(glowPart);
            }
            if (centerPart != null && centerPart.shape == null)
            {
                FindPartShape(centerPart);
            }
        }

        public virtual void draw_parts(global::Liberty.Engine.Cameras.IRenderCamera? camera, float alpha, float size)
        {
            if (!drawParts)
            {
                return;
            }
            glDisable(GL_CULL_FACE);
            glDisable(GL_DEPTH_TEST);
            glDepthMask(0);
            float znear = camera.ZNear;
            float zfar = camera.ZFar;
            EngineCamera engineCamera = (EngineCamera)camera;
            engineCamera.set_clip(znear, cameraMaxZFar);
            glCamera(camera);

            Vector position = @object.get_position();
            Vector view = position - camera.Position;
            view.Normalize();
            Vector right = Vector.Cross(view, camera.Orientation.GetJ());
            right.Normalize();
            Vector up = Vector.Cross(right, view);
            float partSize = scale * size;
            glowPart.draw(position, partSize, up, right, alpha);
            if (centerPart != null)
            {
                centerPart.draw(position, partSize, up, right, alpha * alpha);
            }

            engineCamera.set_clip(znear, zfar);
            glCamera(camera);
            glDepthMask(1);
            glEnable(GL_DEPTH_TEST);
            glEnable(GL_CULL_FACE);
        }

        public virtual void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            draw_parts(camera, 1.0f, 1.0f);
        }

        public float get_occlusion(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            GameObject? player = Space_GetPlayer();
            if (player != null)
            {
                bool inLane = false;
                player.is_using_tradelane(ref inLane);
                if (inLane)
                {
                    return 1.0f;
                }
            }

            Vector from = camera.Position;
            Vector to = @object.get_position();
            Vector point = default;
            foreach (INebula? nebula in StarSys_GetNebulae())
            {
                if (nebula.get_zone().intersect(from, to, ref point))
                {
                    return 1.0f;
                }
            }
            foreach (AsteroidField? field in Asteroid_GetFields())
            {
                if (field.zone.intersect(from, to, ref point))
                {
                    return 1.0f;
                }
            }
            return 0.0f;
        }

        public virtual void draw_first(global::Liberty.Engine.Cameras.IRenderCamera? camera, float arg1)
        {
            if (GetConfigOption(0x25) == 0 || GetConfigOption(0x24) == 0 || GetConfigOption(0x28) == 0)
            {
                return;
            }
            if (sunDetail <= 0.0f)
            {
                return;
            }

            float occlusion = get_occlusion(camera);
            if (occlusion > alpha)
            {
                alpha += frameTime / occlusionFadeOut;
                if (alpha > occlusion)
                {
                    alpha = occlusion;
                }
            }
            else if (occlusion < alpha)
            {
                alpha -= frameTime / occlusionFadeIn;
                if (alpha < occlusion)
                {
                    alpha = occlusion;
                }
            }
            if (alpha >= 1.0f)
            {
                return;
            }

            Vector position = @object.get_position();
            rayTests = 0;
            viewPosition = camera.InverseTransform * position;
            glowHidden = 1.0f - spines.get_value();
            if (!camera.PointToScreen(ref screenPoint.X, ref screenPoint.Y, ref screenDepth, position))
            {
                if (glowHidden < 1.0f)
                {
                    spines.fade(frameTime);
                }
                return;
            }

            screenPoint.Z = 0.0f;
            if (screenDepth < 0.1f)
            {
                screenDepth = 0.1f;
            }
            screenRadius = camera.Hpc * camera.ZNear * (scale / screenDepth);
            global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
            int width = pane.X1 - pane.X0 + 1;
            int height = pane.Y1 - pane.Y0 + 1;
            if (viewPosition.Z >= 0.0f)
            {
                return;
            }
            glOrtho((float)pane.X0, (float)pane.X1, (float)pane.Y1, (float)pane.Y0, -1.0f, 0.0f);

            Vector point = screenPoint;
            bool on_screen(float margin)
            {
                return point.X > -margin && width + margin > point.X && point.Y > -margin && height + margin > point.Y;
            }

            float glowSize = spines.radiusScale * screenRadius * 2.0f;
            if (glowSize < 50.0f)
            {
                glowSize = 50.0f;
            }
            bool glowVisible = on_screen(glowSize);

            float spineSize = 0.0f;
            foreach (StarSpine spine in spineSet.spines)
            {
                spineSize = spineSize < spine.length ? spine.length : spineSize;
            }
            spineSize *= screenRadius;
            bool spinesVisible = on_screen(spineSize);

            if (!spinesVisible && !glowVisible)
            {
                if (glowHidden < 1.0f)
                {
                    spines.fade(5.0f);
                }
                return;
            }
            if (glowVisible)
            {
                spines.update_visibility(camera, this, frameTime);
            }
            else if (glowHidden < 1.0f)
            {
                spines.fade(frameTime);
            }

            glEnable(GL_BLEND);
            glDisable(GL_CULL_FACE);
            glDisable(GL_DEPTH_TEST);
            if (spinesVisible && drawSpines)
            {
                spineSet.draw(this, 1.0f - alpha);
            }
            if (glowVisible && drawGlow)
            {
                spines.draw(this, 1.0f - alpha);
            }
            glEnable(GL_DEPTH_TEST);
            glEnable(GL_CULL_FACE);
            glDisable(GL_BLEND);
            glCamera(camera);
        }

        public virtual void draw_second(global::Liberty.Engine.Cameras.IRenderCamera? camera, float alpha)
        {
            if (sunDetail <= 0.0f)
            {
                return;
            }
            alpha *= 1.0f - this.alpha;
            if (alpha * visibility > 0.0f && viewPosition.Z < 0.0f)
            {
                glEnable(GL_BLEND);
                glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendSourceAlpha, global::Liberty.Graphics.D3D8Values.BlendOne);
                glDisable(GL_CULL_FACE);
                glDisable(GL_DEPTH_TEST);
                global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
                glOrtho((float)pane.X0, (float)pane.X1, (float)pane.Y1, (float)pane.Y0, -1.0f, 0.0f);
                if (drawLensFlare)
                {
                    lensFlare.draw(camera, this, alpha);
                }
                glEnable(GL_DEPTH_TEST);
                glEnable(GL_CULL_FACE);
                glDisable(GL_BLEND);
                glCamera(camera);
            }
        }

        public Vector get_center()
        {
            return @object.get_position();
        }

        public float get_radius()
        {
            float other = centerPart != null ? centerPart.radius : 0.0f;
            return (other < glowPart.radius ? glowPart.radius : other) * scale;
        }
    }
}

public static partial class Globals
{
    public static StdList<StarEffects.Star?>? StarEffects_GetStars()
    {
        return stars;
    }

    public static StarEffects.Star? StarEffects_Create(Solar? solar)
    {
        stars.push_back(new StarEffects.Star(solar));
        return stars.back();
    }

    public static void StarEffects_DestroyAll()
    {
        foreach (StarEffects.Star? star in stars)
        {
            star.Delete();
        }
        stars.clear();
    }

    public static void StarEffects_LoadShapes()
    {
        string path = "";
        GetFileSysPath(ref path, "solar\\StarArch.ini", DALib.Data);
        if (ClientDALib.Pipeline != null)
        {
            uint allow;
            ClientDALib.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.TextureAllow32Bit, out allow);
            ClientDALib.Pipeline.SetPipelineState(global::Liberty.Graphics.PipelineState.TextureAllow32Bit, 1u);
            StarEffects.Star.shapes.load(path, null);
            ClientDALib.Pipeline.SetPipelineState(global::Liberty.Graphics.PipelineState.TextureAllow32Bit, allow);
        }
    }

    public static void StarEffects_UnloadShapes()
    {
        StarEffects.Star.shapes.unload();
    }
}

internal static partial class StarEffects_cpp
{
    internal static StdList<StarEffects.Star?> stars = new();
    internal static float sunDetail;
    internal static int rayTests = 0;
    internal static float spineAlpha = 0.5f;
    internal static int glowRing = 13;
    internal static int glowFirst = 0;
    internal static int glowSegments = 12;
    internal static int drawGlowCore = 1;
    internal static int glowCore = 12;
    internal static bool glowSolid = false;
    internal static float spineBlend = 0.8f;
    internal static bool drawParts = true;
    internal static bool drawSpines = true;
    internal static bool drawGlow = true;
    internal static bool drawLensFlare = true;

    internal static bool HasTextureAlpha(Shape? shape)
    {
        PixelFormatID format = new PixelFormatID();
        if (shape != null && ClientDALib.Pipeline.GetTextureFormat(shape.get_rp_handle(0), out format.pf) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return format.is_compressed() || format.has_alpha();
        }
        return false;
    }

    internal static PhySys.RayHit[] StarEffects_IsBlocked_hits = Arrays.New<PhySys.RayHit>(6);

    internal static bool StarEffects_IsBlocked(StarEffects.Star? star, in Vector from, in Vector to, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        rayTests++;
        CSolar? solar = CSolar.cast((GameObject?)star.@object);
        CObject? player = null;
        if (Space_IsInside())
        {
            player = CObject.cast(Space_GetPlayer());
        }

        int count = PhySys.FindRayCollisions(StarSys_GetSystem(), from, to, StarEffects_IsBlocked_hits);
        float limit = star.screenRadius * 0.65f;
        for (int i = 0; i < count; i++)
        {
            CObject? @object = StarEffects_IsBlocked_hits[i].@object;
            if (@object.is_shield_part(StarEffects_IsBlocked_hits[i].part))
            {
                continue;
            }
            if (@object == solar || @object == player)
            {
                continue;
            }
            Vector view = camera.InverseTransform.RotateTranslate(@object.transform.Translation);
            if (view.Z > -0.1f)
            {
                view.Z = -0.1f;
            }
            float size = camera.Hpc * camera.ZNear * (-1.0f / view.Z) * @object.radius;
            if (size > limit)
            {
                return true;
            }
        }
        return false;
    }

    internal static int ReadSection(string? file, string? section, string? nickname, global::System.Action<INI_Reader> read)
    {
        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            return 1;
        }
        while (ini.read_header())
        {
            if (!ini.is_header(section))
            {
                continue;
            }
            while (ini.read_value())
            {
                if (!ini.is_value("nickname"))
                {
                    continue;
                }
                if (CRuntime.StrICmp(nickname, ini.get_value_string()) != 0)
                {
                    break;
                }
                while (ini.read_value())
                {
                    read(ini);
                }
                return 0;
            }
        }
        return 2;
    }

    internal static Vector ReadColor(INI_Reader ini, uint first)
    {
        float z = (float)ini.value_num(first + 2);
        float y = (float)ini.value_num(first + 1);
        float x = (float)ini.value_num(first);
        return new Vector(x, y, z);
    }

    internal static float HiddenAt(StarEffects.Star? star, global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector from, float distance, in Vector point)
    {
        Vector direction = default;
        camera.ScreenToPoint(ref direction, point.X, point.Y);
        direction.Normalize();
        Vector to = from + direction * distance;
        return StarEffects_IsBlocked(star, from, to, camera) ? 1.0f : 0.0f;
    }

    internal static int DiagonalState(float value)
    {
        if (value > 0.999f)
        {
            return 1;
        }
        if (value < 0.001f)
        {
            return -1;
        }
        return 0;
    }

    internal static void ChooseDiagonal(ref int diagonal, float a, float b, float c, float d)
    {
        int first = DiagonalState(c);
        int second = DiagonalState(d);
        if (first == second)
        {
            first = DiagonalState(a);
            second = DiagonalState(b);
            if (first == second)
            {
                return;
            }
        }
        if (first == 1)
        {
            diagonal = 0;
        }
        else if (first == -1)
        {
            diagonal = 1;
        }
        else if (second == 1)
        {
            diagonal = 1;
        }
        else
        {
            diagonal = 0;
        }
    }

    internal static void StarEffects_SetDetail(float value)
    {
        float detail = (float)(value * 1.33333);
        if (detail > 1.0)
        {
            detail = 1.0f;
        }
        sunDetail = detail;
        foreach (StarEffects.Star? star in stars)
        {
            star.spines.set_detail(detail);
        }
    }

    internal static PerfOptions.Registrar sunEffectOption;

    internal static void FindPartShape(StarPart? part)
    {
        part.shape = StarEffects.Star.shapes.find_shape(part.name);
        part.textureAlpha = HasTextureAlpha(part.shape);
    }
}
