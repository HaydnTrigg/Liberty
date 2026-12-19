namespace Liberty.Game.Common;

public class CommonObjectLink(LinkedSpaceObject owner)
{
    private GameObject? _commonObject;

    public GameObject? CommonObject
    {
        get => _commonObject;
        set
        {
            Unwrap();
            _commonObject = value;
            if (value != null)
            {
                owner.WrapperOf(value) = owner;
            }
        }
    }

    private void Unwrap()
    {
        if (_commonObject != null)
        {
            ref LinkedSpaceObject? wrapper = ref owner.WrapperOf(_commonObject);
            if (wrapper == owner)
            {
                wrapper = null;
            }
        }
    }

    protected virtual void Destruct()
    {
        Unwrap();
    }

    public void Delete() => Destruct();
}
