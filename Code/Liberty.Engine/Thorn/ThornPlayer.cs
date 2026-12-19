using System;
using System.Collections.Generic;
using System.IO;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public sealed class ThornPlayer : ThornControl
{
    private const int SortMax = 16;

    private readonly ThornScene _scene = new();
    private readonly List<ThornEntity> _entities = [];

    private readonly List<ThornEvent> _events = [];

    private readonly List<ThornEvent> _pendingEvents = [];

    private readonly List<ThornEvent> _runningEvents = [];

    private readonly List<float> _endTimes = [];

    private readonly List<ThornEntity> _updatedEntities = [];

    private Transform _sceneInverse = Transform.Identity;

    private uint _updateTime;

    private uint _loopTime;

    public uint Duration { get; set; }

    public uint CurrentTime { get; private set; }

    public bool Looping { get; set; }

    public ThornState State { get; private set; } = ThornState.Invalid;

    public IReadOnlyList<ThornEntity> Entities => _entities;

    public IReadOnlyList<ThornEvent> Events => _events;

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
        ThnTable globals;
        try
        {
            globals = ThnScript.Load(bytes);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            Log.Once(LogSeverity.Error, $"ThornPlayer.Read {name}", $"THORN: unable to read the script {name}: {exception.Message}");
            return false;
        }
        return ReadScript(globals);
    }

    public bool LoadScript(string path)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
        return Read(bytes, path);
    }

    internal void AddEntity(ThornEntity entity)
    {
        entity.Initialize();
        if (entity.EntityType is ThornEntityType.Compound or ThornEntityType.Deformable or ThornEntityType.SubScene or ThornEntityType.ParticleSystem)
        {
            _updatedEntities.Add(entity);
        }
        else if (entity is ThornSceneEntity { EntityType: ThornEntityType.Scene } scene)
        {
            _scene.FrontAxis = scene.Properties.FrontAxis;
            _scene.UpAxis = scene.Properties.UpAxis;
        }

        entity.Scene = _scene;
        entity.Index = _entities.Count;
        _entities.Add(entity);

        if (State == ThornState.Invalid)
        {
            State = ThornState.Ready;
        }
    }

    internal void AddEvent(ThornEvent scriptEvent)
    {
        if (scriptEvent.Target == null && scriptEvent.EventType is ThornEventType.SetCamera or ThornEventType.StartPathAnimation or
            ThornEventType.AttachEntity or ThornEventType.ConnectHardpoints or ThornEventType.StartIK)
        {
            return;
        }

        scriptEvent.Scene = _scene;
        scriptEvent.EndTime = unchecked((int)(scriptEvent.EventTime + (uint)scriptEvent.Duration));
        int where = 0;
        while (where < _events.Count && !(_events[where].EventTime > scriptEvent.EventTime))
        {
            where++;
        }
        _events.Insert(where, scriptEvent);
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

    public override void SetPosition(Vector position)
    {
        Transform oldInverse = _sceneInverse;
        _scene.Transform.Translation = position;
        _sceneInverse = _scene.Transform.Inverse();

        foreach (ThornEntity entity in _entities)
        {
            if (entity.Control != null)
            {
                entity.SetPosition(oldInverse * entity.Control.GetPosition(default));
            }
        }
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        Transform oldInverse = _sceneInverse;
        _scene.Transform.Orientation = orientation;
        _sceneInverse = _scene.Transform.Inverse();

        foreach (ThornEntity entity in _entities)
        {
            if (entity.Control != null)
            {
                Vector entityPosition = entity.Control.GetPosition(default);
                Matrix3 entityOrientation = entity.Control.GetOrientation(Matrix3.Identity);
                entity.SetPosition(oldInverse * entityPosition);
                entity.SetOrientation(oldInverse.Orientation * entityOrientation);
            }
        }
    }

    public override Vector GetPosition(Vector position) => _scene.Transform.Translation;

    public override Matrix3 GetOrientation(Matrix3 orientation) => _scene.Transform.Orientation;

    public override bool StartScript(uint startTime)
    {
        Start(startTime);
        return true;
    }

    public override void UpdateScript(int deltaTime) => Update(deltaTime);

    public override void StopScript() => Stop();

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
        SortEvents(_events, (left, right) => left.EventTime < right.EventTime);
        List<ThornEntity> monitors = _entities.FindAll(entity => entity.EntityType == ThornEntityType.Monitor);
        List<ThornEntity> cameras = _entities.FindAll(entity => entity.EntityType == ThornEntityType.Camera);
        if (monitors.Count == 1 && cameras.Count == 1 && !_events.Exists(scriptEvent => scriptEvent.EventType == ThornEventType.SetCamera))
        {
            AddEvent(new ThornSetCameraEvent(monitors[0], cameras[0]));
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
        while (first < _pendingEvents.Count && _pendingEvents[first].EventTime < startTime)
        {
            first++;
        }
        if (first < _pendingEvents.Count && _pendingEvents[first].EventTime <= endTime)
        {
            int last = first;
            while (last < _pendingEvents.Count && _pendingEvents[last].EventTime <= endTime)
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
            ThornEvent scriptEvent = _pendingEvents[index];

            while (_endTimes.Count > 0 && _endTimes[0] < (double)scriptEvent.EventTime)
            {
                uint time = unchecked((uint)Numbers.TruncateToInt(_endTimes[0]));
                UpdateEvents(time);
                updated.Add(time);
                _endTimes.RemoveAt(0);
            }

            if (updated.Add(scriptEvent.EventTime))
            {
                UpdateEvents(scriptEvent.EventTime);
            }

            if (scriptEvent.EventType is > ThornEventType.Undefined and < ThornEventType.Last)
            {
                if (scriptEvent.Start(_updateTime))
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
                Log.Warning($"Start attempted on event with unknown event type {(int)scriptEvent.EventType}.");
            }

            OrderRunningEvents();
        }
    }

    private void OrderRunningEvents()
    {
        SortedDictionary<int, EventGroup> groups = [];
        foreach (ThornEvent scriptEvent in _runningEvents)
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

    private static void AddGroup(SortedDictionary<int, EventGroup> groups, EventGroup group, List<ThornEvent> list)
    {
        if (group.Visited)
        {
            return;
        }
        group.Visited = true;

        SortEvents(group.Events, (left, right) => left.EventType < right.EventType);
        foreach (ThornEvent scriptEvent in group.Events)
        {
            if (scriptEvent.Target != null && groups.TryGetValue(scriptEvent.Target.Index, out EventGroup? targetGroup))
            {
                AddGroup(groups, targetGroup, list);
            }
            list.Add(scriptEvent);
        }
    }

    private void UpdateEntities(uint time)
    {
        foreach (ThornEntity entity in _updatedEntities)
        {
            switch (entity.EntityType)
            {
                case ThornEntityType.Compound:
                case ThornEntityType.Deformable:
                    entity.Control?.Update(time - CurrentTime);
                    break;
                case ThornEntityType.SubScene:
                    entity.Control?.UpdateScript((int)(time - CurrentTime));
                    break;
                case ThornEntityType.ParticleSystem:
                    entity.Control?.UpdateParticleSystem(time - CurrentTime);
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
            ThornEvent scriptEvent = _runningEvents[index];
            if (!scriptEvent.Update(time))
            {
                scriptEvent.Stop();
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
            _runningEvents[0].Stop();
            _runningEvents.RemoveAt(0);
        }
    }

    private static void SortEvents(List<ThornEvent> list, Func<ThornEvent, ThornEvent, bool> less)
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
            ThornEvent value = list[next];
            int hole = next;
            while (hole != first && less(value, list[hole - 1]))
            {
                list[hole] = list[hole - 1];
                hole--;
            }
            list[hole] = value;
        }
    }

    private static void QuickSort(List<ThornEvent> list, int first, int last, Func<ThornEvent, ThornEvent, bool> less)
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

    private static ThornEvent Median(ThornEvent first, ThornEvent middle, ThornEvent last, Func<ThornEvent, ThornEvent, bool> less)
    {
        if (less(first, middle))
        {
            return less(middle, last) ? middle : less(first, last) ? last : first;
        }
        return less(first, last) ? first : less(middle, last) ? last : middle;
    }

    private static int Partition(List<ThornEvent> list, int first, int last, ThornEvent pivot, Func<ThornEvent, ThornEvent, bool> less)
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
        public List<ThornEvent> Events { get; } = [];

        public bool Visited { get; set; }
    }
}
