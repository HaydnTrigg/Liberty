namespace Liberty.Rendering.Materials;

public interface IMaterialBatcherCallback
{
    void BeginPrimitive(object? clientObject, object? clientRoom);
}
