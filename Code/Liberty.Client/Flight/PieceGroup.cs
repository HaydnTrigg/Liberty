using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Platform;

namespace Liberty.Client.Flight;

public class PieceGroup
{
    public Shape? Shape;
    [AllowNull]
    public Universe.Zone Zone { get => field ?? throw new InvalidOperationException("The band has no zone."); set; }
    public float AmbientIntensity;
    public Vector Diffuse;
    public Vector Ambient;
    public Vector ColorShift;
    public Vector Color;
    public GroupCell[] Cells = [];
    public float TextureAspect;
    public int CellCount;
    public float Height;
    public int VertexIncrease;
    public BandCullMode CullMode;
    public float NearFraction;
    public int PieceCount;
    public int FirstPiece;
    public FieldPiece[] Pieces = [];
    public float FadeNearOut;
    public float FadeNearIn;
    public float FadeFarIn;
    public float FadeFarOut;
    public bool OffsetPercent;
    public float Offset;
    public bool Lit;
    public int UnlitFrames;

    internal const int MaxSuns = 4;
    internal const float LightWrap = 0.75f;

    public PieceGroup()
    {
        Diffuse = new Vector(1.0f, 1.0f, 1.0f);
        Ambient = new Vector(1.0f, 1.0f, 1.0f);
        ColorShift = new Vector(1.0f, 1.0f, 1.0f);
        Color = new Vector(0.0f, 0.0f, 0.0f);
        Shape = null;
        Zone = null;
        Cells = [];
        CellCount = 0;
        Height = 1000.0f;
        FadeNearOut = 1500.0f;
        FadeNearIn = 2500.0f;
        FadeFarIn = 100000.0f;
        FadeFarOut = 130000.0f;
        Offset = 0;
        OffsetPercent = false;
        TextureAspect = 1.0f;
        VertexIncrease = 1;
        Pieces = [];
        PieceCount = 0;
        CullMode = BandCullMode.None;
        FirstPiece = 0;
        NearFraction = 1.0f;
    }

    protected virtual void Destruct()
    {
        Cells = [];
        CellCount = 0;
        Pieces = [];
        PieceCount = 0;
    }

    public void Delete() => Destruct();

    public void Load(IniFileReader ini, ShapeMap shapes)
    {
        Lit = false;
        UnlitFrames = 0;
        AmbientIntensity = 1.0f;
        PieceCount = 1;
        while (ini.ReadValue())
        {
            if (ini.IsValue("shape"))
            {
                Shape = shapes.FindShape(ini.GetValueString());
            }
            else if (ini.IsValue("texture_aspect"))
            {
                TextureAspect = (float)(ini.GetValueNumber(0) * 1.15);
            }
            else if (ini.IsValue("height"))
            {
                Height = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("offset_dist"))
            {
                OffsetPercent = false;
                Offset = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("offset_percent"))
            {
                OffsetPercent = true;
                Offset = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("color_shift"))
            {
                ColorShift.X = (float)ini.GetValueNumber(0);
                ColorShift.Y = (float)ini.GetValueNumber(1);
                ColorShift.Z = (float)ini.GetValueNumber(2);
            }
            else if (ini.IsValue("fade"))
            {
                FadeNearOut = (float)ini.GetValueNumber(0);
                FadeNearIn = (float)ini.GetValueNumber(1);
                FadeFarIn = (float)ini.GetValueNumber(2);
                FadeFarOut = (float)ini.GetValueNumber(3);
            }
            else if (ini.IsValue("vert_increase"))
            {
                int value = DoubleToInt(ini.GetValueNumber(0));
                VertexIncrease = value < 1 ? 1 : value;
            }
            else if (ini.IsValue("render_parts"))
            {
                int value = DoubleToInt(ini.GetValueNumber(0));
                PieceCount = value < 1 ? 1 : value;
            }
            else if (ini.IsValue("cull_mode"))
            {
                CullMode = (BandCullMode)DoubleToInt(ini.GetValueNumber(0));
            }
            else if (ini.IsValue("ambient_intensity"))
            {
                AmbientIntensity = (float)ini.GetValueNumber(0);
            }
        }
    }

