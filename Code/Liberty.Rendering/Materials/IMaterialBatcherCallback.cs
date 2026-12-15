namespace Liberty.Rendering.Materials;

public interface IMaterialBatcherCallback
{
    void BeginPrimitive(IBatchClient? client);
}
