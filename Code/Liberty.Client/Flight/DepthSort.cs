using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class DepthSort
{
    public abstract class Item
    {
        public abstract void Render(global::Liberty.Engine.Cameras.IRenderCamera? camera);

        public float DistanceSquared;
    }

    public class ObjectItem : DepthSort.Item
    {
        public ObjectItem(float distanceSquared, ClientGameObject? @object, ObjectLod lod)
        {
            this.Object = @object;
            this.Lod = lod;
            this.DistanceSquared = distanceSquared;
        }

        public override void Render(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            Object!.Draw(camera, Lod.Clone(), null);
        }

        public ClientGameObject? Object;
        public ObjectLod Lod = new();
    }

    public class ItemLists
    {
        public float FarDistance;

        public void Clear()
        {
            foreach (List<DepthSort.Item> list in s_lists)
            {
                list.Clear();
            }
        }

        public void Sort()
        {
            foreach (List<DepthSort.Item> list in s_lists)
            {
                list.SortAsVisualCpp((first, second) => first.DistanceSquared > second.DistanceSquared);
            }
        }

        public void AddNear(DepthSort.Item? item)
        {
            Add((int)ListIndex.Near, item);
        }

        public void AddFar(DepthSort.Item? item)
        {
            Add((int)ListIndex.Far, item);
        }

        public void AddObject(ClientGameObject? @object, EngineCamera? camera)
        {
            Vector offset = @object!.GetPosition() - camera!.Position;
            float distanceSquared = offset.X * offset.X + offset.Y * offset.Y + offset.Z * offset.Z;

            if (distanceSquared >= CameraDistances.FadeDistance * CameraDistances.FadeDistance)
            {
                if (@object.Kind == (int)ObjectKind.Solar && CameraNebula.State != CameraNebula.Inside)
                {
                    camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                    ObjectLod farLod = @object.GetLod(camera, null);
                    camera.SetClip(camera.ZNear, FarDistance);
                    if (farLod.Visibility >= MinVisibility && farLod.Level < 2)
                    {
                        float immersion = 0.0f;
                        if (@object.GetZone(ref immersion) == null)
                        {
                            Add((int)ListIndex.Far, new ObjectItem(distanceSquared, @object, farLod.Clone()));
                        }
                    }
                }
                return;
            }

            if (@object.Kind == (int)ObjectKind.Solar && (Solar.Cast(@object)!.Type & (ObjectType.Moon | ObjectType.Planet | ObjectType.Sun)) != 0 &&
                ((ClientSolar)@object).Star == null)
            {
                Vector center = default;
                float radius = @object.GetRadius(ref center);
                distanceSquared -= radius * radius;
            }

            int list = (int)ListIndex.Near;
            if (CameraNebula.Current != null)
            {
                float immersion = 0.0f;
                if (@object.GetZone(ref immersion) != CameraNebula.Current)
                {
                    if (immersion > HiddenImmersion)
                    {
                        return;
                    }
                    immersion = 0.0f;
                }
                else if (immersion > 0.0f)
                {
                    list = (int)ListIndex.Nebula;
                }

                if (CameraNebula.State == CameraNebula.Inside)
                {
                    if (immersion <= 0.0f)
                    {
                        return;
                    }
                }
                else if (CameraNebula.State == CameraNebula.None)
                {
                    if (immersion >= 1.0f)
                    {
                        return;
                    }
                }
                else if (immersion >= 1.0f && distanceSquared > CameraNebula.FadeDistanceSquared)
                {
                    return;
                }
            }

            ObjectLod lod = @object.GetLod(camera, null);
            if (lod.Visibility < MinVisibility || lod.Level >= 2)
            {
                return;
            }

            if (distanceSquared < NearDistanceSquared)
            {
                list = CameraNebula.State != CameraNebula.None ? (int)ListIndex.Nebula : (int)ListIndex.Near;
            }

            EquippedObject? equipped = EquippedObject.Cast(@object);
            if (equipped != null && equipped.EquippedArchetype() != null && equipped.EquippedArchetype()!.Nomad)
            {
                list += (int)ListIndex.Nomad;
            }

            Add(list, new ObjectItem(distanceSquared, @object, lod.Clone()));
        }

        public void AddObjects(int kind, EngineCamera? camera)
        {
            for (ClientGameObject? @object = ObjectDatabase.First(kind); @object != null; @object = @object.Next)
            {
                AddObject(@object, camera);
            }
        }

        public void DrawList(EngineCamera? camera, int list, bool noDepth)
        {
            OpenGl.PerspectiveCamera(camera);
            foreach (DepthSort.Item? item in s_lists[list])
            {
                if (noDepth)
                {
                    SetDepth(false);
                }
                item!.Render(camera);
                RenderHost.Batcher.Flush(true);
            }
            if (noDepth)
            {
                SetDepth(true);
            }
        }

        public void DrawFar(EngineCamera? camera)
        {
            if (s_lists[(int)ListIndex.Far].Count != 0)
            {
                SetDepth(false);
                camera!.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                DrawList(camera, (int)ListIndex.Far, true);
            }
        }

        public void Draw(EngineCamera? camera)
        {
            camera!.SetClip(camera.ZNear, FarDistance);
            SetDepth(true);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);

            if (CameraNebula.State == CameraNebula.None)
            {
                if (CameraNebula.Current != null)
                {
                    camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                    CameraNebula.Current.DrawExterior(camera);
                    camera.SetClip(camera.ZNear, FarDistance);
                    DrawList(camera, (int)ListIndex.Nebula, false);
                    camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                    CameraNebula.Current.DrawInterior(camera);
                    camera.SetClip(camera.ZNear, FarDistance);
                }
                DrawList(camera, (int)ListIndex.Near, false);
                PlanetaryRings.DrawClouds(camera);
                AsteroidFields.Draw(camera);
                DrawList(camera, (int)ListIndex.Nomad, false);
                return;
            }

            DrawList(camera, (int)ListIndex.Near, false);
            DrawList(camera, (int)ListIndex.Nomad, false);
            if (CameraNebula.State == CameraNebula.Near)
            {
                camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                CameraNebula.Current!.DrawExterior(camera);
                camera.SetClip(camera.ZNear, FarDistance);
            }
            CameraNebula.Current!.DrawFog(camera);

            foreach (StarEffects.Star? star in StarEffects.GetStars()!)
            {
                float size = CameraNebula.Current.GetSunBurnthroughScaler();
                float alpha = CameraNebula.Current.GetSunBurnthroughIntensity() * CameraNebula.Current.GetFogAmount();
                star!.DrawParts(camera, alpha, size);
            }

            if (CameraNebula.State == CameraNebula.Near)
            {
                camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                CameraNebula.Current.DrawInterior(camera);
                camera.SetClip(camera.ZNear, FarDistance);
            }
            DrawList(camera, (int)ListIndex.Nebula, false);
            CameraNebula.Current.DrawZoneShell(camera);
            AsteroidFields.Draw(camera);
            DrawList(camera, (int)ListIndex.NomadNebula, false);
            CameraNebula.Current.DrawClouds(camera);
        }

        internal const float HiddenImmersion = 0.25f;
        internal const float NearDistanceSquared = (float)(200.0f * 200.0f);
        internal const ushort MinVisibility = 3;

        internal static void Add(int list, DepthSort.Item? item)
        {
            s_lists[list].Add(item!);
        }

        internal static void SetDepth(bool enabled)
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, enabled ? 1u : 0u);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, enabled ? 1u : 0u);
        }
    }
    public static DepthSort.ItemLists Lists = new();

    public enum ListIndex
    {
        Near = 0,
        Nebula = 1,
        Far = 2,
        Nomad = 3,
        NomadNebula = 4,
        Count = 5,
    }

    internal static List<DepthSort.Item>[] s_lists = Arrays.New((int)ListIndex.Count, () => new List<DepthSort.Item>());

    public static void Shutdown()
    {
        Lists.Clear();
        foreach (List<DepthSort.Item> list in s_lists)
        {
            list.Clear();
        }
    }
}
