namespace Liberty.Client.Flight;

public class GroupCell
{
    public GroupCell()
    {
        FrontColor = new Vector(1.0f, 1.0f, 1.0f);
        BackColor = new Vector(0.2f, 0.2f, 0.2f);
        Fade = 1.0f;
        HalfHeight = 1000.0f;
        Facing = true;
    }

    public Vector Position;
    public float HalfHeight;
    public Vector Normal;
    public Vector FrontColor;
    public Vector BackColor;
    public float Fade;
    public bool Facing;

    internal const float EdgeFadeOut = 0.3f;
    internal const float EdgeFadeIn = 0.5f;

    public void UpdateFade(in Vector cameraPosition, float nearOut, float nearIn, float farIn, float farOut)
    {
        Vector delta = cameraPosition - Position;
        float distanceSquared = delta.MagnitudeSquared();
        bool tooNear = false;
        if (distanceSquared > nearIn)
        {
            if (distanceSquared < farIn)
            {
                Fade = 1.0f;
            }
            else if (distanceSquared > farOut)
            {
                Fade = 0.0f;
            }
            else
            {
                Fade = (farOut - distanceSquared) / (farOut - farIn);
            }
        }
        else if (distanceSquared < nearOut)
        {
            Fade = 0.0f;
            tooNear = true;
        }
        else
        {
            Fade = (distanceSquared - nearOut) / (nearIn - nearOut);
        }

        if (Fade > 0.0f || tooNear)
        {
            Vector direction = delta * (float)(1.0 / global::System.Math.Sqrt(distanceSquared));
            float cosine = Vector.Dot(direction, Normal);
            Facing = cosine > 0.0f;
            cosine = global::System.MathF.Abs(cosine);
            if (cosine < EdgeFadeOut)
            {
                Fade = 0.0f;
            }
            else if (cosine < EdgeFadeIn)
            {
                Fade = (cosine - EdgeFadeOut) * Fade * (1.0f / (EdgeFadeIn - EdgeFadeOut));
            }
        }
    }
}
