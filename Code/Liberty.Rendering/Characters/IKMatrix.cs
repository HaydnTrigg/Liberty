using System;
using Liberty.Platform;

namespace Liberty.Rendering.Characters;

internal sealed class IKMatrix(int rows, int columns)
{
    public const int MaximumDimension = 12;

    private const int MaxIterations = 30;

    public readonly float[,] Elements = new float[MaximumDimension, MaximumDimension];

    public int Rows = rows;

    public int Columns = columns;

    public IKMatrix Copy()
    {
        IKMatrix copy = new(Rows, Columns);
        Array.Copy(Elements, copy.Elements, Elements.Length);
        return copy;
    }

    public void GetTranspose(IKMatrix result)
    {
        result.Rows = Columns;
        result.Columns = Rows;
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                result.Elements[column, row] = Elements[row, column];
            }
        }
    }

    private static double Square(float value) => value == 0.0f ? 0.0 : value * value;

    private static float Sign(float magnitude, float signSource) => signSource >= 0.0f ? (float)Math.Abs((double)magnitude) : (float)-Math.Abs((double)magnitude);

    private static float Max(float first, float second) => first > second ? first : second;

    private static bool Vanishes(float term, float reference)
    {
        float sum = term + reference;
        return sum == reference;
    }

    private static double Abs(float value) => Math.Abs((double)value);

    private static float Hypotenuse(float first, float second)
    {
        float absoluteFirst = (float)Abs(first);
        float absoluteSecond = (float)Abs(second);
        if (absoluteFirst > absoluteSecond)
        {
            return (float)(absoluteFirst * Math.Sqrt(1.0 + Square(absoluteSecond / absoluteFirst)));
        }
        return (float)(absoluteSecond == 0.0 ? 0.0 : absoluteSecond * Math.Sqrt(1.0 + Square(absoluteFirst / absoluteSecond)));
    }

    public bool DecomposeSingularValues(IKMatrix left, IKVector singularValues, IKMatrix right)
    {
        int rowCount = Rows;
        int columnCount = Columns;
        float[,] leftElements = left.Elements;
        float[,] rightElements = right.Elements;
        float[] diagonal = singularValues.Elements;
        int i, iteration, j, jj, k, l = 0, nm = 0;
        float c, f, g, h, s, x, y, z;
        bool needsCancellation;

        float[] superdiagonal = new float[MaximumDimension];

        float scale;
        float norm;
        g = scale = norm = 0.0f;
        for (i = 0; i < columnCount; i++)
        {
            l = i + 1;
            superdiagonal[i] = scale * g;
            g = s = scale = 0.0f;
            if (i < rowCount)
            {
                for (k = i; k < rowCount; k++)
                {
                    scale = (float)(scale + Abs(leftElements[k, i]));
                }
                if (scale != 0)
                {
                    for (k = i; k < rowCount; k++)
                    {
                        leftElements[k, i] /= scale;
                        s += leftElements[k, i] * leftElements[k, i];
                    }
                    f = leftElements[i, i];
                    g = -Sign((float)Math.Sqrt(s), f);
                    h = f * g - s;
                    leftElements[i, i] = f - g;
                    for (j = l; j < columnCount; j++)
                    {
                        for (s = 0.0f, k = i; k < rowCount; k++)
                        {
                            s += leftElements[k, i] * leftElements[k, j];
                        }
                        f = s / h;
                        for (k = i; k < rowCount; k++)
                        {
                            leftElements[k, j] += f * leftElements[k, i];
                        }
                    }
                    for (k = i; k < rowCount; k++)
                    {
                        leftElements[k, i] *= scale;
                    }
                }
            }
            diagonal[i] = scale * g;
            g = s = scale = 0.0f;
            if (i < rowCount && i != columnCount)
            {
                for (k = l; k < columnCount; k++)
                {
                    scale = (float)(scale + Abs(leftElements[i, k]));
                }
                if (scale != 0)
                {
                    for (k = l; k < columnCount; k++)
                    {
                        leftElements[i, k] /= scale;
                        s += leftElements[i, k] * leftElements[i, k];
                    }
                    f = leftElements[i, l];
                    g = -Sign((float)Math.Sqrt(s), f);
                    h = f * g - s;
                    leftElements[i, l] = f - g;
                    for (k = l; k < columnCount; k++)
                    {
                        superdiagonal[k] = leftElements[i, k] / h;
                    }
                    for (j = l; j < rowCount; j++)
                    {
                        for (s = 0.0f, k = l; k < columnCount; k++)
                        {
                            s += leftElements[j, k] * leftElements[i, k];
                        }
                        for (k = l; k < columnCount; k++)
                        {
                            leftElements[j, k] += s * superdiagonal[k];
                        }
                    }
                    for (k = l; k < columnCount; k++)
                    {
                        leftElements[i, k] *= scale;
                    }
                }
            }
            norm = Max(norm, (float)(Abs(diagonal[i]) + Abs(superdiagonal[i])));
        }

        for (i = columnCount - 1; i >= 0; i--)
        {
            if (g != 0)
            {
                for (j = l; j < columnCount; j++)
                {
                    rightElements[j, i] = (leftElements[i, j] / leftElements[i, l]) / g;
                }
                for (j = l; j < columnCount; j++)
                {
                    for (s = 0.0f, k = l; k < columnCount; k++)
                    {
                        s += leftElements[i, k] * rightElements[k, j];
                    }
                    for (k = l; k < columnCount; k++)
                    {
                        rightElements[k, j] += s * rightElements[k, i];
                    }
                }
            }
            for (j = l; j < columnCount; j++)
            {
                rightElements[i, j] = rightElements[j, i] = 0.0f;
            }
            rightElements[i, i] = 1.0f;
            g = superdiagonal[i];
            l = i;
        }

        for (i = Math.Min(rowCount, columnCount) - 1; i >= 0; i--)
        {
            l = i + 1;
            g = diagonal[i];
            for (j = l; j < columnCount; j++)
            {
                leftElements[i, j] = 0.0f;
            }
            if (g != 0)
            {
                g = (float)(1.0 / g);
                for (j = l; j < columnCount; j++)
                {
                    for (s = 0.0f, k = l; k < rowCount; k++)
                    {
                        s += leftElements[k, i] * leftElements[k, j];
                    }
                    f = (s / leftElements[i, i]) * g;
                    for (k = i; k < rowCount; k++)
                    {
                        leftElements[k, j] += f * leftElements[k, i];
                    }
                }
                for (j = i; j < rowCount; j++)
                {
                    leftElements[j, i] *= g;
                }
            }
            else
            {
                for (j = i; j < rowCount; j++)
                {
                    leftElements[j, i] = 0.0f;
                }
            }
            ++leftElements[i, i];
        }

        for (k = columnCount - 1; k >= 0; k--)
        {
            for (iteration = 1; iteration <= MaxIterations; iteration++)
            {
                needsCancellation = true;
                for (l = k; l >= 0; l--)
                {
                    nm = l - 1;
                    if (Vanishes((float)Abs(superdiagonal[l]), norm))
                    {
                        needsCancellation = false;
                        break;
                    }
                    if (Vanishes((float)Abs(diagonal[nm]), norm))
                    {
                        break;
                    }
                }
                if (needsCancellation)
                {
                    c = 0.0f;
                    s = 1.0f;
                    for (i = l; i <= k; i++)
                    {
                        f = s * superdiagonal[i];
                        superdiagonal[i] = c * superdiagonal[i];
                        if (Vanishes((float)Abs(f), norm))
                        {
                            break;
                        }
                        g = diagonal[i];
                        h = Hypotenuse(f, g);
                        diagonal[i] = h;
                        h = (float)(1.0 / h);
                        c = g * h;
                        s = -f * h;
                        for (j = 0; j < rowCount; j++)
                        {
                            y = leftElements[j, nm];
                            z = leftElements[j, i];
                            leftElements[j, nm] = y * c + z * s;
                            leftElements[j, i] = z * c - y * s;
                        }
                    }
                }
                z = diagonal[k];
                if (l == k)
                {
                    if (z < 0.0)
                    {
                        diagonal[k] = -z;
                        for (j = 0; j < columnCount; j++)
                        {
                            rightElements[j, k] = -rightElements[j, k];
                        }
                    }
                    break;
                }
                if (iteration == MaxIterations)
                {
                    return false;
                }

                x = diagonal[l];
                nm = k - 1;
                y = diagonal[nm];
                g = superdiagonal[nm];
                h = superdiagonal[k];
                f = (float)(((y - z) * (y + z) + (g - h) * (g + h)) / (2.0 * h * y));
                g = Hypotenuse(f, 1.0f);
                f = ((x - z) * (x + z) + h * ((y / (f + Sign(g, f))) - h)) / x;

                c = s = 1.0f;
                for (j = l; j <= nm; j++)
                {
                    i = j + 1;
                    g = superdiagonal[i];
                    y = diagonal[i];
                    h = s * g;
                    g = c * g;
                    z = Hypotenuse(f, h);
                    superdiagonal[j] = z;
                    c = f / z;
                    s = h / z;
                    f = x * c + g * s;
                    g = g * c - x * s;
                    h = y * s;
                    y *= c;
                    for (jj = 0; jj < columnCount; jj++)
                    {
                        x = rightElements[jj, j];
                        z = rightElements[jj, i];
                        rightElements[jj, j] = x * c + z * s;
                        rightElements[jj, i] = z * c - x * s;
                    }
                    z = Hypotenuse(f, h);
                    diagonal[j] = z;
                    if (z != 0)
                    {
                        z = (float)(1.0 / z);
                        c = f * z;
                        s = h * z;
                    }
                    f = c * g + s * y;
                    x = c * y - s * g;
                    for (jj = 0; jj < rowCount; jj++)
                    {
                        y = leftElements[jj, j];
                        z = leftElements[jj, i];
                        leftElements[jj, j] = y * c + z * s;
                        leftElements[jj, i] = z * c - y * s;
                    }
                }
                superdiagonal[l] = 0.0f;
                superdiagonal[k] = f;
                diagonal[k] = x;
            }
        }

        return true;
    }

    public void GetPseudoInverse(IKMatrix result)
    {
        result.Rows = Columns;
        result.Columns = Rows;

        IKVector singularValues = new(Columns);
        IKMatrix right = new(Columns, Columns);
        IKMatrix left = Copy();

        if (!DecomposeSingularValues(left, singularValues, right))
        {
            Log.Warning("svdcmp: didnt approach a finite soln.");
        }

        for (int valueIndex = 0; valueIndex < singularValues.Length; valueIndex++)
        {
            singularValues.Elements[valueIndex] = singularValues.Elements[valueIndex] < 1e-6 ? 0 : (float)(1.0 / singularValues.Elements[valueIndex]);
        }

        IKMatrix rightScaled = new(right.Rows, right.Columns);
        MultiplyByDiagonal(right, singularValues, rightScaled);
        MultiplyByTranspose(rightScaled, left, result);
    }

    public static void MultiplyByDiagonal(IKMatrix matrix, IKVector diagonal, IKMatrix result)
    {
        result.Rows = matrix.Rows;
        result.Columns = matrix.Columns;
        for (int row = 0; row < matrix.Rows; row++)
        {
            for (int column = 0; column < matrix.Columns; column++)
            {
                result.Elements[row, column] = matrix.Elements[row, column] * diagonal.Elements[column];
            }
        }
    }

    public static void MultiplyByTranspose(IKMatrix left, IKMatrix right, IKMatrix result)
    {
        result.Rows = left.Rows;
        result.Columns = right.Rows;
        for (int row = 0; row < left.Rows; row++)
        {
            for (int column = 0; column < right.Columns; column++)
            {
                result.Elements[row, column] = 0;
                for (int inner = 0; inner < left.Columns; inner++)
                {
                    result.Elements[row, column] += left.Elements[row, inner] * right.Elements[column, inner];
                }
            }
        }
    }

    public static void Multiply(IKMatrix left, IKMatrix right, IKMatrix result)
    {
        result.Rows = left.Rows;
        result.Columns = right.Columns;
        for (int row = 0; row < left.Rows; row++)
        {
            for (int column = 0; column < right.Columns; column++)
            {
                result.Elements[row, column] = 0;
                for (int inner = 0; inner < left.Columns; inner++)
                {
                    result.Elements[row, column] += left.Elements[row, inner] * right.Elements[inner, column];
                }
            }
        }
    }

    public void Multiply(IKVector vector, IKVector result)
    {
        result.Length = Rows;
        for (int row = 0; row < Rows; row++)
        {
            result.Elements[row] = 0;
            for (int column = 0; column < Columns; column++)
            {
                result.Elements[row] += Elements[row, column] * vector[column];
            }
        }
    }
}
