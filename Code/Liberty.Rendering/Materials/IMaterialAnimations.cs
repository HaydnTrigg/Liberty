namespace Liberty.Rendering.Materials;

public interface IMaterialAnimations
{
    IMaterialAnimation? CreateInstance(uint nameCrc);
}
