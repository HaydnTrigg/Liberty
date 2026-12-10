
namespace Liberty.Client;
using static Liberty.Client.SpaceTerrainRenderComp_cpp;

public partial class FieldPiece
{
    public int start;
    public int end;
    public Vector position;
    public float radius;
}

public partial class GroupCell
{
    public GroupCell()
    {
        frontColor = new Vector(1.0f, 1.0f, 1.0f);
        backColor = new Vector(0.2f, 0.2f, 0.2f);
        fade = 1.0f;
        halfHeight = 1000.0f;
        facing = true;
    }

    public Vector position;
    public float halfHeight;
    public Vector normal;
    public Vector frontColor;
    public Vector backColor;
    public float fade;
    public bool facing;
}

public partial class CloudPuff
{
    public CloudPuff()
    {
        placed = false;
        hidden = false;
    }

    public Vector position;
    public Vector color;
    public float size;
    public int shape;
    public Vector flashPosition;
    public Vector flashUp;
    public float flashTime;
    public float flash;
    public float flashRandom;
    public Vector drift;
    public bool placed;
    public bool hidden;
    public float depth;
}

public partial class VertexStream
{
    public VertexStream()
    {
        data = default;
        offset = 0;
        stride = 0;
    }

    public void next()
    {
        offset += (int)stride;
    }

    public ref Vector vector()
    {
        return ref global::System.Runtime.InteropServices.MemoryMarshal.AsRef<Vector>(data.Locked<byte>(offset + 3 * sizeof(float)).Slice(offset));
    }

    public ref uint dword()
    {
        return ref global::System.Runtime.InteropServices.MemoryMarshal.AsRef<uint>(data.Locked<byte>(offset + sizeof(uint)).Slice(offset));
    }

    public global::System.Span<float> floats()
    {
        return global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(data.Locked<byte>(offset + 2 * sizeof(float)).Slice(offset));
    }

    public global::Liberty.Graphics.VertexAcquire data;
    public int offset;
    public uint stride;
}

public partial class VertexBatch
{
    public VertexBatch(uint format)
    {
        this.format = format;
        pipeline = null;
        buffers = null;
        reset();
    }

    protected virtual void Destruct()
    {
        set_buffers(null, null);
    }

    public void Delete() => Destruct();

    public void reset()
    {
        count = 0;
        color = 0xFFFFFFFF;
        u = 0.0f;
        v = 0.0f;
    }

    public void set_buffers(global::Liberty.Graphics.RenderPipeline? rp, global::Liberty.Graphics.RenderPipeline? vb)
    {
        if (pipeline != null)
        {
            pipeline = null;
        }
        if (buffers != null)
        {
            buffers = null;
        }
        if (rp != null)
        {
            pipeline = rp;
        }
        if (vb != null)
        {
            buffers = vb;
        }
    }

    public bool begin(int vertices)
    {
        reset();
        if (vertices == 0)
        {
            return false;
        }
        if (buffers!.AcquireVertexBuffer(format, (uint)vertices, out acquired) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        SetStreams(positions, colors, uvs, acquired, acquired.VertexFormat);
        return true;
    }

    public void end()
    {
        buffers!.ReleaseVertexBuffer(acquired.VertexBuffer);
        if (count != 0)
        {
            pipeline!.DrawVertexBuffer(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, acquired.VertexBuffer, acquired.Offset, (uint)count);
        }
    }

    public void texcoord(float s, float t)
    {
        u = s;
        v = t;
    }

    public void set_color(float r, float g, float b, float a)
    {
        color = ColorARGB(r, g, b, a);
    }

    public void vertex(float x, float y, float z)
    {
        count++;
        positions.vector() = new Vector(x, y, z);
        positions.next();
        colors.dword() = color;
        colors.next();
        uvs.floats()[0] = u;
        uvs.floats()[1] = v;
        uvs.next();
    }

    public uint format;
    public global::Liberty.Graphics.RenderPipeline? pipeline;
    public global::Liberty.Graphics.RenderPipeline? buffers;
    public global::Liberty.Graphics.VertexAcquire acquired;
    public int count;
    public float u;
    public float v;
    public uint color;
    public VertexStream positions = new();
    public VertexStream colors = new();
    public VertexStream uvs = new();
}

public partial class GroupCell
{
    public void update_fade(in Vector camera, float nearOut, float nearIn, float farIn, float farOut)
    {
        Vector delta = camera - position;
        float distance = delta.MagnitudeSquared();
        bool tooNear = false;
        if (distance > nearIn)
        {
            if (distance < farIn)
            {
                fade = 1.0f;
            }
            else if (distance > farOut)
            {
                fade = 0.0f;
            }
            else
            {
                fade = (farOut - distance) / (farOut - farIn);
            }
        }
        else if (distance < nearOut)
        {
            fade = 0.0f;
            tooNear = true;
        }
        else
        {
            fade = (distance - nearOut) / (nearIn - nearOut);
        }

        if (fade > 0.0f || tooNear)
        {
            Vector direction = delta * (float)(1.0 / global::System.Math.Sqrt(distance));
            float cosine = Vector.Dot(direction, normal);
            facing = cosine > 0.0f;
            cosine = global::System.MathF.Abs(cosine);
            if (cosine < EDGE_FADE_OUT)
            {
                fade = 0.0f;
            }
            else if (cosine < EDGE_FADE_IN)
            {
                fade = (cosine - EDGE_FADE_OUT) * fade * (1.0f / (EDGE_FADE_IN - EDGE_FADE_OUT));
            }
        }
    }
}

public partial class PieceGroup
{
    public PieceGroup()
    {
        diffuse = new Vector(1.0f, 1.0f, 1.0f);
        ambient = new Vector(1.0f, 1.0f, 1.0f);
        colorShift = new Vector(1.0f, 1.0f, 1.0f);
        color = new Vector(0.0f, 0.0f, 0.0f);
        shape = null;
        zone = null;
        cells = null;
        cellCount = 0;
        height = 1000.0f;
        fadeNearOut = 1500.0f;
        fadeNearIn = 2500.0f;
        fadeFarIn = 100000.0f;
        fadeFarOut = 130000.0f;
        offset = 0;
        offsetPercent = false;
        textureAspect = 1.0f;
        vertIncrease = 1;
        pieces = null;
        count = 0;
        cullMode = 0;
        first = 0;
        nearFraction = 1.0f;
    }

    protected virtual void Destruct()
    {
        cells = null;
        cellCount = 0;
        pieces = null;
        count = 0;
    }

    public void Delete() => Destruct();

