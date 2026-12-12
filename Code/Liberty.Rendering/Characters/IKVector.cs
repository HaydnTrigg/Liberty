namespace Liberty.Rendering.Characters;

internal sealed class IKVector(int length)
{
    public readonly float[] Elements = new float[IKMatrix.MaximumDimension];

    public int Length = length;

    public float this[int index] => Elements[index];
}
