using System;
using System.Threading.Tasks;
using BepInEx.Logging;
using UnityEngine;
using UnityThreadPriority = UnityEngine.ThreadPriority;

namespace GorillaFlux;

internal sealed class AsyncLoadTracker : IDisposable
{
    private const int Capacity = 128;
    private readonly AsyncOperation?[] _operations = new AsyncOperation?[Capacity];
    private readonly Task?[] _tasks = new Task?[Capacity];
    private readonly bool[] _sceneOperations = new bool[Capacity];
    private readonly bool[] _sceneTasks = new bool[Capacity];
    private readonly FluxSettings _settings;
    private readonly ManualLogSource _log;
    private float _startedAt;
    private int _pendingRequests;
    private int _pendingSceneRequests;
    private int _trackedLoads;
    private int _untrackedLoads;
    private int _operationCount;
    private int _taskCount;
    private UnityThreadPriority _originalPriority;
    private UnityThreadPriority _currentPriority;
    private bool _active;

    internal bool IsLoading => _active;
    private UnityThreadPriority MapPriority => _settings.ReduceLoadingBudgetOnLowHardware.Value && PluginRuntime.Current?.VisualQuality.LowHardwareActive == true && _settings.MapLoadingThreadPriority.Value is UnityThreadPriority.Normal or UnityThreadPriority.High ? UnityThreadPriority.BelowNormal : _settings.MapLoadingThreadPriority.Value;

    internal AsyncLoadTracker(FluxSettings settings, ManualLogSource log)
    {
        _settings = settings;
        _log = log;
    }

    internal void BeforeUnityLoad(bool isScene)
    {
        if (!_active)
            StartWindow();
        _pendingRequests++;
        if (isScene)
        {
            _pendingSceneRequests++;
            SetPriority(MapPriority);
        }
    }

    internal void AfterUnityLoad(AsyncOperation? operation, bool isScene)
    {
        if (_pendingRequests > 0)
            _pendingRequests--;
        if (isScene && _pendingSceneRequests > 0)
            _pendingSceneRequests--;
        if (operation == null)
            return;
        if (isScene)
            operation.priority = Math.Max(operation.priority, _settings.SceneLoadPriority.Value);
        if (_operationCount < Capacity)
        {
            _operations[_operationCount] = operation;
            _sceneOperations[_operationCount] = isScene;
            _operationCount++;
            _trackedLoads++;
            return;
        }
        _untrackedLoads++;
        if (_untrackedLoads == 1)
            _log.LogWarning("Async load tracking capacity reached; background priority will be restored by the safety timeout.");
    }

    internal void BeforeAddressableSceneLoad(ref int priority)
    {
        BeforeUnityLoad(true);
        priority = Math.Max(priority, _settings.AddressableScenePriority.Value);
    }

    internal void AfterAddressableSceneLoad(Task? task)
    {
        if (_pendingRequests > 0)
            _pendingRequests--;
        if (_pendingSceneRequests > 0)
            _pendingSceneRequests--;
        if (task == null)
            return;
        if (_taskCount < Capacity)
        {
            _tasks[_taskCount] = task;
            _sceneTasks[_taskCount] = true;
            _taskCount++;
            _trackedLoads++;
            return;
        }
        _untrackedLoads++;
        if (_untrackedLoads == 1)
            _log.LogWarning("Addressables tracking capacity reached; background priority will be restored by the safety timeout.");
    }

    internal void Update()
    {
        if (!_active)
            return;
        var active = 0;
        var sceneActive = _pendingSceneRequests > 0;
        for (var i = 0; i < _operationCount;)
        {
            var operation = _operations[i]!;
            if (!operation.isDone)
            {
                active++;
                sceneActive |= _sceneOperations[i];
                i++;
            }
            else
            {
                _operationCount--;
                _operations[i] = _operations[_operationCount];
                _sceneOperations[i] = _sceneOperations[_operationCount];
                _operations[_operationCount] = null;
                _sceneOperations[_operationCount] = false;
            }
        }
        for (var i = 0; i < _taskCount;)
        {
            var task = _tasks[i]!;
            if (!task.IsCompleted)
            {
                active++;
                sceneActive |= _sceneTasks[i];
                i++;
            }
            else
            {
                _taskCount--;
                _tasks[i] = _tasks[_taskCount];
                _sceneTasks[i] = _sceneTasks[_taskCount];
                _tasks[_taskCount] = null;
                _sceneTasks[_taskCount] = false;
            }
        }
        SetPriority(sceneActive ? MapPriority : _settings.AsyncLoadingThreadPriority.Value);
        var elapsed = Time.realtimeSinceStartup - _startedAt;
        if ((active == 0 && _pendingRequests == 0 && elapsed > 0.25f) || elapsed > 120f)
            FinishWindow(elapsed);
    }

    private void StartWindow()
    {
        _active = true;
        _startedAt = Time.realtimeSinceStartup;
        _trackedLoads = 0;
        _untrackedLoads = 0;
        _operationCount = 0;
        _taskCount = 0;
        _originalPriority = Application.backgroundLoadingPriority;
        _currentPriority = _originalPriority;
        SetPriority(_settings.AsyncLoadingThreadPriority.Value);
        _log.LogInfo($"Unity async loading thread set to {_settings.AsyncLoadingThreadPriority.Value} for tracked loads.");
    }

    private void SetPriority(UnityThreadPriority priority)
    {
        if (_currentPriority == priority)
            return;
        Application.backgroundLoadingPriority = priority;
        _currentPriority = priority;
    }

    private void FinishWindow(float elapsed)
    {
        Application.backgroundLoadingPriority = _originalPriority;
        _active = false;
        _pendingRequests = 0;
        _pendingSceneRequests = 0;
        Array.Clear(_operations, 0, _operationCount);
        Array.Clear(_tasks, 0, _taskCount);
        Array.Clear(_sceneOperations, 0, _operationCount);
        Array.Clear(_sceneTasks, 0, _taskCount);
        _operationCount = 0;
        _taskCount = 0;
        _log.LogInfo($"Async loading finished in {elapsed:F2}s. Tracked operations: {_trackedLoads}; capacity overflow: {_untrackedLoads}.");
    }

    public void Dispose()
    {
        if (_active)
            Application.backgroundLoadingPriority = _originalPriority;
        _active = false;
        _pendingRequests = 0;
        _pendingSceneRequests = 0;
        Array.Clear(_operations, 0, _operationCount);
        Array.Clear(_tasks, 0, _taskCount);
        Array.Clear(_sceneOperations, 0, _operationCount);
        Array.Clear(_sceneTasks, 0, _taskCount);
        _operationCount = 0;
        _taskCount = 0;
    }
}
