namespace Liberty.Game.Runtime;

public interface IClone<T> : IClone where T : class
{
    T Clone();

    object IClone.CloneObject() => Clone();
}

public interface IClone
{
    object CloneObject();
}
