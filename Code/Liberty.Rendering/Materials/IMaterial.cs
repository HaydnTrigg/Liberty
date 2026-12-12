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

    bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags);

    string Name { get; }

    void SetName(string name);

    string TypeName { get; }

    uint PassCount { get; }

    MaterialFlags Flags { get; }

    int OptionCount { get; }

    bool GetOption(int index, out MaterialOption option);

    bool GetOptionValue(int index, out MaterialOptionValue value);

    bool SetOptionValue(int index, in MaterialOptionValue value);
}
