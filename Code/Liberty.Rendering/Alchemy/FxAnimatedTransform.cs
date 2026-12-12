using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxAnimatedTransform
{
    private const int ChannelCount = 9;
    private const uint AllConstant = 0x1FF;
    private const uint TranslationChannels = 0x007;
    private const uint RotationChannels = 0x038;
    private const uint ScaleChannels = 0x1C0;

    private static readonly float[] s_defaultValues = [0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f, 1.0f, 1.0f];

    private readonly FxAnimatedSingleRamp[] _channels = new FxAnimatedSingleRamp[ChannelCount];
    private uint _constantMask = AllConstant;

    public FxAnimatedTransform()
    {
        for (int index = 0; index < ChannelCount; index++)
        {
            _channels[index] = FxAnimatedSingleRamp.Constant(s_defaultValues[index]);
        }
        Reset();
    }

    public bool IsIdentity => _constantMask == AllConstant;

    public FxAnimatedSingleRamp GetChannel(int index) => _channels[index];

    public void Reset()
    {
        for (int index = 0; index < ChannelCount; index++)
        {
            _channels[index].Clear();
            _channels[index].AddKey(0.0f, new FxAnimatedSingle { DefaultValue = s_defaultValues[index] });
        }
        _constantMask = AllConstant;
    }

    public void UpdateConstantMask()
    {
        _constantMask = 0;
        for (int index = 0; index < ChannelCount; index++)
        {
            if (IsConstant(index))
            {
                _constantMask |= 1u << index;
            }
        }
    }

    public Transform Sample(float parameter, float time)
    {
        Transform result = Transform.Identity;
        if (_constantMask == AllConstant)
        {
            return result;
        }
        if ((_constantMask & RotationChannels) != RotationChannels)
        {
            float yaw = _channels[4].Sample(parameter, time);
            float roll = _channels[5].Sample(parameter, time);
            float pitch = _channels[3].Sample(parameter, time);
            result.Orientation.SetOrientation(pitch, roll, yaw);
        }
        if ((_constantMask & ScaleChannels) != ScaleChannels)
        {
            Transform scale = Transform.Identity;
            scale.Orientation.SetI(new Vector(_channels[6].Sample(parameter, time), 0.0f, 0.0f));
            scale.Orientation.SetJ(new Vector(0.0f, _channels[7].Sample(parameter, time), 0.0f));
            scale.Orientation.SetK(new Vector(0.0f, 0.0f, _channels[8].Sample(parameter, time)));
            result = scale * result;
        }
        if ((_constantMask & TranslationChannels) != TranslationChannels)
        {
            float z = _channels[2].Sample(parameter, time);
            float y = _channels[1].Sample(parameter, time);
            float x = _channels[0].Sample(parameter, time);
            result.Translation = new Vector(x, y, z);
        }
        return result;
    }

    private bool IsConstant(int index)
    {
        FxAnimatedSingleRamp channel = _channels[index];
        for (int key = 0; key < channel.KeyCount; key++)
        {
            FxAnimatedSingle curve = channel.GetKeyCurve(key);
            float value;
            int count = curve.KeyCount;
            if (count == 0)
            {
                value = curve.DefaultValue;
            }
            else if (count == 1)
            {
                value = curve.GetKey(0).Value;
            }
            else
            {
                return false;
            }
            if (value != s_defaultValues[index])
            {
                return false;
            }
        }
        return true;
    }
}
