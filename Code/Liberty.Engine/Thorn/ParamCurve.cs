using System;
using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

public abstract class ParamCurve
{
    private readonly SortedDictionary<int, Key> keys = [];
    private readonly List<Key> sortedKeys = [];
    private int nextId = 2;

    protected ParamCurve()
    {
        keys[0] = new Key(0, 0, 0, 0, 0);
        keys[1] = new Key(1, 1, 0, 0, 1);
        SortKeys();
    }

    protected IReadOnlyDictionary<int, Key> Keys => keys;

    protected IReadOnlyList<Key> SortedKeys => sortedKeys;

    public abstract float Evaluate(float t);

    public int AddKey(float time, float value, float inTangent, float outTangent)
    {
        if (time < 0.0f || time > 1.0f)
        {
            return -1;
        }

        int id = nextId;
        if (time == 0.0f)
        {
            id = 0;
            SetKey(id, time, value, inTangent, outTangent);
        }
        else if (time == 1.0f)
        {
            id = 1;
            SetKey(id, time, value, inTangent, outTangent);
        }
        else
        {
            keys[id] = new Key(time, value, inTangent, outTangent, id);
            do
            {
                nextId++;
            }
            while (nextId is -1 or 0 or 1);
        }

        Update();
        return id;
    }

    public float EvaluateStep(int step, int numSteps)
    {
        if (numSteps == 0)
        {
            return Evaluate(0);
        }
        return Evaluate((float)(step % numSteps) / numSteps);
    }

    protected virtual void Update() => SortKeys();

    private bool SetKey(int id, float time, float value, float inTangent, float outTangent)
    {
        if (!keys.ContainsKey(id))
        {
            return false;
        }

        if (id == 0)
        {
            time = 0.0f;
        }
        else if (id == 1)
        {
            time = 1.0f;
        }
        else if (time > 1.0f)
        {
            time = 1.0f;
        }
        else if (time < 0.0f)
        {
            time = 0.0f;
        }

        if ((time == 0.0f && id != 0) || (time == 1.0f && id != 1))
        {
            return false;
        }

        keys[id] = new Key(time, value, inTangent, outTangent, id);
        Update();
        return true;
    }

    private void SortKeys()
    {
        sortedKeys.Clear();
        foreach (Key key in keys.Values)
        {
            int hole = sortedKeys.Count;
            sortedKeys.Add(key);
            while (hole > 0 && key.Time < sortedKeys[hole - 1].Time)
            {
                sortedKeys[hole] = sortedKeys[hole - 1];
                hole--;
            }
            sortedKeys[hole] = key;
        }
    }

    protected readonly record struct Key(float Time, float Value, float InTangent, float OutTangent, int Id);
}

public sealed class CatmullRomCurve : ParamCurve
{
    public override float Evaluate(float t)
    {
        IReadOnlyList<Key> sorted = SortedKeys;
        for (int i = 0; i < sorted.Count; i++)
        {
            Key key = sorted[i];
            if (key.Time > t)
            {
                if (i == 0)
                {
                    break;
                }

                Key previous = sorted[i - 1];
                float p1 = previous.Value;
                float p2 = key.Value;
                float p0 = i >= 2 ? sorted[i - 2].Value : p1;
                float p3 = i + 1 < sorted.Count ? sorted[i + 1].Value : p2;

                float s = (float)(((double)t - previous.Time) / ((double)key.Time - previous.Time));
                return Spline(p0, p1, p2, p3, s);
            }
            if (key.Time == t)
            {
                return key.Value;
            }
        }
        return 0;
    }

    private static float Spline(double p0, double p1, double p2, double p3, double t)
    {
        double t2 = t * t;
        double t3 = t * t2;
        return (float)(((t3 * (-p0 + (p1 * 3) - (p2 * 3) + p3)) +
            (t2 * ((p0 * 2) - (p1 * 5) + (p2 * 4) - p3)) +
            (t * (-p0 + p2)) +
            (p1 * 2)) * 0.5);
    }
}

public sealed class FreeFormCurve : ParamCurve
{
    private readonly List<HermiteKey> curve = [];

    public FreeFormCurve()
    {
        Update();
    }

    public override float Evaluate(float t)
    {
        if (curve.Count == 0)
        {
            return 0;
        }

        int last = curve.Count - 1;
        if (last == 0)
        {
            return curve[0].Value;
        }

        float firstTime = curve[0].Time;
        float lastTime = curve[last].Time;

        if (t < firstTime)
        {
            return curve[0].Value;
        }
        if (t > lastTime)
        {
            return curve[last].Value;
        }

        int key = Math.Clamp(CRuntime.Truncate(((double)t - firstTime) / ((double)lastTime - firstTime) * last), 0, last);
        int p0;

        if (curve[key].Time > t)
        {
            while (key > 0)
            {
                if (curve[key].Time < t)
                {
                    break;
                }
                key--;
            }
            p0 = key;
        }
        else
        {
            while (key <= last)
            {
                if (curve[key].Time > t)
                {
                    break;
                }
                key++;
            }
            p0 = key - 1;
        }

        if (curve[p0].Time == t || p0 >= last)
        {
            return curve[p0].Value;
        }

        return Hermite(curve[p0], curve[p0 + 1], t);
    }

    protected override void Update()
    {
        base.Update();

        curve.Clear();
        foreach (Key key in Keys.Values)
        {
            int index = 0;
            while (index < curve.Count && !(key.Time <= curve[index].Time))
            {
                index++;
            }
            curve.Insert(index, new HermiteKey(key.Value, key.Time, key.InTangent, key.OutTangent));
        }
    }

    private static float Hermite(in HermiteKey p0, in HermiteKey p1, float t)
    {
        if (p1.Time == t)
        {
            return p1.Value;
        }

        if (BitConverter.SingleToInt32Bits(p0.Out) == -1)
        {
            return p0.Value;
        }

        double dt = (double)p1.Time - p0.Time;
        double s = ((double)t - p0.Time) / dt;
        double s2 = s * s;
        double s3 = s * s2;

        double h00 = 2 * s3 - 3 * s2 + 1;
        double h01 = 3 * s2 - 2 * s3;
        double h10 = s3 - 2 * s2 + s;
        double h11 = s3 - s2;

        double result = h10 * p0.Out * dt;
        result += h11 * p1.In * dt;
        result += h00 * p0.Value;
        result += h01 * p1.Value;

        return (float)result;
    }

    private readonly record struct HermiteKey(float Value, float Time, float In, float Out);
}

public static class ThornCurveTypes
{
    public static readonly Dictionary<string, Func<ParamCurve>> Types = new(StringComparer.Ordinal)
    {
        ["FreeFormPCurve"] = () => new FreeFormCurve(),
        ["CatmullRomPCurve"] = () => new CatmullRomCurve(),
    };

    public static ParamCurve? Create(string? name) => name != null && Types.TryGetValue(name, out Func<ParamCurve>? make) ? make() : null;
}
