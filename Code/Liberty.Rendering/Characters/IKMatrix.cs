using System;
using Liberty.Platform;

namespace Liberty.Rendering.Characters;

internal sealed class IKVector(int length)
{
    public readonly float[] D = new float[IKMatrix.MaximumDimension];

    public int Length = length;

    public float this[int index] => D[index];
}

internal sealed class IKMatrix(int rows, int columns)
{
    public const int MaximumDimension = 12;

    public readonly float[,] D = new float[MaximumDimension, MaximumDimension];

    public int M = rows;

    public int N = columns;

    public IKMatrix Copy()
    {
        IKMatrix copy = new(M, N);
        Array.Copy(D, copy.D, D.Length);
        return copy;
    }

    public void GetTranspose(IKMatrix result)
    {
        result.M = N;
        result.N = M;
        for (int i = 0; i < M; i++)
        {
            for (int j = 0; j < N; j++)
            {
                result.D[j, i] = D[i, j];
            }
        }
    }

    private static double Sqr(float a) => a == 0.0f ? 0.0 : a * a;

    private static float Sign(float a, float b) => b >= 0.0f ? (float)Math.Abs((double)a) : (float)-Math.Abs((double)a);

    private static float Max(float a, float b) => a > b ? a : b;

    private static bool Vanishes(float a, float b)
    {
        float sum = a + b;
        return sum == b;
    }

    private static double Abs(float a) => Math.Abs((double)a);

    private static float Pythag(float a, float b)
    {
        float absa = (float)Abs(a);
        float absb = (float)Abs(b);
        if (absa > absb)
        {
            return (float)(absa * Math.Sqrt(1.0 + Sqr(absb / absa)));
        }
        return (float)(absb == 0.0 ? 0.0 : absb * Math.Sqrt(1.0 + Sqr(absa / absb)));
    }

    public bool Svdcmp(IKMatrix u, IKVector w, IKMatrix v)
    {
        int m = M;
        int n = N;
        float[,] a = u.D;
        float[,] vd = v.D;
        float[] wd = w.D;
        int i, its, j, jj, k, l = 0, nm = 0;
        float c, f, g, h, s, x, y, z;
        bool flag;

        float[] rv1 = new float[MaximumDimension];

        float scale;
        float anorm;
        g = scale = anorm = 0.0f;
        for (i = 0; i < n; i++)
        {
            l = i + 1;
            rv1[i] = scale * g;
            g = s = scale = 0.0f;
            if (i < m)
            {
                for (k = i; k < m; k++)
                {
                    scale = (float)(scale + Abs(a[k, i]));
                }
                if (scale != 0)
                {
                    for (k = i; k < m; k++)
                    {
                        a[k, i] /= scale;
                        s += a[k, i] * a[k, i];
                    }
                    f = a[i, i];
                    g = -Sign((float)Math.Sqrt(s), f);
                    h = f * g - s;
                    a[i, i] = f - g;
                    for (j = l; j < n; j++)
                    {
                        for (s = 0.0f, k = i; k < m; k++)
                        {
                            s += a[k, i] * a[k, j];
                        }
                        f = s / h;
                        for (k = i; k < m; k++)
                        {
                            a[k, j] += f * a[k, i];
                        }
                    }
                    for (k = i; k < m; k++)
                    {
                        a[k, i] *= scale;
                    }
                }
            }
            wd[i] = scale * g;
            g = s = scale = 0.0f;
            if (i < m && i != n)
            {
                for (k = l; k < n; k++)
                {
                    scale = (float)(scale + Abs(a[i, k]));
                }
                if (scale != 0)
                {
                    for (k = l; k < n; k++)
                    {
                        a[i, k] /= scale;
                        s += a[i, k] * a[i, k];
                    }
                    f = a[i, l];
                    g = -Sign((float)Math.Sqrt(s), f);
                    h = f * g - s;
                    a[i, l] = f - g;
                    for (k = l; k < n; k++)
                    {
                        rv1[k] = a[i, k] / h;
                    }
                    for (j = l; j < m; j++)
                    {
                        for (s = 0.0f, k = l; k < n; k++)
                        {
                            s += a[j, k] * a[i, k];
                        }
                        for (k = l; k < n; k++)
                        {
                            a[j, k] += s * rv1[k];
                        }
                    }
                    for (k = l; k < n; k++)
                    {
                        a[i, k] *= scale;
                    }
                }
            }
            anorm = Max(anorm, (float)(Abs(wd[i]) + Abs(rv1[i])));
        }

        for (i = n - 1; i >= 0; i--)
        {
            if (g != 0)
            {
                for (j = l; j < n; j++)
                {
                    vd[j, i] = (a[i, j] / a[i, l]) / g;
                }
                for (j = l; j < n; j++)
                {
                    for (s = 0.0f, k = l; k < n; k++)
                    {
                        s += a[i, k] * vd[k, j];
                    }
                    for (k = l; k < n; k++)
                    {
                        vd[k, j] += s * vd[k, i];
                    }
                }
            }
            for (j = l; j < n; j++)
            {
                vd[i, j] = vd[j, i] = 0.0f;
            }
            vd[i, i] = 1.0f;
            g = rv1[i];
            l = i;
        }

        for (i = Math.Min(m, n) - 1; i >= 0; i--)
        {
            l = i + 1;
            g = wd[i];
            for (j = l; j < n; j++)
            {
                a[i, j] = 0.0f;
            }
            if (g != 0)
            {
                g = (float)(1.0 / g);
                for (j = l; j < n; j++)
                {
                    for (s = 0.0f, k = l; k < m; k++)
                    {
                        s += a[k, i] * a[k, j];
                    }
                    f = (s / a[i, i]) * g;
                    for (k = i; k < m; k++)
                    {
                        a[k, j] += f * a[k, i];
                    }
                }
                for (j = i; j < m; j++)
                {
                    a[j, i] *= g;
                }
            }
            else
            {
                for (j = i; j < m; j++)
                {
                    a[j, i] = 0.0f;
                }
            }
            ++a[i, i];
        }

        for (k = n - 1; k >= 0; k--)
        {
            for (its = 1; its <= 30; its++)
            {
                flag = true;
                for (l = k; l >= 0; l--)
                {
                    nm = l - 1;
                    if (Vanishes((float)Abs(rv1[l]), anorm))
                    {
                        flag = false;
                        break;
                    }
                    if (Vanishes((float)Abs(wd[nm]), anorm))
                    {
                        break;
                    }
                }
                if (flag)
                {
                    c = 0.0f;
                    s = 1.0f;
                    for (i = l; i <= k; i++)
                    {
                        f = s * rv1[i];
                        rv1[i] = c * rv1[i];
                        if (Vanishes((float)Abs(f), anorm))
                        {
                            break;
                        }
                        g = wd[i];
                        h = Pythag(f, g);
                        wd[i] = h;
                        h = (float)(1.0 / h);
                        c = g * h;
                        s = -f * h;
                        for (j = 0; j < m; j++)
                        {
                            y = a[j, nm];
                            z = a[j, i];
                            a[j, nm] = y * c + z * s;
                            a[j, i] = z * c - y * s;
                        }
                    }
                }
                z = wd[k];
                if (l == k)
                {
                    if (z < 0.0)
                    {
                        wd[k] = -z;
                        for (j = 0; j < n; j++)
                        {
                            vd[j, k] = -vd[j, k];
                        }
                    }
                    break;
                }
                if (its == 30)
                {
                    return false;
                }

                x = wd[l];
                nm = k - 1;
                y = wd[nm];
                g = rv1[nm];
                h = rv1[k];
                f = (float)(((y - z) * (y + z) + (g - h) * (g + h)) / (2.0 * h * y));
                g = Pythag(f, 1.0f);
                f = ((x - z) * (x + z) + h * ((y / (f + Sign(g, f))) - h)) / x;

                c = s = 1.0f;
                for (j = l; j <= nm; j++)
                {
                    i = j + 1;
                    g = rv1[i];
                    y = wd[i];
                    h = s * g;
                    g = c * g;
                    z = Pythag(f, h);
                    rv1[j] = z;
                    c = f / z;
                    s = h / z;
                    f = x * c + g * s;
                    g = g * c - x * s;
                    h = y * s;
                    y *= c;
                    for (jj = 0; jj < n; jj++)
                    {
                        x = vd[jj, j];
                        z = vd[jj, i];
                        vd[jj, j] = x * c + z * s;
                        vd[jj, i] = z * c - x * s;
                    }
                    z = Pythag(f, h);
                    wd[j] = z;
                    if (z != 0)
                    {
                        z = (float)(1.0 / z);
                        c = f * z;
                        s = h * z;
                    }
                    f = c * g + s * y;
                    x = c * y - s * g;
                    for (jj = 0; jj < m; jj++)
                    {
                        y = a[jj, j];
                        z = a[jj, i];
                        a[jj, j] = y * c + z * s;
                        a[jj, i] = z * c - y * s;
                    }
                }
                rv1[l] = 0.0f;
                rv1[k] = f;
                wd[k] = x;
            }
        }

        return true;
    }

