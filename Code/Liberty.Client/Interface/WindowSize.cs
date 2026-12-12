namespace Liberty.Client.Interface;

public struct WindowSize
{
    public WindowSize()
    {
    }

    public WindowSize(float x, float y, float z)
    {
        this.X = x;
        this.Y = y;
        this.Z = z;
    }

    public float X;

    public float Y;

    public float Z;

    public static implicit operator Vector(WindowSize size) => new(size.X, size.Y, size.Z);

    public static implicit operator WindowSize(Vector size) => new(size.X, size.Y, size.Z);

    public readonly bool Hit(in Transform boxTransform, in Vector mouse)
    {
        if (X == 0.0f && Y == 0.0f && Z == 0.0f)
        {
            return false;
        }

        Vector origin = -boxTransform.Translation;
        Vector localMouse = boxTransform.InverseRotateTranslate(mouse);
        Vector direction = localMouse - origin;
        if (direction.X != 0.0f)
        {
            float distance = -(origin.X / direction.X);
            if (distance > 0.0f)
            {
                Vector crossing = direction * distance + origin;
                if (global::System.MathF.Abs(crossing.Y) < Y && global::System.MathF.Abs(crossing.Z) < Z)
                {
                    return true;
                }
            }
        }
        if (direction.Y != 0.0f)
        {
            float distance = -(origin.Y / direction.Y);
            if (distance > 0.0f)
            {
                Vector crossing = direction * distance + origin;
                if (global::System.MathF.Abs(crossing.X) < X && global::System.MathF.Abs(crossing.Z) < Z)
                {
                    return true;
                }
            }
        }
        if (direction.Z != 0.0f)
        {
            float distance = -(origin.Z / direction.Z);
            if (distance > 0.0f)
            {
                Vector crossing = direction * distance + origin;
                if (global::System.MathF.Abs(crossing.Y) < Y && global::System.MathF.Abs(crossing.X) < X)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public void Set(Object3D? model)
    {
        global::System.Span<float> box = stackalloc float[6];
        if (!model!.GetBoundingBox(box))
        {
            return;
        }

        X = box[0];
        Y = box[2];
        Z = 0.0f;
    }
}
