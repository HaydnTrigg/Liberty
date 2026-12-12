using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public sealed class ThornPlayer : IGeoTransformControl, IScriptControl
{
    private const int SortMax = 16;

    private readonly ThornScene _scene = new();
    private readonly List<ScriptEntity> _entities = [];

    private readonly List<ScriptEvent> _events = [];

    private readonly List<ScriptEvent> _pendingEvents = [];

    private readonly List<ScriptEvent> _runningEvents = [];

    private readonly List<float> _endTimes = [];

    private readonly List<ScriptEntity> _updatedEntities = [];

    private Transform _sceneInverse = Transform.Identity;

    private uint _updateTime;

    private uint _loopTime;

    public uint Duration { get; set; }

    public uint CurrentTime { get; private set; }

    public bool Looping { get; set; }

    public ThornState State { get; private set; } = ThornState.Invalid;

    public int EntityCount => _entities.Count;

    public int EventCount => _events.Count;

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

    public Liberty.Files.FileSystems.GeneralResult LoadScript(string? name)
    {
        Liberty.Files.FileSystems.FileSystem? file = null;
        if (name != null)
        {
            Liberty.Files.FileSystems.GeneralResult result = Liberty.Files.FileSystems.FileSystemFactory.Create(
                new Liberty.Files.FileSystems.OpenDescription(name), out file);
            if (result < Liberty.Files.FileSystems.GeneralResult.Ok)
            {
                return result;
            }
        }
        try
        {
            return ReadScriptFile(file) || file == null ? Liberty.Files.FileSystems.GeneralResult.Ok : Liberty.Files.FileSystems.GeneralResult.Generic;
        }
        finally
        {
            file?.Release();
        }
    }

    public int GetEntityId(int index) => (uint)index < (uint)_entities.Count ? index : ThornEntity.InvalidIndex;

    public ThornEntity? GetEntityData(int entityId) => FindEntity(entityId)?.Data;

    public ThornEntity? GetEntityDataByIndex(int index) => (uint)index < (uint)_entities.Count ? _entities[index].Data : null;

    public void SetEntityData(int entityId, ThornEntity entity)
    {
        if (FindEntity(entityId) is not ScriptEntity scriptEntity)
        {
            return;
        }
        scriptEntity.SetData(entity);
    }

    public void Bind(int entityId, object component)
    {
        FindEntity(entityId)?.Bind(component);
    }

    public void Release(int entityId)
    {
        if (FindEntity(entityId) is not ScriptEntity entity)
        {
            return;
        }
        entity.Release();
    }

    public bool GetEntityUserString(int entityId, string? name, out string? text)
    {
        text = null;
        return name != null && FindEntity(entityId) is ScriptEntity entity && entity.UserStrings.TryGetValue(name, out text);
    }

    public void SetEntityUserString(int entityId, string? name, string? text)
    {
        if (FindEntity(entityId) is not ScriptEntity entity || name == null || text == null)
        {
            return;
        }
        entity.UserStrings[name] = text;
    }

    public void AddEntity(ThornEntity entity, out int entityId)
    {
        entityId = ThornEntity.InvalidIndex;

        ScriptEntity scriptEntity;
        switch (entity.EntityType)
        {
            case ThornEntityType.Compound:
            case ThornEntityType.Deformable:
                scriptEntity = new CompoundEntity(entity);
                _updatedEntities.Add(scriptEntity);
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
                _scene.FrontAxis = sceneEntity.SceneData.Properties.FrontAxis;
                _scene.UpAxis = sceneEntity.SceneData.Properties.UpAxis;
                scriptEntity = sceneEntity;
                break;
            case ThornEntityType.SubScene:
                scriptEntity = new SceneEntity(entity);
                _updatedEntities.Add(scriptEntity);
                break;
            case ThornEntityType.ParticleSystem:
                scriptEntity = new ParticleSystemEntity(entity);
                _updatedEntities.Add(scriptEntity);
                break;
            default:
                return;
        }

        scriptEntity.Scene = _scene;
        entityId = _entities.Count;
        _entities.Add(scriptEntity);

        if (State == ThornState.Invalid)
        {
            State = ThornState.Ready;
        }
    }

    public ThornEvent? GetEventData(int eventId)
    {
        foreach (ScriptEvent scriptEvent in _events)
        {
            if (scriptEvent.Id == eventId)
            {
                return scriptEvent.Data;
            }
        }
        return null;
    }

    public ThornEvent? GetEventDataByIndex(int index) => (uint)index < (uint)_events.Count ? _events[index].Data : null;

    public void AddEvent(ThornEvent eventData)
    {
        if (eventData.EntityIndex < 0 || FindEntity(eventData.EntityIndex) == null)
        {
            return;
        }
        if (eventData.TargetEntityIndex >= 0)
        {
            if (FindEntity(eventData.TargetEntityIndex) == null)
            {
                return;
            }
        }
        else if (eventData.EventType is ThornEventType.SetCamera or ThornEventType.StartPathAnimation or ThornEventType.AttachEntity or
            ThornEventType.ConnectHardpoints or ThornEventType.StartIK)
        {
            return;
        }

        ScriptEvent? scriptEvent = ScriptEvent.Create(eventData.EventType, eventData);
        if (scriptEvent != null)
        {
            scriptEvent.Scene = _scene;
            int where = 0;
            while (where < _events.Count && !(_events[where].Time > scriptEvent.Time))
            {
                where++;
            }
            _events.Insert(where, scriptEvent);
        }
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
        }

        if (Looping)
        {
            State = ThornState.Looping;
            Update((int)(startTime - _loopTime));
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
            _loopTime = 0;
        }
        StopEvents();
        State = ThornState.Stopped;
    }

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

        _updateTime = (uint)time;

        if ((uint)time >= CurrentTime && State is >= ThornState.Playing and <= ThornState.Looping)
        {
            StartEvents(CurrentTime, (uint)time);
            while (_endTimes.Count > 0 && _endTimes[0] < (float)time)
            {
                UpdateEvents(unchecked((uint)Numbers.TruncateToInt(_endTimes[0])));
                _endTimes.RemoveAt(0);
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
                    _loopTime = CurrentTime;
                    Start(_loopTime);
                    return;
                }
                StopEvents();
                State = ThornState.Complete;
            }
        }
    }

    public void SetPosition(Vector position)
    {
        Transform oldInverse = _sceneInverse;
        _scene.Transform.Translation = position;
        _sceneInverse = _scene.Transform.Inverse();

        foreach (ScriptEntity entity in _entities)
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
        Transform oldInverse = _sceneInverse;
        _scene.Transform.Orientation = orientation;
        _sceneInverse = _scene.Transform.Inverse();

        foreach (ScriptEntity entity in _entities)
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

    public void GetPosition(ref Vector position) => position = _scene.Transform.Translation;

    public void GetOrientation(ref Matrix3 orientation) => orientation = _scene.Transform.Orientation;

    bool IScriptControl.StartScript(uint startTime)
    {
        Start(startTime);
        return true;
    }

    void IScriptControl.UpdateScript(int deltaTime) => Update(deltaTime);

    void IScriptControl.StopScript() => Stop();

    private ScriptEntity? FindEntity(int entityId) => (uint)entityId < (uint)_entities.Count ? _entities[entityId] : null;

    private void Reset()
    {
        StopEvents();
        _updatedEntities.Clear();
        _pendingEvents.Clear();
        _events.Clear();
        _entities.Clear();
        Duration = 0;
        State = ThornState.Invalid;
    }

    private bool ReadScript(ThnTable globals)
    {
        if (!ThornReader.Read(globals, this, out uint duration))
        {
            return false;
        }
        State = ThornState.Ready;
        Duration = duration;
        SortEvents(_events, (left, right) => left.Time < right.Time);
        int monitor = 0;
        int monitors = 0;
        int camera = 0;
        int cameras = 0;
        for (int id = 0; id < _entities.Count; id++)
        {
            switch (_entities[id].Type)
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

        if (monitors == 1 && cameras == 1 && !_events.Exists(scriptEvent => scriptEvent.Type == ThornEventType.SetCamera))
        {
            ThornEvent setCameraEvent = new() { EntityIndex = monitor, TargetEntityIndex = camera };
            AddEvent(ScriptEvent.Create(ThornEventType.SetCamera, setCameraEvent)!.Data);
        }
        return true;
    }

    private void ResetPending()
    {
        _pendingEvents.Clear();
        _pendingEvents.AddRange(_events);
    }

    private void StartEvents(uint startTime, uint endTime)
    {
        int first = 0;
        while (first < _pendingEvents.Count && _pendingEvents[first].Time < startTime)
        {
            first++;
        }
        if (first < _pendingEvents.Count && _pendingEvents[first].Time <= endTime)
        {
            int last = first;
            while (last < _pendingEvents.Count && _pendingEvents[last].Time <= endTime)
            {
                last++;
            }
            StartEvents(first, last);
            _pendingEvents.RemoveRange(first, last - first);
        }
    }

    private void StartEvents(int first, int last)
    {
        HashSet<uint> updated = [];
        for (int index = first; index < last; index++)
        {
            ScriptEvent scriptEvent = _pendingEvents[index];
            if (FindEntity(scriptEvent.EntityIndex) == null)
            {
                continue;
            }

            while (_endTimes.Count > 0 && _endTimes[0] < (double)scriptEvent.Time)
            {
                uint time = unchecked((uint)Numbers.TruncateToInt(_endTimes[0]));
                UpdateEvents(time);
                updated.Add(time);
                _endTimes.RemoveAt(0);
            }

            if (updated.Add(scriptEvent.Time))
            {
                UpdateEvents(scriptEvent.Time);
            }

            if (scriptEvent.Type is > ThornEventType.Undefined and < ThornEventType.Last)
            {
                if (scriptEvent.Start(_entities, _updateTime))
                {
                    _runningEvents.Add(scriptEvent);
                    if (scriptEvent.EndTime >= 0)
                    {
                        float end = scriptEvent.EndTime;
                        _endTimes.RemoveAll(time => time == end);
                        _endTimes.Add(end);
                        _endTimes.Sort();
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
        foreach (ScriptEvent scriptEvent in _runningEvents)
        {
            if (!groups.TryGetValue(scriptEvent.EntityIndex, out EventGroup? group))
            {
                group = new EventGroup();
                groups.Add(scriptEvent.EntityIndex, group);
            }
            group.Events.Add(scriptEvent);
        }

        _runningEvents.Clear();
        foreach (EventGroup group in groups.Values)
        {
            AddGroup(groups, group, _runningEvents);
        }
    }

    private static void AddGroup(SortedDictionary<int, EventGroup> groups, EventGroup group, List<ScriptEvent> list)
    {
        if (group.Visited)
        {
            return;
        }
        group.Visited = true;

        SortEvents(group.Events, (left, right) => left.Type < right.Type);
        foreach (ScriptEvent scriptEvent in group.Events)
        {
            if (scriptEvent.TargetEntityIndex != ThornEntity.InvalidIndex && groups.TryGetValue(scriptEvent.TargetEntityIndex, out EventGroup? targetGroup))
            {
                AddGroup(groups, targetGroup, list);
            }
            list.Add(scriptEvent);
        }
    }

    private void UpdateEntities(uint time)
    {
        foreach (ScriptEntity entity in _updatedEntities)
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
                case ThornEntityType.ParticleSystem:
                    (entity as ParticleSystemEntity)?.ParticleSystemControl?.UpdateParticleSystem(time - CurrentTime);
                    break;
            }
        }
        CurrentTime = time;
    }

    private void UpdateEvents(uint time)
    {
        UpdateEntities(time);

        int index = 0;
        while (index < _runningEvents.Count)
        {
            ScriptEvent scriptEvent = _runningEvents[index];
            if (!scriptEvent.Update(time, _entities))
            {
                scriptEvent.Stop(_entities);
                _runningEvents.RemoveAt(index);
            }
            else
            {
                index++;
            }
        }
    }

    private void StopEvents()
    {
        _endTimes.Clear();
        while (_runningEvents.Count > 0)
        {
            _runningEvents[0].Stop(_entities);
            _runningEvents.RemoveAt(0);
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

    private static ScriptEvent Median(ScriptEvent first, ScriptEvent middle, ScriptEvent last, Func<ScriptEvent, ScriptEvent, bool> less)
    {
        if (less(first, middle))
        {
            return less(middle, last) ? middle : less(first, last) ? last : first;
        }
        return less(first, last) ? first : less(middle, last) ? last : middle;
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
