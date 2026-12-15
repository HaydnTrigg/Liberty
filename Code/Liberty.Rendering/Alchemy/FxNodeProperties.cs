using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal class FxNodeProperties
{
    public string? ClassName;

    public readonly FxAnimatedTransform Transform = new();

    public float LifeSpan = 3.0f;

    public string? Name { get; private set; }

    public void SetName(string? name) => Name = name;

    public virtual void SetBool(FxPropertyKey key, bool value)
    {
    }

    public virtual void SetInt(FxPropertyKey key, int value)
    {
    }

    public virtual void SetFloat(FxPropertyKey key, float value)
    {
        if (key != FxPropertyKey.NodeLifeSpan)
        {
            return;
        }
        LifeSpan = value;
    }

    public virtual void SetBlend(FxPropertyKey key, FxBlendPair value)
    {
    }

    public virtual bool SetString(FxPropertyKey key, string? value)
    {
        if (key == FxPropertyKey.NodeName)
        {
            SetName(value);
            return true;
        }
        if (key == FxPropertyKey.NodeClassName)
        {
            Log.Warning("You can't set class name!!\n");
        }
        return false;
    }

    public virtual FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => null;

    public virtual FxRampColorRamp? GetRampColorRamp(FxPropertyKey key) => null;

    public virtual FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => null;

    public virtual FxAnimatedTransform? GetTransform(FxPropertyKey key) => key == FxPropertyKey.NodeTransform ? Transform : null;
}