    public void load(INI_Reader ini, ShapeMap shapes)
    {
        lit = false;
        unlitFrames = 0;
        ambientIntensity = 1.0f;
        count = 1;
        while (ini.read_value())
        {
            if (ini.is_value("shape"))
            {
                shape = shapes.find_shape(ini.get_value_string());
            }
            else if (ini.is_value("texture_aspect"))
            {
                textureAspect = (float)(ini.value_num(0) * 1.15);
            }
            else if (ini.is_value("height"))
            {
                height = (float)ini.value_num(0);
            }
            else if (ini.is_value("offset_dist"))
            {
                offsetPercent = false;
                offset = (float)ini.value_num(0);
            }
            else if (ini.is_value("offset_percent"))
            {
                offsetPercent = true;
                offset = (float)ini.value_num(0);
            }
            else if (ini.is_value("color_shift"))
            {
                colorShift.X = (float)ini.value_num(0);
                colorShift.Y = (float)ini.value_num(1);
                colorShift.Z = (float)ini.value_num(2);
            }
            else if (ini.is_value("fade"))
            {
                fadeNearOut = (float)ini.value_num(0);
                fadeNearIn = (float)ini.value_num(1);
                fadeFarIn = (float)ini.value_num(2);
                fadeFarOut = (float)ini.value_num(3);
            }
            else if (ini.is_value("vert_increase"))
            {
                int value = DoubleToInt(ini.value_num(0));
                vertIncrease = value < 1 ? 1 : value;
            }
            else if (ini.is_value("render_parts"))
            {
                int value = DoubleToInt(ini.value_num(0));
                count = value < 1 ? 1 : value;
            }
            else if (ini.is_value("cull_mode"))
            {
                cullMode = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("ambient_intensity"))
            {
                ambientIntensity = (float)ini.value_num(0);
            }
        }
    }

    public void build()
    {
        if (cells != null)
        {
        }
        lit = false;
        unlitFrames = 0;

        Vector size = zone!.get_size();
        if (size.Z < 0.1f)
        {
            size.Z = size.X;
        }
        cellCount = FloatToInt((size.X + size.Z) * MathConstants.Pi / (textureAspect * height) + 0.5f) * vertIncrease;
        cells = Arrays.New<GroupCell>(cellCount);
        fadeNearOut *= height;
        fadeNearIn *= height;
        fadeFarIn *= height;
        fadeFarOut *= height;
        height *= 0.5f;

        Vector radius = zone.get_size();
        Matrix3 orientation = zone.get_orientation();
        Vector position = zone.get_position();
        if (radius.Z < 0.1f)
        {
            radius.Z = radius.X;
        }
        if (offsetPercent)
        {
            radius = radius * offset;
        }
        else
        {
            radius = radius - new Vector(offset, offset, offset);
        }

        for (int i = 0; i < cellCount; i++)
        {
            float angle = (float)i / cellCount * (2.0f * MathConstants.Pi);
            Vector local = new Vector(global::System.MathF.Cos(angle) * radius.X, 0.0f, global::System.MathF.Sin(angle) * radius.Z);
            cells[i].position = orientation * local + position;
            cells[i].halfHeight = height;
        }

        Vector up = new Vector(0.0f, 1.0f, 0.0f);
        for (int i = 0; i < cellCount; i++)
        {
            int prev = i - 1;
            if (prev < 0)
            {
                prev += cellCount;
            }
            int next = i + 1;
            if (next >= cellCount)
            {
                next -= cellCount;
            }
            Vector a = Vector.Cross(up, cells[next].position - cells[i].position);
            a.Normalize();
            Vector b = Vector.Cross(up, cells[i].position - cells[prev].position);
            b.Normalize();
            Vector normal = a + b;
            normal.Normalize();
            cells[i].normal = normal;
        }

        if (count > cellCount * 0.5f)
        {
            count = FloatToInt(cellCount * 0.5f);
        }
        pieces = Arrays.New<FieldPiece>(count);
        float step = (float)cellCount / count;
        float t = 0.0f;
        int end = 0;
        for (int i = 0; i < count; i++)
        {
            t += step;
            pieces[i].start = end;
            end = FloatToInt(t + 0.0001f);
            pieces[i].end = end;
        }

        for (int i = 0; i < count; i++)
        {
            int start = pieces[i].start;
            int last = pieces[i].end;
            int span = last - start;
            int mid = start - FloatToInt(span * -0.5f);
            if (mid >= cellCount)
            {
                mid -= cellCount;
            }
            if (span % 2 != 0)
            {
                pieces[i].position = cells[mid].position;
            }
            else
            {
                Vector a = cells[mid].position;
                if (++mid >= cellCount)
                {
                    mid -= cellCount;
                }
                pieces[i].position = (a + cells[mid].position) * 0.5f;
            }
            int j = start < cellCount ? start : start - cellCount;
            int k = last < cellCount ? last : last - cellCount;
            float r1 = (pieces[i].position - cells[j].position).Magnitude();
            float r2 = (pieces[i].position - cells[k].position).Magnitude();
            pieces[i].radius = r2 < r1 ? r1 : r2;
        }
    }

    public partial class light_zone_Sun
    {
        public Vector direction;
        public Vector color;
    }

    public void light_zone()
    {
        Vector position = zone!.get_position();
        global::System.Span<EngineLight?> lights = new EngineLight?[16];
        int found = GameLight_Find(lights, 16, position, 100.0f, false);
        if (found == 0)
        {
            return;
        }

        global::Liberty.Client.RGB rgb = StarSys_GetAmbient();
        Vector light = new Vector(rgb.r, rgb.g, rgb.b);
        light = light / 255.0f;
        light = light + color;
        light = modulate(light, ambient);

        light_zone_Sun[] suns = Arrays.New<light_zone_Sun>(4);
        int n = 0;
        for (int i = 0; i < found && n < 4; i++)
        {
            if (lights[i]!.type == EngineLight.DIRECTIONAL)
            {
                lights[i]!.illuminate(position, ref suns[n].direction, ref light, ref suns[n].color);
                suns[n].direction.Normalize();
                n++;
            }
        }
        light = light * ambientIntensity;

        for (int c = 0; c < cellCount; c++)
        {
            Vector front = light;
            Vector back = light;
            for (int k = 0; k < n; k++)
            {
                float dot = Vector.Dot(suns[k].direction, cells![c].normal);
                if (dot > -LIGHT_WRAP)
                {
                    back = back + modulate(suns[k].color, diffuse) * ((LIGHT_WRAP + dot) / (LIGHT_WRAP + 1.0f));
                }
                dot = -dot;
                if (dot > -LIGHT_WRAP)
                {
                    front = front + modulate(suns[k].color, diffuse) * ((dot + LIGHT_WRAP) / (LIGHT_WRAP + 1.0f));
                }
            }
            saturate(ref front);
            saturate(ref back);
            cells![c].frontColor = front;
            cells[c].backColor = back;
        }
        lit = true;
    }

    public void update(in Vector camera)
    {
        if (!lit && ++unlitFrames > 1)
        {
            light_zone();
        }
        if (nearFraction < 0.001)
        {
            return;
        }
        float nearOut = fadeNearOut * fadeNearOut;
        float nearIn = fadeNearIn * fadeNearIn;
        float farIn = fadeFarIn * fadeFarIn;
        float farOut = fadeFarOut * fadeFarOut;
        for (int i = 0; i < cellCount; i++)
        {
            cells![i].update_fade(camera, nearOut, nearIn, farIn, farOut);
        }
    }

