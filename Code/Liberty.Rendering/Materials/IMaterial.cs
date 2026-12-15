using Liberty.Files;
using Liberty.Files.Utf;

namespace Liberty.Rendering.Materials;

public interface IMaterial
{
    bool Initialize(MaterialServices services);

    bool Load(UtfArchive archive, UtfEntry directory);

    bool Verify(uint maxPasses, float maxDetailLevel);

    bool Update(float seconds);

    bool Apply(MaterialContext? context);

    bool Unapply(MaterialContext? context);

    bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options);

    string Name { get; }

    void SetName(string name);

    string TypeName { get; }

    uint PassCount { get; }

    bool IsTranslucent { get; }

    bool DrawsOpacityPass { get; }

    bool IsTwoSided { get; }

    bool AppliesPerPrimitive { get; }

    int OptionCount { get; }

    bool GetOption(int index, out MaterialOption option);

    bool GetOptionValue(int index, out MaterialOptionValue value);

    bool SetOptionValue(int index, in MaterialOptionValue value);
}
