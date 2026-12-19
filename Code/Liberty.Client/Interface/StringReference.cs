using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class StringReference
{
    public StringReference() => Value = null;

    public Font.String? Value;

    public virtual void Delete()
    {
        if (Value != null)
        {
            Value.Release();
            Value = null;
        }
    }
}
