using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class StringReference
{
    public StringReference()
    {
        Value = null;
    }

    public Font.String? Value;

    protected virtual void Destruct()
    {
        if (Value != null)
        {
            Value.Release();
            Value = null;
        }
    }

    public void Delete() => Destruct();
}
