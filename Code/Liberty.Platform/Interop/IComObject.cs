using System;

namespace Liberty.Platform.Interop;

public interface IComObject<TSelf> where TSelf : ComObject, IComObject<TSelf>
{
    static abstract Guid Iid { get; }

    static abstract TSelf Wrap(nint pointer);
}
