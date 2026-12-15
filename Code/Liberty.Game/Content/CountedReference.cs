using System;
namespace Liberty.Game.Content;

public sealed class CountedReference<T> : global::System.IDisposable where T : class, IReferenceCounted
{
    public CountedReference()
    {
    }

    public CountedReference(T? target)
    {
        Object = target;
        Object?.AddReference();
    }

    public void Dispose() => Release();

    public void Release()
    {
        if (Object != null)
        {
            Object.Release();
            Object = null;
        }
    }

    public void CopyFrom<TDerived>(CountedReference<TDerived> other) where TDerived : class, T
    {
        if (Object != other.Object)
        {
            Release();
            Object = other.Required;
            Object.AddReference();
        }
    }

    public void Assign(CountedReference<T> other)
    {
        Release();
        Object = other.Object;
        Object?.AddReference();
    }

    public void CopyFrom(T? other)
    {
        if (Object != other)
        {
            Release();
            Object = other;
            Object?.AddReference();
        }
    }

    public T Required => Object ?? throw new InvalidOperationException($"The {typeof(T).Name} reference is empty.");

    public T? Object;
}
