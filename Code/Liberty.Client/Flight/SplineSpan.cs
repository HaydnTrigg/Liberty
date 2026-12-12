namespace Liberty.Client.Flight;

public class SplineSpan
{
    public float Evaluate(float fraction)
    {
        return ((Cubic * fraction + Quadratic) * fraction + Linear) * fraction + Constant;
    }

    public float Constant;
    public float Linear;
    public float Quadratic;
    public float Cubic;
}
