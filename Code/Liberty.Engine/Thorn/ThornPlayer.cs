using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public sealed class ThornPlayer : IGeoTransformControl, IScriptControl
{
    private const int SortMax = 16;

    private readonly ThornScene scene = new();
    private readonly List<ScriptEntity> entities = [];
    private readonly List<ScriptEvent> events = [];
    private readonly List<ScriptEvent> pendingEvents = [];
    private readonly List<ScriptEvent> runningEvents = [];
    private readonly List<float> endTimes = [];
    private readonly List<ScriptEntity> updatedEntities = [];
    private Transform sceneInverse = Transform.Identity;
    private uint updateTime;
    private uint loopTime;

    public IUserEventStrings? UserEventStrings { get; set; }

    public uint Duration { get; set; }

    public uint CurrentTime { get; private set; }

    public bool Looping { get; set; }

    public ThornState State { get; private set; } = ThornState.Invalid;

    public int EntityCount => entities.Count;

    public int EventCount => events.Count;

    public bool Read(byte[]? bytes, string name)
    {
        if (State != ThornState.Invalid)
        {
            Reset();
        }
        if (bytes == null)
        {
            return true;
        }
        if (bytes.Length == 0)
        {
            Log.Error("THORN: unable to read a script file");
            return false;
        }
        ThnTable? globals = ThnScripts.Find(bytes);
        if (globals == null)
        {
            Log.Once(LogSeverity.Error, $"ThornPlayer.Read {name}", $"THORN: the script {name} is not one of the " +
                "scripts built into the game: DATA's .thn files changed since the game was built. Build the game " +
                "again; until then the scene is skipped.");
            return false;
        }
        return ReadScript(globals);
    }

    public bool ReadScriptFile(Liberty.Files.FileSystems.FileSystem? file)
    {
        if (file == null)
        {
            return Read(null, "");
        }
        uint size = file.GetSize(0, out _);
        if (size < 1 || size == Liberty.Files.FileSystems.FileSystem.InvalidValue)
        {
            Log.Error("THORN: unable to read a script file");
            return false;
        }
        byte[] bytes = new byte[size];
        file.Read(0, bytes, out uint read);
        if (size != read)
        {
            Log.Error("THORN: unable to read a script file");
            return false;
        }
        string name = file.GetFileName();
        return Read(bytes, name.Length > 79 ? name[..79] : name);
    }

    public Liberty.Files.FileSystems.GenResult LoadScript(string? name)
    {
        Liberty.Files.FileSystems.FileSystem? file = null;
        if (name != null)
        {
            Liberty.Files.FileSystems.GenResult result = Liberty.Files.FileSystems.FileSystemFactory.Create(
                new Liberty.Files.FileSystems.OpenDescription(name), out file);
            if (result < Liberty.Files.FileSystems.GenResult.Ok)
            {
                return result;
            }
        }
        try
        {
            return ReadScriptFile(file) || file == null ? Liberty.Files.FileSystems.GenResult.Ok : Liberty.Files.FileSystems.GenResult.Generic;
        }
        finally
        {
            file?.Release();
        }
    }

    public bool Read(ThnTable globals)
    {
        if (State != ThornState.Invalid)
        {
            Reset();
        }
        return ReadScript(globals);
    }

    public int GetEntityId(int index) => (uint)index < (uint)entities.Count ? index : ThornEntity.InvalidIndex;

    public ThornEntity? GetEntityData(int entityId) => FindEntity(entityId)?.Data;

    public ThornEntity? GetEntityDataByIndex(int index) => (uint)index < (uint)entities.Count ? entities[index].Data : null;

    public bool GetEntityPosition(int entityId, out Vector position)
    {
        position = default;
        if (FindEntity(entityId) is not ScriptEntity entity)
        {
            return false;
        }
        position = entity.InitialPosition;
        if (entity.Scene != null)
        {
            position = entity.Scene.Transform * position;
        }
        return true;
    }

    public bool GetEntityOrientation(int entityId, out Matrix3 orientation)
    {
        orientation = default;
        if (FindEntity(entityId) is not ScriptEntity entity)
        {
            return false;
        }
        orientation = entity.InitialOrientation;
        if (entity.Scene != null)
        {
            orientation = entity.Scene.Transform.Orientation * orientation;
        }
        return true;
    }

    public bool SetEntityData(int entityId, ThornEntity entity)
    {
        if (FindEntity(entityId) is not ScriptEntity scriptEntity)
        {
            return false;
        }
        scriptEntity.SetData(entity);
        return true;
    }

    public bool Bind(int entityId, object component) => FindEntity(entityId)?.Bind(component) ?? false;

    public bool Release(int entityId)
    {
        if (FindEntity(entityId) is not ScriptEntity entity)
        {
            return false;
        }
        entity.Release();
        return true;
    }

    public int GetEntityUserStringCount(int entityId) => FindEntity(entityId)?.UserStrings.Count ?? 0;

    public string? GetEntityUserStringName(int entityId, int index)
    {
        if (FindEntity(entityId) is ScriptEntity entity && (uint)index < (uint)entity.UserStrings.Count)
        {
            foreach (string name in entity.UserStrings.Keys)
            {
                if (index-- == 0)
                {
                    return name;
                }
            }
        }
        return null;
    }

    public bool GetEntityUserString(int entityId, string? name, out string? text)
    {
        text = null;
        return name != null && FindEntity(entityId) is ScriptEntity entity && entity.UserStrings.TryGetValue(name, out text);
    }

    public bool SetEntityUserString(int entityId, string? name, string? text)
    {
        if (FindEntity(entityId) is not ScriptEntity entity || name == null || text == null)
        {
            return false;
        }
        entity.UserStrings[name] = text;
        return true;
    }

    public bool AddEntity(ThornEntity entity, out int entityId)
    {
        entityId = ThornEntity.InvalidIndex;

        ScriptEntity scriptEntity;
        switch (entity.EntityType)
        {
            case ThornEntityType.Compound:
            case ThornEntityType.Deformable:
                scriptEntity = new CompoundEntity(entity);
                updatedEntities.Add(scriptEntity);
                break;
            case ThornEntityType.Camera:
            case ThornEntityType.Monitor:
                scriptEntity = new CameraEntity(entity);
                break;
            case ThornEntityType.Light:
                scriptEntity = new LightEntity(entity);
                break;
            case ThornEntityType.Sound:
                scriptEntity = new SoundEntity(entity);
                break;
            case ThornEntityType.Marker:
            case ThornEntityType.Hardpoint:
                scriptEntity = new MarkerEntity(entity);
                break;
            case ThornEntityType.MotionPath:
                scriptEntity = new MotionPathEntity(entity);
                break;
            case ThornEntityType.Scene:
                SceneEntity sceneEntity = new(entity);
                scene.Front = sceneEntity.SceneData.Props.Front;
                scene.Up = sceneEntity.SceneData.Props.Up;
                scriptEntity = sceneEntity;
                break;
            case ThornEntityType.SubScene:
                scriptEntity = new SceneEntity(entity);
                updatedEntities.Add(scriptEntity);
                break;
            case ThornEntityType.PSys:
                scriptEntity = new PSysEntity(entity);
                updatedEntities.Add(scriptEntity);
                break;
            default:
                return false;
        }

        scriptEntity.Scene = scene;
        entityId = entities.Count;
        entities.Add(scriptEntity);

        if (State == ThornState.Invalid)
        {
            State = ThornState.Ready;
        }
        return true;
    }

    public ThornEvent? GetEventData(int eventId)
    {
        foreach (ScriptEvent scriptEvent in events)
        {
            if (scriptEvent.Id == eventId)
            {
                return scriptEvent.Data;
            }
        }
        return null;
    }

    public ThornEvent? GetEventDataByIndex(int index) => (uint)index < (uint)events.Count ? events[index].Data : null;

    public bool AddEvent(ThornEvent data, out int eventId)
    {
        eventId = ThornEvent.InvalidIndex;

        if (data.EntityIndex1 < 0 || FindEntity(data.EntityIndex1) == null)
        {
            return false;
        }
        if (data.EntityIndex2 >= 0)
        {
            if (FindEntity(data.EntityIndex2) == null)
            {
                return false;
            }
        }
        else if (data.EventType is ThornEventType.SetCamera or ThornEventType.StartPathAnimation or ThornEventType.AttachEntity or
            ThornEventType.ConnectHardpoints or ThornEventType.StartIK)
        {
            return false;
        }

        ScriptEvent? scriptEvent = ScriptEvent.Create(data.EventType, data);
        if (scriptEvent != null)
        {
            scriptEvent.Scene = scene;

            int where = 0;
            while (where < events.Count && !(events[where].Time > scriptEvent.Time))
            {
                where++;
            }
            events.Insert(where, scriptEvent);
            eventId = scriptEvent.Id;
        }
        return true;
    }

    public void Start(uint startTime = 0)
    {
        switch (State)
        {
            case ThornState.Ready:
            case ThornState.Stopped:
            case ThornState.Complete:
                CurrentTime = 0;
                ResetPending();
                break;
            case ThornState.Looping:
                ResetPending();
                break;
            case ThornState.Paused:
                State = ThornState.Playing;
                Update((int)startTime);
                return;
        }

        if (Looping)
        {
            State = ThornState.Looping;
            Update((int)(startTime - loopTime));
        }
        else
        {
            State = ThornState.Playing;
            Update((int)startTime);
        }
    }

    public void Stop()
    {
        CurrentTime = 0;
        ResetPending();
        if (State == ThornState.Looping)
        {
            loopTime = 0;
        }
        StopEvents();
        State = ThornState.Stopped;
    }

    public bool Pause()
    {
        if (State is >= ThornState.Playing and <= ThornState.Looping)
        {
            State = ThornState.Paused;
            return true;
        }
        return false;
    }

    public void Resume(uint resumeTime) => Start(resumeTime);

    public void Update(int deltaTime)
    {
        int time = unchecked((int)(CurrentTime + (uint)deltaTime));

        if (deltaTime < 0)
        {
            if (time < 0)
            {
                time = 0;
            }
            StopEvents();
            CurrentTime = 0;
            ResetPending();
        }

        updateTime = (uint)time;

        if ((uint)time >= CurrentTime && State is >= ThornState.Paused and <= ThornState.Looping)
        {
            StartEvents(CurrentTime, (uint)time);

            while (endTimes.Count > 0 && endTimes[0] < (float)time)
            {
                UpdateEvents(unchecked((uint)CNumbers.LegacyFtol(endTimes[0])));
                endTimes.RemoveAt(0);
            }

            UpdateEvents((uint)time);

            if (CurrentTime > 0)
            {
                UpdateEntities(CurrentTime);
            }

            if ((uint)time > Duration)
            {
                if (Looping)
                {
                    Stop();
                    loopTime = CurrentTime;
                    Start(loopTime);
                    return;
                }
                StopEvents();
                State = ThornState.Complete;
            }
        }
    }

    public void SetPosition(Vector position)
    {
        Transform oldInverse = sceneInverse;
        scene.Transform.Translation = position;
        sceneInverse = scene.Transform.Inverse();

        foreach (ScriptEntity entity in entities)
        {
            if (entity.GeoControl != null)
            {
                Vector entityPosition = default;
                entity.GeoControl.GetPosition(ref entityPosition);
                entityPosition = oldInverse * entityPosition;
                entity.SetPosition(entityPosition);
            }
        }
    }

    public void SetOrientation(Matrix3 orientation)
    {
        Transform oldInverse = sceneInverse;
        scene.Transform.Orientation = orientation;
        sceneInverse = scene.Transform.Inverse();

        foreach (ScriptEntity entity in entities)
        {
            if (entity.GeoControl != null)
            {
                Vector entityPosition = default;
                Matrix3 entityOrientation = Matrix3.Identity;
                entity.GeoControl.GetPosition(ref entityPosition);
                entity.GeoControl.GetOrientation(ref entityOrientation);

                entityPosition = oldInverse * entityPosition;
                entity.SetPosition(entityPosition);
                entity.SetOrientation(oldInverse.Orientation * entityOrientation);
            }
        }
    }

    public void GetPosition(ref Vector position) => position = scene.Transform.Translation;

    public void GetOrientation(ref Matrix3 orientation) => orientation = scene.Transform.Orientation;

    bool IScriptControl.StartScript(uint startTime)
    {
        Start(startTime);
        return true;
    }

    void IScriptControl.UpdateScript(int deltaTime) => Update(deltaTime);

    void IScriptControl.StopScript() => Stop();

    private ScriptEntity? FindEntity(int entityId) => (uint)entityId < (uint)entities.Count ? entities[entityId] : null;

    private void Reset()
    {
        StopEvents();
        updatedEntities.Clear();
        pendingEvents.Clear();
        events.Clear();
        entities.Clear();
        Duration = 0;
        State = ThornState.Invalid;
    }

    private bool ReadScript(ThnTable globals)
    {
        if (!ThornReader.Read(globals, this, UserEventStrings, out uint duration))
        {
            return false;
        }
        State = ThornState.Ready;
        Duration = duration;
        SortEvents(events, (a, b) => a.Time < b.Time);

        int monitor = 0;
        int monitors = 0;
        int camera = 0;
        int cameras = 0;
        for (int id = 0; id < entities.Count; id++)
        {
            switch (entities[id].Type)
            {
                case ThornEntityType.Camera:
                    camera = id;
                    cameras++;
                    break;
                case ThornEntityType.Monitor:
                    monitor = id;
                    monitors++;
                    break;
            }
        }

        if (monitors == 1 && cameras == 1 && !events.Exists(scriptEvent => scriptEvent.Type == ThornEventType.SetCamera))
        {
            ThornEvent data = new() { EntityIndex1 = monitor, EntityIndex2 = camera };
            AddEvent(ScriptEvent.Create(ThornEventType.SetCamera, data)!.Data, out _);
        }
        return true;
    }

    private void ResetPending()
    {
        pendingEvents.Clear();
        pendingEvents.AddRange(events);
    }

    private void StartEvents(uint from, uint to)
    {
        int first = 0;
        while (first < pendingEvents.Count && pendingEvents[first].Time < from)
        {
            first++;
        }
        if (first < pendingEvents.Count && pendingEvents[first].Time <= to)
        {
            int last = first;
            while (last < pendingEvents.Count && pendingEvents[last].Time <= to)
            {
                last++;
            }
            StartEvents(first, last);
            pendingEvents.RemoveRange(first, last - first);
        }
    }

    private void StartEvents(int first, int last)
    {
        HashSet<uint> updated = [];
        for (int index = first; index < last; index++)
        {
            ScriptEvent scriptEvent = pendingEvents[index];
            if (FindEntity(scriptEvent.Entity1) == null)
            {
                continue;
            }

            while (endTimes.Count > 0 && endTimes[0] < (double)scriptEvent.Time)
            {
                uint time = unchecked((uint)CNumbers.LegacyFtol(endTimes[0]));
                UpdateEvents(time);
                updated.Add(time);
                endTimes.RemoveAt(0);
            }

            if (updated.Add(scriptEvent.Time))
            {
                UpdateEvents(scriptEvent.Time);
            }

            if (scriptEvent.Type is > ThornEventType.Undefined and < ThornEventType.Last)
            {
                if (scriptEvent.Start(entities, updateTime))
                {
                    runningEvents.Add(scriptEvent);
                    if (scriptEvent.EndTime >= 0)
                    {
                        float end = scriptEvent.EndTime;
                        endTimes.RemoveAll(time => time == end);
                        endTimes.Add(end);
                        endTimes.Sort();
                    }
                }
            }
            else
            {
                Log.Warning($"Start attempted on event with unknown event type {(int)scriptEvent.Type}.");
            }

            OrderRunningEvents();
        }
    }

    private void OrderRunningEvents()
    {
        SortedDictionary<int, EventGroup> groups = [];
        foreach (ScriptEvent scriptEvent in runningEvents)
        {
            if (!groups.TryGetValue(scriptEvent.Entity1, out EventGroup? group))
            {
                group = new EventGroup();
                groups.Add(scriptEvent.Entity1, group);
            }
            group.Events.Add(scriptEvent);
        }

        runningEvents.Clear();
        foreach (EventGroup group in groups.Values)
        {
            AddGroup(groups, group, runningEvents);
        }
    }

    private static void AddGroup(SortedDictionary<int, EventGroup> groups, EventGroup group, List<ScriptEvent> list)
    {
        if (group.Visited)
        {
            return;
        }
        group.Visited = true;

        SortEvents(group.Events, (a, b) => a.Type < b.Type);
        foreach (ScriptEvent scriptEvent in group.Events)
        {
            if (scriptEvent.Entity2 != ThornEntity.InvalidIndex && groups.TryGetValue(scriptEvent.Entity2, out EventGroup? other))
            {
                AddGroup(groups, other, list);
            }
            list.Add(scriptEvent);
        }
    }

    private void UpdateEntities(uint time)
    {
        foreach (ScriptEntity entity in updatedEntities)
        {
            switch (entity.Type)
            {
                case ThornEntityType.Compound:
                case ThornEntityType.Deformable:
                    (entity as CompoundEntity)?.CompoundControl?.Update(time - CurrentTime);
                    break;
                case ThornEntityType.SubScene:
                    (entity as SceneEntity)?.ScriptControl?.UpdateScript((int)(time - CurrentTime));
                    break;
                case ThornEntityType.PSys:
                    (entity as PSysEntity)?.PSysControl?.UpdatePSys(time - CurrentTime);
                    break;
            }
        }
        CurrentTime = time;
    }

    private void UpdateEvents(uint time)
    {
        UpdateEntities(time);

        int index = 0;
        while (index < runningEvents.Count)
        {
            ScriptEvent scriptEvent = runningEvents[index];
            if (!scriptEvent.Update(time, entities))
            {
                scriptEvent.Stop(entities);
                runningEvents.RemoveAt(index);
            }
            else
            {
                index++;
            }
        }
    }

    private void StopEvents()
    {
        endTimes.Clear();
        while (runningEvents.Count > 0)
        {
            runningEvents[0].Stop(entities);
            runningEvents.RemoveAt(0);
        }
    }

    private static void SortEvents(List<ScriptEvent> list, Func<ScriptEvent, ScriptEvent, bool> less)
    {
        if (list.Count == 0)
        {
            return;
        }

        int first = 0;
        int last = list.Count;
        if (SortMax < last - first)
        {
            QuickSort(list, first, last, less);
        }

        for (int next = first + 1; next != last; next++)
        {
            ScriptEvent value = list[next];
            int hole = next;
            while (hole != first && less(value, list[hole - 1]))
            {
                list[hole] = list[hole - 1];
                hole--;
            }
            list[hole] = value;
        }
    }

    private static void QuickSort(List<ScriptEvent> list, int first, int last, Func<ScriptEvent, ScriptEvent, bool> less)
    {
        while (SortMax < last - first)
        {
            int middle = Partition(list, first, last, Median(list[first], list[first + (last - first) / 2], list[last - 1], less), less);
            if (last - middle <= middle - first)
            {
                QuickSort(list, middle, last, less);
                last = middle;
            }
            else
            {
                QuickSort(list, first, middle, less);
                first = middle;
            }
        }
    }

    private static ScriptEvent Median(ScriptEvent x, ScriptEvent y, ScriptEvent z, Func<ScriptEvent, ScriptEvent, bool> less)
    {
        if (less(x, y))
        {
            return less(y, z) ? y : less(x, z) ? z : x;
        }
        return less(x, z) ? x : less(y, z) ? z : y;
    }

    private static int Partition(List<ScriptEvent> list, int first, int last, ScriptEvent pivot, Func<ScriptEvent, ScriptEvent, bool> less)
    {
        for (; ; first++)
        {
            while (less(list[first], pivot))
            {
                first++;
            }
            do
            {
                last--;
            }
            while (less(pivot, list[last]));

            if (last <= first)
            {
                return first;
            }
            (list[first], list[last]) = (list[last], list[first]);
        }
    }

    private sealed class EventGroup
    {
        public List<ScriptEvent> Events { get; } = [];

        public bool Visited { get; set; }
    }
}