    public void draw_piece(in Vector camera, int piece)
    {
        if (!lit)
        {
            light_zone();
        }
        int i = piece - first;
        if (i >= count || i < 0)
        {
            i = 0;
        }
        if (nearFraction < 0.01f)
        {
            return;
        }

        float step = 1.0f / vertIncrease;
        if (shape != null)
        {
            glBindTexture(shape.get_rp_handle(0));
        }
        int row = 0;
        int next = 1;
        int end = pieces![i].end;
        glBegin(GL_TRIANGLES);
        for (int side = 0; side < 2; side++)
        {
            if (side + 1 == cullMode)
            {
                continue;
            }
            for (int j = pieces[i].start; j < end; j++, row++, next++)
            {
                if (next > vertIncrease)
                {
                    row -= vertIncrease;
                    next -= vertIncrease;
                }
                int k = j + 1;
                if (k >= cellCount)
                {
                    k -= cellCount;
                }
                GroupCell a = cells![j];
                GroupCell b = cells[k];
                bool bothFacing = a.facing && b.facing;
                if (side == 0 ? bothFacing : !bothFacing)
                {
                    continue;
                }

                float fadeA = a.fade;
                float fadeB = b.fade;
                Vector colorA;
                if (a.facing)
                {
                    if (cullMode == 2)
                    {
                        fadeA = 0.0f;
                    }
                    colorA = a.frontColor;
                }
                else
                {
                    if (cullMode == 1)
                    {
                        fadeA = 0.0f;
                    }
                    colorA = a.backColor;
                }
                Vector colorB;
                if (b.facing)
                {
                    if (cullMode == 2)
                    {
                        fadeB = 0.0f;
                    }
                    colorB = b.frontColor;
                }
                else
                {
                    if (cullMode == 1)
                    {
                        fadeB = 0.0f;
                    }
                    colorB = b.backColor;
                }
                if (fadeA < 0.01f && fadeB < 0.01f)
                {
                    continue;
                }
                fadeA = nearFraction < fadeA ? nearFraction : fadeA;
                fadeB = nearFraction < fadeB ? nearFraction : fadeB;

                float v0 = row * step;
                float v1 = next * step;
                float h = a.halfHeight;
                Vector a0 = new Vector(a.position.X, a.position.Y - h, a.position.Z);
                Vector a1 = new Vector(a.position.X, a.position.Y + h, a.position.Z);
                Vector b0 = new Vector(b.position.X, b.position.Y - h, b.position.Z);
                Vector b1 = new Vector(b.position.X, b.position.Y + h, b.position.Z);
                glColor4f(colorA.X, colorA.Y, colorA.Z, fadeA);
                glTexCoord2f(v0, 1.0f);
                glVertex3fv(a1);
                glTexCoord2f(v0, 0.0f);
                glVertex3fv(a0);
                glColor4f(colorB.X, colorB.Y, colorB.Z, fadeB);
                glTexCoord2f(v1, 0.0f);
                glVertex3fv(b0);
                glTexCoord2f(v1, 0.0f);
                glVertex3fv(b0);
                glTexCoord2f(v1, 1.0f);
                glVertex3fv(b1);
                glColor4f(colorA.X, colorA.Y, colorA.Z, fadeA);
                glTexCoord2f(v0, 1.0f);
                glVertex3fv(a1);
            }
        }
        glEnd();
    }

    public Vector get_piece_pos(int piece)
    {
        int i = piece - first;
        if (i < 0)
        {
            i = 0;
        }
        return pieces![i].position;
    }

    public float get_piece_radius(int piece)
    {
        int i = piece - first;
        if (i < 0)
        {
            i = 0;
        }
        return pieces![i].radius;
    }

    public void set_lighting(in Vector diffuse, in Vector ambient)
    {
        this.diffuse = modulate(colorShift, diffuse);
        this.ambient = modulate(colorShift, ambient);
        saturate(ref this.diffuse);
        saturate(ref this.ambient);
    }

    public void set_color(in Vector color)
    {
        this.color = color;
    }
}

public partial class AsteroidBillboards
{
    public void load(INI_Reader ini, ShapeMap shapes)
    {
        fadePercent = 0.3f;
        loaded = true;
        while (ini.read_value())
        {
            if (ini.is_value("shape"))
            {
                shape = shapes.find_shape(ini.get_value_string());
            }
            else if (ini.is_value("count"))
            {
                count = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("size"))
            {
                minSize = (float)ini.value_num(0);
                maxSize = (float)ini.value_num(1);
                if (maxSize < minSize)
                {
                    (minSize, maxSize) = (maxSize, minSize);
                }
            }
            else if (ini.is_value("start_dist"))
            {
                startDist = (float)ini.value_num(0);
            }
            else if (ini.is_value("fade_dist_percent"))
            {
                float value = (float)ini.value_num(0);
                fadePercent = 1.0f < value ? 1.0f : value < 0.0f ? 0.0f : value;
            }
            else if (ini.is_value("ambient_intensity"))
            {
                ambientIntensity = (float)ini.value_num(0);
            }
            else if (ini.is_value("color_shift"))
            {
                colorShift = ini.get_vector();
            }
        }
    }

    public void build()
    {
        if (rocks != null)
        {
        }
        if (!loaded)
        {
            return;
        }
        rockCount = FloatToInt(count * density);
        if (rockCount <= 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/SpaceTerrainRenderComp.cpp", 885,
                "Billboard rock count is not > 0  If we have no rocks to draw, this instance should not exist");
            rocks = null;
            rockCount = 0;
            return;
        }
        rocks = Arrays.New<BillboardRock>(rockCount);
        float sizeRange = maxSize - minSize;
        float share = (float)(1.0 / rockCount);
        for (int i = 0; i < rockCount; i++)
        {
            rocks[i].position = new Vector(0.0f, 0.0f, 0.0f);
            rocks[i].size = (CRuntime.rand() * sizeRange / 32768.0f + minSize) * 0.5f;
            rocks[i].alpha = 1.0f;
            rocks[i].shown = true;
            for (int f = 0; f < rocks[i].flips.Length; f++)
            {
                rocks[i].flips[f] = RandomBool();
            }
            rocks[i].share = i * share;
        }
        if (startDist > 0.0f)
        {
            float distance = distanceScale * startDist;
            double t = global::System.Math.Tan(VIEW_ANGLE);
            sphereRadius = (float)(distance * t / (1.0 - t));
            sphereDistance = sphereRadius + distance;
            fadeDistance = sphereRadius * fadePercent;
        }
        if (shape != null && ClientDALib.Pipeline!.IsTexture(shape.get_rp_handle(0)) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            shape = null;
        }
    }

    public bool in_range(in Vector position)
    {
        if (zone == null)
        {
            return true;
        }
        float reach = (sphereDistance + sphereRadius) * 1.25f;
        Vector offset = position - zone.get_position();
        float radius = zone.get_radius() + reach;
        float distance = offset.MagnitudeSquared();
        if (distance > radius * radius)
        {
            return false;
        }
        distance = global::System.MathF.Sqrt(distance);
        offset = offset * (1.0f / distance);
        return distance - zone.get_edge_distance(offset) <= reach;
    }