    public void Build()
    {
        Lit = false;
        UnlitFrames = 0;

        Vector size = Zone.GetSize();
        if (size.Z < 0.1f)
        {
            size.Z = size.X;
        }
        CellCount = FloatToInt((size.X + size.Z) * MathConstants.Pi / (TextureAspect * Height) + 0.5f) * VertexIncrease;
        Cells = Arrays.New<GroupCell>(CellCount);
        FadeNearOut *= Height;
        FadeNearIn *= Height;
        FadeFarIn *= Height;
        FadeFarOut *= Height;
        Height *= 0.5f;

        Vector radius = Zone.GetSize();
        Matrix3 orientation = Zone.GetOrientation();
        Vector position = Zone.GetPosition();
        if (radius.Z < 0.1f)
        {
            radius.Z = radius.X;
        }
        if (OffsetPercent)
        {
            radius = radius * Offset;
        }
        else
        {
            radius = radius - new Vector(Offset, Offset, Offset);
        }

        for (int cellIndex = 0; cellIndex < CellCount; cellIndex++)
        {
            float angle = (float)cellIndex / CellCount * (2.0f * MathConstants.Pi);
            Vector local = new Vector(global::System.MathF.Cos(angle) * radius.X, 0.0f, global::System.MathF.Sin(angle) * radius.Z);
            Cells[cellIndex].Position = orientation * local + position;
            Cells[cellIndex].HalfHeight = Height;
        }

        Vector upward = new Vector(0.0f, 1.0f, 0.0f);
        for (int cellIndex = 0; cellIndex < CellCount; cellIndex++)
        {
            int previous = cellIndex - 1;
            if (previous < 0)
            {
                previous += CellCount;
            }
            int next = cellIndex + 1;
            if (next >= CellCount)
            {
                next -= CellCount;
            }
            Vector nextNormal = Vector.Cross(upward, Cells[next].Position - Cells[cellIndex].Position);
            nextNormal.Normalize();
            Vector previousNormal = Vector.Cross(upward, Cells[cellIndex].Position - Cells[previous].Position);
            previousNormal.Normalize();
            Vector normal = nextNormal + previousNormal;
            normal.Normalize();
            Cells[cellIndex].Normal = normal;
        }

        if (PieceCount > CellCount * 0.5f)
        {
            PieceCount = FloatToInt(CellCount * 0.5f);
        }
        Pieces = Arrays.New<FieldPiece>(PieceCount);
        float step = (float)CellCount / PieceCount;
        float cursor = 0.0f;
        int end = 0;
        for (int pieceIndex = 0; pieceIndex < PieceCount; pieceIndex++)
        {
            cursor += step;
            Pieces[pieceIndex].Start = end;
            end = FloatToInt(cursor + 0.0001f);
            Pieces[pieceIndex].End = end;
        }

        for (int pieceIndex = 0; pieceIndex < PieceCount; pieceIndex++)
        {
            int start = Pieces[pieceIndex].Start;
            int last = Pieces[pieceIndex].End;
            int span = last - start;
            int middle = start - FloatToInt(span * -0.5f);
            if (middle >= CellCount)
            {
                middle -= CellCount;
            }
            if (span % 2 != 0)
            {
                Pieces[pieceIndex].Position = Cells[middle].Position;
            }
            else
            {
                Vector middlePosition = Cells[middle].Position;
                if (++middle >= CellCount)
                {
                    middle -= CellCount;
                }
                Pieces[pieceIndex].Position = (middlePosition + Cells[middle].Position) * 0.5f;
            }
            int startCell = start < CellCount ? start : start - CellCount;
            int endCell = last < CellCount ? last : last - CellCount;
            float startRadius = (Pieces[pieceIndex].Position - Cells[startCell].Position).Magnitude();
            float endRadius = (Pieces[pieceIndex].Position - Cells[endCell].Position).Magnitude();
            Pieces[pieceIndex].Radius = endRadius < startRadius ? startRadius : endRadius;
        }
    }