    public void GetPseudoInverse(IKMatrix result)
    {
        result.M = N;
        result.N = M;

        IKVector w = new(N);
        IKMatrix v = new(N, N);
        IKMatrix u = Copy();

        if (!Svdcmp(u, w, v))
        {
            Log.Warning("svdcmp: didnt approach a finite soln.");
        }

        for (int i = 0; i < w.Length; i++)
        {
            w.D[i] = w.D[i] < 1e-6 ? 0 : (float)(1.0 / w.D[i]);
        }

        IKMatrix vw = new(v.M, v.N);
        MultiplyByDiagonal(v, w, vw);
        MultiplyByTranspose(vw, u, result);
    }

    public static void MultiplyByDiagonal(IKMatrix m, IKVector v, IKMatrix result)
    {
        result.M = m.M;
        result.N = m.N;
        for (int i = 0; i < m.M; i++)
        {
            for (int j = 0; j < m.N; j++)
            {
                result.D[i, j] = m.D[i, j] * v.D[j];
            }
        }
    }

    public static void MultiplyByTranspose(IKMatrix m1, IKMatrix m2, IKMatrix result)
    {
        result.M = m1.M;
        result.N = m2.M;
        for (int i = 0; i < m1.M; i++)
        {
            for (int j = 0; j < m2.N; j++)
            {
                result.D[i, j] = 0;
                for (int k = 0; k < m1.N; k++)
                {
                    result.D[i, j] += m1.D[i, k] * m2.D[j, k];
                }
            }
        }
    }

    public static void Multiply(IKMatrix m1, IKMatrix m2, IKMatrix result)
    {
        result.M = m1.M;
        result.N = m2.N;
        for (int i = 0; i < m1.M; i++)
        {
            for (int j = 0; j < m2.N; j++)
            {
                result.D[i, j] = 0;
                for (int k = 0; k < m1.N; k++)
                {
                    result.D[i, j] += m1.D[i, k] * m2.D[k, j];
                }
            }
        }
    }

    public void Multiply(IKVector v, IKVector result)
    {
        result.Length = M;
        for (int i = 0; i < M; i++)
        {
            result.D[i] = 0;
            for (int j = 0; j < N; j++)
            {
                result.D[i] += D[i, j] * v[j];
            }
        }
    }
}