    public void light_corners(in Vector position, in Vector normal, in Vector axisB, in Vector axisA, ref Vector center, ref Vector colorA, ref Vector colorNegA, ref Vector colorB, ref Vector colorNegB)
    {
        global::System.Span<EngineLight?> lights = new EngineLight?[16];
        int found = GameLight_Find(lights, 16, position, 100.0f, false);
        byte[] rgb = new byte[3];
        EngineLight.get_ambient(rgb);
        colorA = new Vector(rgb[0], rgb[1], rgb[2]);
        colorA = colorA * (ambientIntensity / 255.0f);
        colorA = modulate(colorA, ambient);
        colorA = modulate(colorA, colorShift);
        center = colorNegA = colorB = colorNegB = colorA;

        int n = 0;
        for (int i = 0; i < found && n < maxSuns; i++)
        {
            EngineLight? sun = lights[i];
            if (sun!.type != EngineLight.DIRECTIONAL)
            {
                continue;
            }
            Vector direction = default;
            Vector color = default;
            Vector light = new Vector(0.0f, 0.0f, 0.0f);
            sun.illuminate(position, ref direction, ref light, ref color);
            color = modulate(color, diffuse);
            colorA = colorA + light;
            colorA = colorA + color * CornerLight(normal, axisA, direction);
            colorNegA = colorNegA + light;
            colorNegA = colorNegA + color * CornerLight(normal, -axisA, direction);
            colorB = colorB + light;
            colorB = colorB + color * CornerLight(normal, axisB, direction);
            colorNegB = colorNegB + light;
            colorNegB = colorNegB + color * CornerLight(normal, -axisB, direction);
            center = center + light;
            center = center + color * CornerLight(normal, new Vector(0.0f, 0.0f, 0.0f), direction);
            n++;
        }
        saturate(ref colorA);
        saturate(ref colorNegA);
        saturate(ref colorB);
        saturate(ref colorNegB);
        saturate(ref center);
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, Exclusion.AsteroidExclusionZoneMgr? exclusions, int excludeType)
    {
        Vector position = camera!.Position;
        Vector forward = -camera.Orientation.GetK();
        Vector center = position + forward * sphereDistance;
        Vector right = Vector.Cross(forward, upAxis);
        float inv_m = (float)(1.0f / global::System.Math.Sqrt(right.X * right.X + right.Y * right.Y + right.Z * right.Z));
        right.X *= inv_m;
        right.Y *= inv_m;
        right.Z *= inv_m;
        upAxis = Vector.Cross(right, forward);
        inv_m = (float)(1.0f / global::System.Math.Sqrt(upAxis.X * upAxis.X + upAxis.Y * upAxis.Y + upAxis.Z * upAxis.Z));
        upAxis.X *= inv_m;
        upAxis.Y *= inv_m;
        upAxis.Z *= inv_m;

        Vector colorA = default;
        Vector colorNegA = default;
        Vector colorB = default;
        Vector colorNegB = default;
        Vector centerColor = default;
        if (GetConfigOption((int)CONFIG_LIGHTING) != 0)
        {
            light_corners(position, forward, upAxis, right, ref centerColor, ref colorA, ref colorNegA, ref colorB, ref colorNegB);
        }
        else
        {
            colorA = colorNegA = colorB = colorNegB = centerColor = diffuse;
        }

        Vector cornerColor(BillboardRock rock)
        {
            int corner = (rock.flips[0] ? 1 : 0) + (rock.flips[1] ? 1 : 0) * 2;
            switch (corner)
            {
                case 1:
                    return colorNegA;
                case 2:
                    return colorB;
                case 3:
                    return colorNegB;
                default:
                    return colorA;
            }
        }

        if (shape == null)
        {
            return;
        }

        double reach = sphereRadius * sphereRadius;
        bool cut = ((EngineCamera)camera).cut;
        double fadeSquared = (double)fadeDistance * fadeDistance;
        double fade = 1.0 / fadeSquared;
        double inner = reach - fadeSquared;

        global::Liberty.Graphics.RenderPipeline? rp = ClientDALib.Pipeline;
        global::Liberty.Rendering.PipelineExtensions.SetModelView(rp!, camera.InverseTransform);
        rp!.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        uint alphaRef = 0;
        rp.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaRef);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 0x80);
        rp.SetTexture(0, shape.get_rp_handle(0));
        rp.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
        set_texture_stage_states(rp, 0, modulate_stage_states);
        set_texture_stage_states(rp, 1, disabled_stage_states);
        set_render_states(rp, vertex_color_states);
        set_render_states(rp, unlit_opaque_states);

        bool place(BillboardRock rock)
        {
            if (zone != null && zone.get_immersion(rock.position) == 0.0f)
            {
                rock.shown = false;
                return false;
            }
            if (exclusions != null)
            {
                float share = -1.0f;
                if (exclusions.is_excluded(rock.position, (Exclusion.ExcludeObjectType)excludeType, ref share))
                {
                    rock.shown = false;
                    return false;
                }
                if (rock.share > (share > 0.0f ? share : fieldShare))
                {
                    rock.shown = false;
                }
            }
            return true;
        }

        int fading = 0;
        rockBatch.set_buffers(rp, ClientDALib.Pipeline);
        if (rockBatch.begin(rockCount * 3))
        {
            for (int i = 0; i < rockCount; i++)
            {
                BillboardRock rock = rocks![i];
                double distance;
                if (cut)
                {
                    rock.position = center + random_inside_sphere(sphereRadius);
                    rock.shown = true;
                    if (!place(rock))
                    {
                        continue;
                    }
                    distance = (rock.position - center).MagnitudeSquared();
                }
                else
                {
                    distance = (rock.position - center).MagnitudeSquared();
                    if (distance > reach + 10.0)
                    {
                        rock.shown = true;
                        rock.position = center + random_on_unit_sphere() * sphereRadius;
                        rock.alpha = 0.0f;
                        place(rock);
                        continue;
                    }
                }

                if (!rock.shown)
                {
                    continue;
                }
                float depth = Vector.Dot(forward, rock.position - position);
                if (depth > sphereDistance)
                {
                    float narrowing = 1.0f - (sphereRadius - (depth - sphereDistance)) / sphereRadius;
                    float scale = 1.0f < narrowing ? 1.0f : narrowing;
                    float edge = ((1.0f - fadePercent) * scale * 0.5f + fadePercent) * sphereRadius;
                    edge = edge * edge;
                    if (distance > reach - edge)
                    {
                        rock.alpha = (float)((reach - distance) / edge);
                    }
                    else
                    {
                        rock.alpha = 1.0f;
                    }
                }
                else if (distance > inner)
                {
                    rock.alpha = (float)((reach - distance) * fade);
                }
                else
                {
                    rock.alpha = 1.0f;
                }

                if (rock.alpha < 0.02f)
                {
                    continue;
                }
                if (depth < maximum)
                {
                    if (depth < minimum)
                    {
                        rock.alpha = 0.0f;
                    }
                    else
                    {
                        rock.alpha *= (depth - minimum) / (maximum - minimum);
                    }
                }
                if (rock.alpha < 1.0f)
                {
                    fading++;
                    continue;
                }
                draw_rock(rock, right, upAxis, cornerColor(rock), centerColor);
            }
            rockBatch.end();

            if (fading > 0)
            {
                rp.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
                rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 5);
                set_render_states(rp, unlit_translucent_states);
                if (rockBatch.begin(fading * 3))
                {
                    int drawn = 0;
                    for (int i = 0; i < rockCount; i++)
                    {
                        BillboardRock rock = rocks![i];
                        if (!rock.shown || rock.alpha >= 1.0f || rock.alpha <= 0.02f)
                        {
                            continue;
                        }
                        if (++drawn > fading)
                        {
                            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/SpaceTerrainRenderComp.cpp", 1205,
                                "asteroid billboard render count mistake");
                        }
                        else
                        {
                            draw_rock(rock, right, upAxis, cornerColor(rock), centerColor);
                        }
                    }
                    rockBatch.end();
                }
            }
        }

        rockBatch.set_buffers(null, null);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullClockwise);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaRef);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
        set_render_states(rp, no_vertex_color_states);
        set_render_states(rp, lit_opaque_states);
    }

    public void draw_rock(BillboardRock? rock, in Vector right, in Vector up, in Vector color, in Vector centerColor)
    {
        Vector a = rock!.size * 2.0f * right;
        Vector b = rock.size * 2.0f * up;
        rockBatch.set_color(color.X, color.Y, color.Z, rock.alpha);

        float u0;
        float v0;
        float u1;
        float v1;
        switch ((rock.flips[0] ? 1 : 0) + (rock.flips[1] ? 1 : 0) * 2)
        {
            case 0:
                u0 = 0.0f;
                v0 = 0.0f;
                u1 = 1.0f;
                v1 = 0.0f;
                break;
            case 1:
                u0 = 1.0f;
                v0 = 0.0f;
                u1 = 1.0f;
                v1 = 1.0f;
                break;
            case 2:
                u0 = 1.0f;
                v0 = 1.0f;
                u1 = 0.0f;
                v1 = 1.0f;
                break;
            default:
                u0 = 0.0f;
                v0 = 1.0f;
                u1 = 0.0f;
                v1 = 0.0f;
                break;
        }

        Vector side = rock.flips[2] ? a : b;
        Vector @out = rock.flips[2] ? b : a;
        if (rock.flips[3])
        {
            @out = @out * -1.0f;
        }

        Vector p0 = rock.position - side;
        Vector p1 = rock.position + side;
        Vector p2 = rock.position + @out;
        rockBatch.texcoord(u0, v0);
        rockBatch.vertex(p0.X, p0.Y, p0.Z);
        rockBatch.texcoord(u1, v1);
        rockBatch.vertex(p1.X, p1.Y, p1.Z);
        rockBatch.set_color(centerColor.X, centerColor.Y, centerColor.Z, rock.alpha);
        rockBatch.texcoord(0.5f, 0.5f);
        rockBatch.vertex(p2.X, p2.Y, p2.Z);
    }

    public void set_range(float a, float b)
    {
        maximum = a < b ? b : a;
        minimum = b < a ? b : a;
    }

    public void set_lighting(in Vector diffuse, in Vector ambient)
    {
        this.diffuse = modulate(colorShift, diffuse);
        this.ambient = ambient;
        saturate(ref this.diffuse);
        saturate(ref this.ambient);
    }

    public void set_intensity(float intensity)
    {
        density = (1.0f - intensity) * 0.25f + intensity;
        float scale = intensity * intensity;
        distanceScale = (1.0f - scale) * 0.75f + scale;
        build();
    }
}