    public class LightZoneSun
    {
        public Vector Direction;
        public Vector Color;
    }

    public void LightZone()
    {
        Vector position = Zone.GetPosition();
        global::System.Span<EngineLight?> lights = new EngineLight?[GameLight.MaxNearbyLights];
        int found = GameLight.FindNear(lights, GameLight.MaxNearbyLights, position, 100.0f, false);
        if (found == 0)
        {
            return;
        }

        global::Liberty.Client.Common.Rgb rgb = CurrentSystem.GetAmbient();
        Vector light = new Vector(rgb.R, rgb.G, rgb.B);
        light = light / 255.0f;
        light = light + Color;
        light = ColorMath.Modulate(light, Ambient);

        LightZoneSun[] suns = Arrays.New<LightZoneSun>(MaxSuns);
        int sunCount = 0;
        for (int lightIndex = 0; lightIndex < found && sunCount < MaxSuns; lightIndex++)
        {
            if (Require(lights[lightIndex]).Type == LightType.Directional)
            {
                Require(lights[lightIndex]).Illuminate(position, ref suns[sunCount].Direction, ref light, ref suns[sunCount].Color);
                suns[sunCount].Direction.Normalize();
                sunCount++;
            }
        }
        light = light * AmbientIntensity;

        for (int cellIndex = 0; cellIndex < CellCount; cellIndex++)
        {
            Vector front = light;
            Vector back = light;
            for (int sunIndex = 0; sunIndex < sunCount; sunIndex++)
            {
                float dot = Vector.Dot(suns[sunIndex].Direction, Cells[cellIndex].Normal);
                if (dot > -LightWrap)
                {
                    back = back + ColorMath.Modulate(suns[sunIndex].Color, Diffuse) * ((LightWrap + dot) / (LightWrap + 1.0f));
                }
                dot = -dot;
                if (dot > -LightWrap)
                {
                    front = front + ColorMath.Modulate(suns[sunIndex].Color, Diffuse) * ((dot + LightWrap) / (LightWrap + 1.0f));
                }
            }
            ColorMath.Saturate(ref front);
            ColorMath.Saturate(ref back);
            Cells[cellIndex].FrontColor = front;
            Cells[cellIndex].BackColor = back;
        }
        Lit = true;
    }

    public void Update(in Vector cameraPosition)
    {
        if (!Lit && ++UnlitFrames > 1)
        {
            LightZone();
        }
        if (NearFraction < 0.001)
        {
            return;
        }
        float nearOut = FadeNearOut * FadeNearOut;
        float nearIn = FadeNearIn * FadeNearIn;
        float farIn = FadeFarIn * FadeFarIn;
        float farOut = FadeFarOut * FadeFarOut;
        for (int cellIndex = 0; cellIndex < CellCount; cellIndex++)
        {
            Cells[cellIndex].UpdateFade(cameraPosition, nearOut, nearIn, farIn, farOut);
        }
    }

