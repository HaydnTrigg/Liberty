using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal class FxNodeProperties
{
    public string? ClassName;

    public readonly FxAnimatedTransform Transform = new();

    public float LifeSpan = 3.0f;

    public string? Name { get; private set; }

    public void SetName(string? name) => Name = name;

    public virtual void SetBool(uint key, bool value)
    {
    }

    public virtual void SetInt(uint key, int value)
    {
    }

    public virtual void SetFloat(uint key, float value)
    {
        if (key != FxPropertyKeys.NodeLifeSpan)
        {
            return;
        }
        LifeSpan = value;
    }

    public virtual void SetBlend(uint key, FxBlendPair value)
    {
    }

    public virtual bool SetString(uint key, string? value)
    {
        if (key == FxPropertyKeys.NodeName)
        {
            SetName(value);
            return true;
        }
        if (key == FxPropertyKeys.NodeClassName)
        {
            Log.Warning("You can't set class name!!\n");
        }
        return false;
    }

    public virtual FxRampSingleRamp? GetRampSingleRamp(uint key) => null;

    public virtual FxRampColorRamp? GetRampColorRamp(uint key) => null;

    public virtual FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => null;

    public virtual FxAnimatedTransform? GetTransform(uint key) => key == FxPropertyKeys.NodeTransform ? Transform : null;
}