public partial class CloudPuff
{
    public void init(in Vector position, float radius, in Vector colorA, in Vector colorB, global::System.ReadOnlySpan<float> weights, int shapeCount)
    {
        this.position = position;
        size = RandRange(0.8f, 1.2f) * radius;
        color = colorA + (colorB - colorA) * (CRuntime.rand() * (1.0f / 32768));
        shape = CRuntime.rand() * shapeCount / 32768;
        float pick = (float)frand();
        float sum = 0.0f;
        for (int i = 0; i < shapeCount; i++)
        {
            sum += weights[i];
            if (pick < sum)
            {
                shape = i;
                break;
            }
        }
        depth = 0;
        flashTime = -1.0f;
    }
}

public partial class RingClouds
{
    public RingClouds()
    {
        puffs = null;
        puffCount = 0;
        density = 1.0f;
        count = 0;
        radiusScale = 1.0f;
        center = new Vector(0.0f, 0.0f, 0.0f);
        owner = null;
        loaded = false;
        disableBatcher = 0;
    }

    protected virtual void Destruct()
    {
        unload();
    }

    public void Delete() => Destruct();

    public void load(INI_Reader ini, ShapeMap shapes)
    {
        unload();
        zwriteClouds = 0;
        noCloudBlend = 0;
        disableLightningFlash = 0;
        disableLightningBolts = 0;
        disableClouds = 0;
        upAxis = new Vector(1.0f, 1.0f, 0.0f);
        upAxis.Normalize();

        lightningSize = 1.0f;
        lightningIntensity = 1.0f;
        puffRadius = 50.0f;
        puffMaxAlpha = 0.75f;
        lightningDuration = 0.0f;
        puffDrift = 0.0f;
        maxDistance = 1500.0f;
        lightRange = 0.0f;
        shapeCount = 0;
        for (int w = 0; w < weights.Length; w++)
        {
            weights[w] = 1.0f;
        }
        nearFade[0] = 50.0f;
        nearFade[1] = 100.0f;
        fadeFull = 0.1f;
        fadeCount = 0.3f;
        fadeSpawn = 0.3f;
        unknownF0 = 0;

        int colorCount = 0;
        while (ini.read_value())
        {
            if (ini.is_value("puff_count"))
            {
                puffCount = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("puff_radius"))
            {
                puffRadius = (float)ini.value_num(0);
            }
            else if (ini.is_value("puff_colora") || ini.is_value("puff_colorb"))
            {
                if (colorCount < 2)
                {
                    colors[colorCount] = ini.get_vector() / 255.0f;
                    if (colorCount == 0)
                    {
                        colors[1] = colors[0];
                    }
                    colorCount++;
                }
            }
            else if (ini.is_value("puff_shape"))
            {
                if (shapeCount < 8)
                {
                    Shape? shape = shapes.find_shape(ini.get_value_string());
                    if (shape == null)
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Texture Shape (%s) not found for [Clouds] in file (%s)",
                            "Lancer/space/SpaceTerrainRenderComp.cpp", 1423, ini.get_value_string(), ini.get_name());
                    }
                    puffShapes[shapeCount] = shape;
                    shapeCount++;
                }
            }
            else if (ini.is_value("puff_weights"))
            {
                for (int i = 0; i < shapeCount; i++)
                {
                    weights[i] = (float)ini.value_num((uint)i);
                }
            }
            else if (ini.is_value("puff_opacity"))
            {
            }
            else if (ini.is_value("puff_max_alpha"))
            {
                puffMaxAlpha = (float)ini.value_num(0);
            }
            else if (ini.is_value("puff_drift"))
            {
                puffDrift = (float)ini.value_num(0);
            }
            else if (ini.is_value("lightning_shape"))
            {
                for (int i = 0; i < 4; i++)
                {
                    lightningShapes[i] = shapes.find_shape(ini.get_value_string((uint)i));
                }
            }
            else if (ini.is_value("lightning_color"))
            {
                lightningColor = ini.get_vector() / 255.0f;
            }
            else if (ini.is_value("lightning_gap"))
            {
                lightningGap = (float)ini.value_num(0);
            }
            else if (ini.is_value("lightning_duration"))
            {
                lightningDuration = (float)ini.value_num(0);
            }
            else if (ini.is_value("lightning_size"))
            {
                lightningSize = (float)ini.value_num(0);
            }
            else if (ini.is_value("llight_range"))
            {
                lightRange = (float)ini.value_num(0);
            }
            else if (ini.is_value("llight_color"))
            {
                lightColor = ini.get_vector() / 255.0f;
            }
            else if (ini.is_value("lightning_intensity"))
            {
                lightningIntensity = (float)ini.value_num(0);
            }
            else if (ini.is_value("max_distance"))
            {
                maxDistance = (float)ini.value_num(0);
            }
            else if (ini.is_value("near_fade_distance"))
            {
                nearFade[0] = (float)ini.value_num(0);
                nearFade[1] = (float)ini.value_num(1);
                if (nearFade[1] < nearFade[0])
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/space/SpaceTerrainRenderComp.cpp", 1493,
                        "near_fade_distances are flipped");
                    (nearFade[0], nearFade[1]) = (nearFade[1], nearFade[0]);
                }
            }
            else if (ini.is_value("no_cloud_blend"))
            {
                noCloudBlend = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("zwrite_clouds"))
            {
                zwriteClouds = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("disable_clouds"))
            {
                disableClouds = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("disable_wisps"))
            {
                disableWisps = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("disable_lightning_flash"))
            {
                disableLightningFlash = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("disable_lightning_bolts"))
            {
                disableLightningBolts = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("disable_batcher"))
            {
                disableBatcher = DoubleToInt(ini.value_num(0));
            }
        }
        loaded = true;

        float sum = 0.0f;
        for (int i = 0; i < shapeCount; i++)
        {
            sum += weights[i];
        }
        for (int i = 0; i < shapeCount; i++)
        {
            weights[i] *= 1.0f / sum;
        }
        count = puffCount;
        showCount = puffCount;
        spread = maxDistance * 0.5f + puffRadius;
        build();

        if (nearFade[0] > 0.0f)
        {
            double t = global::System.Math.Tan(VIEW_ANGLE);
            float farthest = (float)(spread * 0.8f / t - nearFade[0]);
            float reach = (float)(t * nearFade[0] + puffRadius * 1.2f) * 1.25f;
            float distance;
            if (reach > spread)
            {
                distance = farthest;
            }
            else
            {
                distance = global::System.MathF.Sqrt(spread * spread - reach * reach);
            }
            distance = farthest < distance ? farthest : distance;
            float edge = distance + nearFade[0] - spread;
            edgeDistance = edge < 0.0f ? 0.0f : edge;
        }
        else
        {
            edgeDistance = 0.0f;
        }
    }

    public void build()
    {
        if (!loaded)
        {
            return;
        }
        if (puffs != null)
        {
            release_puffs();
        }
        count = FloatToInt(puffCount * density + 0.5f);
        puffs = new CloudPuff?[count];
        for (int i = 0; i < count; i++)
        {
            CloudPuff puff = new CloudPuff();
            puffs[i] = puff;
            puff.init(random_inside_sphere(spread), puffRadius * radiusScale, colors[0], colors[1], weights, shapeCount);
            puff.drift = random_inside_sphere(puffDrift);
            if (lightningDuration > 0.0f)
            {
                puff.flashTime = (float)((-0.8f - frand() * 0.7f) * lightningGap);
            }
            else
            {
                puff.flashTime = -1.0f;
            }
            puff.placed = true;
        }
    }

    public void release_puffs()
    {
        for (int i = 0; i < count; i++)
        {
            puffs![i] = null;
        }
        puffs = null;
    }

    public void update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt, float fogAmount, Exclusion.NebulaExclusionZoneMgr? exclusions)
    {
        if (!loaded)
        {
            return;
        }

        int wanted = FloatToInt(fogAmount / fadeCount * count);
        showCount = count < wanted ? count : wanted < 0 ? 0 : wanted;

        if (fogAmount > fadeFull)
        {
            fogFade = 1.0f;
        }
        else if (fogAmount <= 0.0f)
        {
            fogFade = 0.0f;
        }
        else
        {
            fogFade = fogAmount / fadeFull;
        }

        centerDistance = edgeDistance + spread;
        float limit = spread * spread * 1.02f;
        Transform view = new Transform(camera!.Orientation, camera.Position);
        center = view.RotateTranslate(new Vector(0.0f, 0.0f, -centerDistance));

        int shown = 0;
        for (int i = 0; i < count; i++)
        {
            CloudPuff puff = puffs![i]!;
            if (fogFade <= 0.0f)
            {
                puff.placed = false;
                puff.hidden = true;
            }
            if (puff.placed)
            {
                if ((center - puff.position).MagnitudeSquared() > limit)
                {
                    puff.placed = false;
                    puff.hidden = true;
                }
                else
                {
                    shown++;
                }
            }
        }

        int swaps;
        do
        {
            swaps = 0;
            for (int i = 1; i < count; i++)
            {
                if (puffs![i - 1]!.depth < puffs[i]!.depth)
                {
                    (puffs[i - 1], puffs[i]) = (puffs[i], puffs[i - 1]);
                    swaps++;
                }
            }
        }
        while (swaps > 0);

        float nearest = lightRange * lightRange;
        for (int i = 0; i < count; i++)
        {
            CloudPuff puff = puffs![i]!;
            if (!puff.placed && shown < showCount)
            {
                puff.position = spread * random_on_unit_sphere() + center;
                puff.drift = random_inside_sphere(puffDrift);
                if (fogAmount >= fadeSpawn || (owner != null && owner.get_immersion(puff.position) > 0.0))
                {
                    shown++;
                    puff.placed = true;
                    puff.hidden = false;
                    if (exclusions != null)
                    {
                        Exclusion.NebulaExclusionZone? zone = null;
                        float immersion = -1.0f;
                        if (exclusions.is_in_exclusion_zone(puff.position, ref zone, ref immersion, true) && immersion > 0.9f)
                        {
                            puff.hidden = true;
                        }
                    }
                }
            }

            if (!puff.placed || puff.hidden)
            {
                continue;
            }
            if (lightningDuration > 0.0f)
            {
                if (puff.flashTime >= 0.0f)
                {
                    puff.flashTime += dt;
                    if (lightRange > 0.0f)
                    {
                        float distance = (puff.flashPosition - camera.Position).MagnitudeSquared();
                        nearest = distance < nearest ? distance : nearest;
                    }
                    if (puff.flashTime > lightningDuration)
                    {
                        puff.flashTime = RandRange(-0.8f, -1.5f) * lightningGap;
                    }
                }
                else if ((puff.flashTime += dt) >= 0.0f)
                {
                    puff.flashPosition = puff.position;
                    Matrix3 look = LookMatrix(puff.flashPosition - camera.Position);
                    float angle = (float)(frand() * (2.0f * MathConstants.Pi));
                    puff.flashUp = look * new Vector(global::System.MathF.Cos(angle), global::System.MathF.Sin(angle), 0.0f);
                    puff.flashUp.Resize(5.0f);
                    puff.flashRandom = (float)frand();
                }
                if (puff.flashTime >= 0.0f)
                {
                    double scale = frand();
                    puff.flash = (float)(frand() * scale);
                }
            }
            puff.position = puff.position + dt * puff.drift;
        }
        shownCount = shown;
    }

    public void place_puffs(Exclusion.NebulaExclusionZoneMgr? exclusions)
    {
        for (int i = 0; i < count; i++)
        {
            CloudPuff puff = puffs![i]!;
            if (i >= showCount)
            {
                puff.placed = false;
                puff.hidden = true;
                continue;
            }
            puff.position = center + random_inside_sphere(spread);
            puff.drift = random_inside_sphere(puffDrift);
            if (owner != null && owner.get_immersion(puff.position) > 0.0)
            {
                puff.placed = true;
                puff.hidden = false;
                if (exclusions != null)
                {
                    Exclusion.NebulaExclusionZone? zone = null;
                    float immersion = -1.0f;
                    if (exclusions.is_in_exclusion_zone(puff.position, ref zone, ref immersion, true) && immersion > 0.9f)
                    {
                        puff.hidden = true;
                    }
                }
            }
            else
            {
                puff.placed = false;
                puff.hidden = true;
            }
        }
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, Exclusion.NebulaExclusionZoneMgr? exclusions)
    {
        if (((EngineCamera)camera!).cut)
        {
            place_puffs(exclusions);
        }
        if (!loaded || shownCount == 0 || puffShapes[0] == null)
        {
            return;
        }

        Transform view = new Transform(camera.Orientation, camera.Position);
        Vector forward = view.Rotate(new Vector(0.0f, 0.0f, 1.0f));
        Vector side = Vector.Cross(upAxis, forward);
        upAxis = Vector.Cross(forward, side);
        float inv_m = (float)(1.0f / global::System.Math.Sqrt(upAxis.X * upAxis.X + upAxis.Y * upAxis.Y + upAxis.Z * upAxis.Z));
        upAxis.X *= inv_m;
        upAxis.Y *= inv_m;
        upAxis.Z *= inv_m;

        float fadeStart = centerDistance * 0.8f;
        int vertexCount = count * 6;
        int vertices = 0;
        VertexStream positions = new VertexStream();
        VertexStream colors = new VertexStream();
        VertexStream uvs = new VertexStream();
        global::Liberty.Graphics.VertexAcquire acquired = default;
        bool locked = false;

        bool alphaTexture = TextureHasAlpha(puffShapes[0]);

        global::Liberty.Graphics.RenderPipeline? rp = ClientDALib.Pipeline;
        set_render_states(rp, vertex_color_states);
        uint lighting;
        rp!.GetRenderState(global::Liberty.Graphics.RenderState.Lighting, out lighting);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
        uint cullMode;
        rp.GetRenderState(global::Liberty.Graphics.RenderState.CullMode, out cullMode);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 1u);
        glWorldTransform(null, Transform.Identity);
        if (alphaTexture)
        {
            rp.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendSourceAlpha);
            rp.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha);
        }
        else
        {
            rp.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendOne);
            rp.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
        }
        rp.SetTexture(0, puffShapes[0]!.get_rp_handle(0));
        set_texture_stage_states(rp, 0, modulate_stage_states);
        set_texture_stage_states(rp, 1, disabled_stage_states);
        uint alphaRef = 0;
        rp.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaRef);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 5);

        Vector up = Matrix3.TransposeMultiply(view.Orientation, upAxis);
        up.Z = 0.0f;
        inv_m = (float)(1.0f / global::System.Math.Sqrt(up.X * up.X + up.Y * up.Y + up.Z * up.Z));
        up.X *= inv_m;
        up.Y *= inv_m;
        up.Z *= inv_m;
        Vector right = Vector.Cross(up, new Vector(0.0f, 0.0f, 1.0f));
        inv_m = (float)(1.0f / global::System.Math.Sqrt(right.X * right.X + right.Y * right.Y + right.Z * right.Z));
        right.X *= inv_m;
        right.Y *= inv_m;
        right.Z *= inv_m;

        global::System.Span<Vector> corners = stackalloc Vector[6];
        global::System.Span<float> texcoords = stackalloc float[6 * 2];

        float outerSq = spread * spread;
        float inner = spread * 0.7f;
        float innerSq = inner * inner;
        float fadeScale = 1.0f / (outerSq - innerSq);
        float nearScale = 1.0f / (nearFade[1] - nearFade[0]);
        for (int i = 0; i < count; i++)
        {
            float alpha = puffMaxAlpha * fogFade;
            CloudPuff puff = puffs![i]!;
            if (!puff.placed || puff.hidden)
            {
                continue;
            }

            Vector position = view.InverseRotateTranslate(puff.position);
            puff.depth = -position.Z;
            if (puff.depth <= nearFade[0])
            {
                continue;
            }
            if (puff.depth > fadeStart)
            {
                float distance = (new Vector(0.0f, 0.0f, -centerDistance) - position).MagnitudeSquared();
                if (distance > outerSq)
                {
                    continue;
                }
                if (distance > innerSq)
                {
                    alpha = (outerSq - distance) * alpha * fadeScale;
                }
            }
            if (alpha < 0.02)
            {
                continue;
            }

            float fade = alpha;
            if (puff.depth < nearFade[1])
            {
                fade = (puff.depth - nearFade[0]) * alpha * nearScale;
            }
            if (fade < 0.02)
            {
                continue;
            }

            Vector color = puff.color;
            if (disableLightningFlash == 0 && lightningIntensity > 0.0f && puff.flashTime >= 0.0f)
            {
                color = color + lightningColor * puff.flash * lightningIntensity;
                saturate(ref color);
            }
            uint diffuse;
            if (alphaTexture)
            {
                diffuse = ColorARGB(color.X, color.Y, color.Z, fade);
            }
            else
            {
                diffuse = ColorARGB(color.X * fade, color.Y * fade, color.Z * fade, 1.0f);
            }

            if (!locked)
            {
                if (ClientDALib.Pipeline!.AcquireVertexBuffer(global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse | 1u << global::Liberty.Graphics.VertexFormat.TextureCountShift,
                    (uint)vertexCount, out acquired) != global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    break;
                }
                locked = true;
                SetStreams(positions, colors, uvs, acquired, acquired.VertexFormat);
            }

            Shape? shape = puffShapes[puff.shape];
            if (shape == null)
            {
                continue;
            }

            Vector u = up * puff.size;
            Vector r = right * puff.size;
            corners[0] = position - r - u;
            corners[1] = position + r - u;
            corners[2] = position + r + u;
            corners[3] = position + r + u;
            corners[4] = position - r + u;
            corners[5] = position - r - u;
            texcoords[0 * 2 + 0] = shape.u0;
            texcoords[0 * 2 + 1] = shape.v0;
            texcoords[1 * 2 + 0] = shape.u1;
            texcoords[1 * 2 + 1] = shape.v0;
            texcoords[2 * 2 + 0] = shape.u1;
            texcoords[2 * 2 + 1] = shape.v1;
            texcoords[3 * 2 + 0] = shape.u1;
            texcoords[3 * 2 + 1] = shape.v1;
            texcoords[4 * 2 + 0] = shape.u0;
            texcoords[4 * 2 + 1] = shape.v1;
            texcoords[5 * 2 + 0] = shape.u0;
            texcoords[5 * 2 + 1] = shape.v0;
            for (int c = 0; c < 6; c++)
            {
                uvs.floats()[0] = texcoords[c * 2 + 0];
                uvs.floats()[1] = texcoords[c * 2 + 1];
                uvs.next();
                positions.vector() = corners[c];
                positions.next();
                colors.dword() = diffuse;
                colors.next();
            }
            vertices += 6;
        }

        if (locked)
        {
            ClientDALib.Pipeline!.ReleaseVertexBuffer(acquired.VertexBuffer);
            rp.DrawVertexBuffer(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, acquired.VertexBuffer, acquired.Offset, (uint)vertices);
        }
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaFunction, global::Liberty.Graphics.D3D8Values.CompareGreater);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaRef);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, lighting);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, cullMode);
        set_render_states(rp, no_vertex_color_states);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
    }

    public void set_intensity(float intensity)
    {
        release_puffs();
        apply_intensity(intensity);
        build();
    }

    public void apply_intensity(float intensity)
    {
        float rest = 1.0f - intensity;
        density = rest * 0.5f + intensity;
        float scale = 1.0f - rest * rest;
        radiusScale = (1.0f - scale) * 0.707f + scale;
    }
}

