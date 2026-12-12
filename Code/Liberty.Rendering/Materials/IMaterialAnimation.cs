using System;

namespace Liberty.Rendering.Materials;

public interface IMaterialAnimation
{
    bool GetTransform(Span<float> matrix);

    void Release();
}
