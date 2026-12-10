using System;

namespace Liberty.Rendering.Materials;

public interface IMaterialAnimations
{
    IMaterialAnimation? CreateInstance(uint nameCrc);
}

public interface IMaterialAnimation
{
    bool GetTransform(Span<float> matrix);

    void Release();
}