public partial class NebulaLightning
{

    public void load(INI_Reader ini)
    {
        stop();
        zone = null;
        while (ini.read_value())
        {
            if (ini.is_value("gap"))
            {
                gap = ini.get_value_float(0);
            }
            else if (ini.is_value("color"))
            {
                Vector rgb = default;
                rgb.X = ini.get_value_float(0);
                rgb.Y = ini.get_value_float(1);
                rgb.Z = ini.get_value_float(2);
                color = rgb / 255.0f;
            }
            else if (ini.is_value("size"))
            {
                size = ini.get_value_float(0);
            }
            else if (ini.is_value("duration"))
            {
                duration = ini.get_value_float(0);
            }
        }
        unknown018 = 0.0f;
        for (int i = 0; i < shapes.Length; i++)
        {
            shapes[i] = null;
        }
        timer = (float)((-0.8f - frand() * 0.7f) * gap);
        active = true;
    }

    public void stop()
    {
        active = false;
    }

    public void draw_bolt(LightningBolt? bolt, in Vector camera)
    {
        Vector side = Vector.Cross(bolt!.end - bolt.start, camera - bolt.start);
        Vector center = (bolt.start + bolt.end) * 0.5f;
        side.Resize((center - bolt.start).Magnitude());
        Vector back = (bolt.start - center) * 1.15f;
        Vector across = side * 1.15f;
        global::System.Span<Vector> corners = stackalloc Vector[4] { center + back, center + across, center - back, center - across };
        Shape? shape = bolt.shape;

        glTexCoord2f(shape!.u0, shape.v0);
        glVertex3f(corners[0].X, corners[0].Y, corners[0].Z);
        glTexCoord2f(shape.u1, shape.v0);
        glVertex3f(corners[1].X, corners[1].Y, corners[1].Z);
        glTexCoord2f(shape.u1, shape.v1);
        glVertex3f(corners[2].X, corners[2].Y, corners[2].Z);
        glTexCoord2f(shape.u0, shape.v1);
        glVertex3f(corners[3].X, corners[3].Y, corners[3].Z);
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!active || timer < 0.0f || shapes[0] == null)
        {
            return;
        }
        glDisable(GL_CULL_FACE);
        glEnable(GL_BLEND);
        glBlendFunc(GL_ONE, GL_ONE);
        glDepthMask(0);
        Vector flicker = color * (float)frand();
        flicker = flicker * intensity;
        glCamera(camera);
        glBindTexture(shapes[0]!.get_rp_handle(0));
        glColor3f(flicker.X, flicker.Y, flicker.Z);
        glBegin(GL_QUADS);
        for (int i = 0; i < 8; i++)
        {
            if (states[i] < 3)
            {
                draw_bolt(bolts[i], camera!.Position);
            }
        }
        glEnd();
        glDepthMask(1);
        glDisable(GL_BLEND);
        glEnable(GL_CULL_FACE);
    }
}