    public void DrawPiece(int piece)
    {
        if (!Lit)
        {
            LightZone();
        }
        int pieceIndex = piece - FirstPiece;
        if (pieceIndex >= PieceCount || pieceIndex < 0)
        {
            pieceIndex = 0;
        }
        if (NearFraction < 0.01f)
        {
            return;
        }

        float step = 1.0f / VertexIncrease;
        if (Shape != null)
        {
            OpenGl.BindTexture(Shape.GetPipelineHandle(0));
        }
        int row = 0;
        int next = 1;
        int end = Pieces[pieceIndex].End;
        OpenGl.Begin(PrimitiveMode.Triangles);
        for (int side = 0; side < 2; side++)
        {
            if ((BandCullMode)(side + 1) == CullMode)
            {
                continue;
            }
            for (int cellIndex = Pieces[pieceIndex].Start; cellIndex < end; cellIndex++, row++, next++)
            {
                if (next > VertexIncrease)
                {
                    row -= VertexIncrease;
                    next -= VertexIncrease;
                }
                int nextIndex = cellIndex + 1;
                if (nextIndex >= CellCount)
                {
                    nextIndex -= CellCount;
                }
                GroupCell cellA = Cells[cellIndex];
                GroupCell cellB = Cells[nextIndex];
                bool bothFacing = cellA.Facing && cellB.Facing;
                if (side == 0 ? bothFacing : !bothFacing)
                {
                    continue;
                }

                float fadeA = cellA.Fade;
                float fadeB = cellB.Fade;
                Vector colorA;
                if (cellA.Facing)
                {
                    if (CullMode == BandCullMode.Front)
                    {
                        fadeA = 0.0f;
                    }
                    colorA = cellA.FrontColor;
                }
                else
                {
                    if (CullMode == BandCullMode.Behind)
                    {
                        fadeA = 0.0f;
                    }
                    colorA = cellA.BackColor;
                }
                Vector colorB;
                if (cellB.Facing)
                {
                    if (CullMode == BandCullMode.Front)
                    {
                        fadeB = 0.0f;
                    }
                    colorB = cellB.FrontColor;
                }
                else
                {
                    if (CullMode == BandCullMode.Behind)
                    {
                        fadeB = 0.0f;
                    }
                    colorB = cellB.BackColor;
                }
                if (fadeA < 0.01f && fadeB < 0.01f)
                {
                    continue;
                }
                fadeA = NearFraction < fadeA ? NearFraction : fadeA;
                fadeB = NearFraction < fadeB ? NearFraction : fadeB;

                float textureStart = row * step;
                float textureEnd = next * step;
                float halfHeight = cellA.HalfHeight;
                Vector bottomA = new Vector(cellA.Position.X, cellA.Position.Y - halfHeight, cellA.Position.Z);
                Vector topA = new Vector(cellA.Position.X, cellA.Position.Y + halfHeight, cellA.Position.Z);
                Vector bottomB = new Vector(cellB.Position.X, cellB.Position.Y - halfHeight, cellB.Position.Z);
                Vector topB = new Vector(cellB.Position.X, cellB.Position.Y + halfHeight, cellB.Position.Z);
                OpenGl.Color4f(colorA.X, colorA.Y, colorA.Z, fadeA);
                OpenGl.TexCoord2f(textureStart, 1.0f);
                OpenGl.Vertex3fv(topA);
                OpenGl.TexCoord2f(textureStart, 0.0f);
                OpenGl.Vertex3fv(bottomA);
                OpenGl.Color4f(colorB.X, colorB.Y, colorB.Z, fadeB);
                OpenGl.TexCoord2f(textureEnd, 0.0f);
                OpenGl.Vertex3fv(bottomB);
                OpenGl.TexCoord2f(textureEnd, 0.0f);
                OpenGl.Vertex3fv(bottomB);
                OpenGl.TexCoord2f(textureEnd, 1.0f);
                OpenGl.Vertex3fv(topB);
                OpenGl.Color4f(colorA.X, colorA.Y, colorA.Z, fadeA);
                OpenGl.TexCoord2f(textureStart, 1.0f);
                OpenGl.Vertex3fv(topA);
            }
        }
        OpenGl.End();
    }

    public Vector GetPiecePosition(int piece)
    {
        int index = piece - FirstPiece;
        if (index < 0)
        {
            index = 0;
        }
        return Pieces[index].Position;
    }

    public float GetPieceRadius(int piece)
    {
        int index = piece - FirstPiece;
        if (index < 0)
        {
            index = 0;
        }
        return Pieces[index].Radius;
    }

    public void SetLighting(in Vector diffuse, in Vector ambient)
    {
        this.Diffuse = ColorMath.Modulate(ColorShift, diffuse);
        this.Ambient = ColorMath.Modulate(ColorShift, ambient);
        ColorMath.Saturate(ref this.Diffuse);
        ColorMath.Saturate(ref this.Ambient);
    }

    public void SetColor(in Vector color)
    {
        this.Color = color;
    }
}
