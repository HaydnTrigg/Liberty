namespace Liberty.Game.Common;

public interface ICopyFrom<T>
{
    void CopyFrom(T other);
}