public static partial class Globals
{
    public static bool TextureHasAlpha(TextureRef? texture)
    {
        if (texture!.hasAlpha < 0)
        {
            PixelFormatID format = new PixelFormatID();
            ClientDALib.TextureLib!.GetTextureFormat(texture.texture, out format.pf);
            texture.hasAlpha = format.is_compressed() || format.has_alpha() ? 1 : 0;
        }
        return texture.hasAlpha != 0;
    }
}

internal static partial class SpaceTerrainRenderComp_cpp
{
    internal static void SetStreams(VertexStream positions, VertexStream colors, VertexStream uvs, global::Liberty.Graphics.VertexAcquire data, uint fvf)
    {
        uint stride = fvf_sizeof(fvf);
        positions.data = data;
        positions.offset = 0;
        positions.stride = stride;
        colors.data = data;
        colors.offset = (int)(fvf_sizeof_position(fvf) + fvf_sizeof_normal(fvf));
        colors.stride = stride;
        uvs.data = data;
        uvs.offset = (int)(fvf_sizeof_position(fvf) + fvf_sizeof_normal(fvf) + fvf_sizeof_color(fvf));
        uvs.stride = stride;
    }

    internal static uint ColorARGB(float r, float g, float b, float a)
    {
        return (uint)(((FloatToInt(a * 255.0f) & 0xff) << 24) | ((FloatToInt(r * 255.0f) & 0xff) << 16) | ((FloatToInt(g * 255.0f) & 0xff) << 8) |
            (FloatToInt(b * 255.0f) & 0xff));
    }

    internal static VertexBatch rockBatch = new VertexBatch(global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse | 1u << global::Liberty.Graphics.VertexFormat.TextureCountShift);
    internal const float LIGHT_WRAP = 0.75f;
    internal const float CORNER_LEAN = 1.0f;
    internal const float CORNER_WRAP = 0.5f;
    internal const float EDGE_FADE_OUT = 0.3f;
    internal const float EDGE_FADE_IN = 0.5f;
    internal const float VIEW_ANGLE = 0.6108652949333191f;

    internal static bool RandomBool()
    {
        return CRuntime.rand() * (1.0f / 32768) > 0.5f;
    }

    internal static float CornerLight(in Vector normal, in Vector axis, in Vector direction)
    {
        Vector n = normal + axis * CORNER_LEAN;
        n.Normalize();
        float dot = Vector.Dot(n, direction);
        if (dot < -CORNER_WRAP)
        {
            return 0.0f;
        }
        return (dot + CORNER_WRAP) / (CORNER_WRAP + 1.0f);
    }
}
