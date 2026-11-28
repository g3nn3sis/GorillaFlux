using System;
using System.Threading.Tasks;
using BepInEx.Configuration;
using GorillaFlux.Core;
using UnityEngine;
using UnityThreadPriority = UnityEngine.ThreadPriority;

namespace GorillaFlux.Features.Loading;

internal sealed class LoadSchedulingFeature : Feature
{
    private const int Capacity = 128;
    private const float SafetyTimeoutSeconds = 120f;
    private static LoadSchedulingFeature? _active;

    private readonly ConfigEntry<UnityThreadPriority> _asyncPriority;
    private readonly ConfigEntry<UnityThreadPriority> _mapPriority;
    private readonly ConfigEntry<int> _scenePriority;
    private readonly ConfigEntry<int> _addressableScenePriority;
    private readonly ConfigEntry<bool> _reduceOnLowHardware;
    private readonly AsyncOperation?[] _operations = new AsyncOperation?[Capacity];
    private readonly bool[] _operationIsScene = new bool[Capacity];
    private readonly Task?[] _tasks = new Task?[Capacity];
    private int _operationCount;
    private int _taskCount;
    private int _pendingRequests;
    private int _pendingSceneRequests;
    private int _trackedLoads;
    private int _untrackedLoads;
    private float _startedAt;
    private UnityThreadPriority _originalPriority;
    private UnityThreadPriority _currentPriority;
    private bool _windowOpen;

    internal LoadSchedulingFeature(FeatureContext context) : base(context)
    {
        _asyncPriority = Config.Bind("Loading", "AsyncLoadingThreadPriority", UnityThreadPriority.BelowNormal, "Priority during tracked async loads. High may finish loading screens sooner but can increase frame times.");
        _mapPriority = Config.Bind("Loading", "MapLoadingThreadPriority", UnityThreadPriority.Normal, "Unity loading thread priority while a map scene is loading. Normal allows more scene integration per frame than BelowNormal.");
        _scenePriority = Config.Bind("Loading", "SceneLoadPriority", 100, "Minimum queue priority for Unity scene loads. Existing higher game priorities are preserved.");
        _addressableScenePriority = Config.Bind("Loading", "AddressableScenePriority", 100, "Minimum queue priority for Addressables scene loads. Existing higher game priorities are preserved.");
        _reduceOnLowHardware = Config.Bind("Loading", "ReduceLoadingBudgetOnLowHardware", true, "Cap map loading thread priority at BelowNormal on Low and Minimum hardware to reduce asset-integration frame spikes.");
    }

    internal override string Name => "Load scheduling";
    internal static LoadSchedulingFeature? Active => _active;

    private UnityThreadPriority MapPriority =>
        _reduceOnLowHardware.Value && State.LowHardwareActive && _mapPriority.Value is UnityThreadPriority.Normal or UnityThreadPriority.High
            ? UnityThreadPriority.BelowNormal
            : _mapPriority.Value;

    internal override void OnEnable()
    {
        _active = this;
        Patches.Apply(typeof(UnityAsyncLoadPatch));
        Patches.Apply(typeof(AddressableSceneLoadPatch));
    }

    internal void BeforeLoad(bool isScene)
    {
        if (!_windowOpen)
            OpenWindow();
        _pendingRequests++;
        if (!isScene)
            return;
        _pendingSceneRequests++;
        SetPriority(MapPriority);
    }

    internal void AfterUnityLoad(AsyncOperation? operation, bool isScene)
    {
        CompleteRequest(isScene);
        if (operation == null)
            return;
        if (isScene)
            operation.priority = Math.Max(operation.priority, _scenePriority.Value);
        if (_operationCount >= Capacity)
        {
            NoteOverflow();
            return;
        }
        _operations[_operationCount] = operation;
        _operationIsScene[_operationCount] = isScene;
        _operationCount++;
        _trackedLoads++;
    }

    internal void BeforeAddressableSceneLoad(ref int priority)
    {
        BeforeLoad(true);
        priority = Math.Max(priority, _addressableScenePriority.Value);
    }

    internal void AfterAddressableSceneLoad(Task? task)
    {
        CompleteRequest(true);
        if (task == null)
            return;
        if (_taskCount >= Capacity)
        {
            NoteOverflow();
            return;
        }
        _tasks[_taskCount++] = task;
        _trackedLoads++;
    }

    internal override void OnUpdate()
    {
        if (!_windowOpen)
            return;
        var pending = 0;
        var scenePending = _pendingSceneRequests > 0;
        for (var i = 0; i < _operationCount;)
        {
            if (!_operations[i]!.isDone)
            {
                pending++;
                scenePending |= _operationIsScene[i];
                i++;
                continue;
            }
            _operationCount--;
            _operations[i] = _operations[_operationCount];
            _operationIsScene[i] = _operationIsScene[_operationCount];
            _operations[_operationCount] = null;
        }
        for (var i = 0; i < _taskCount;)
        {
            if (!_tasks[i]!.IsCompleted)
            {
                pending++;
                i++;
                continue;
            }
            _taskCount--;
            _tasks[i] = _tasks[_taskCount];
            _tasks[_taskCount] = null;
        }
        scenePending |= _taskCount > 0;
        SetPriority(scenePending ? MapPriority : _asyncPriority.Value);
        var elapsed = Time.realtimeSinceStartup - _startedAt;
        if ((pending == 0 && _pendingRequests == 0 && elapsed > 0.25f) || elapsed > SafetyTimeoutSeconds)
        {
            CloseWindow();
            Log.LogInfo($"Async loading finished in {elapsed:F2}s. Tracked operations: {_trackedLoads}; capacity overflow: {_untrackedLoads}.");
        }
    }

    internal override void OnDisable()
    {
        _active = null;
        if (_windowOpen)
            CloseWindow();
    }

    private void CompleteRequest(bool isScene)
    {
        if (_pendingRequests > 0)
            _pendingRequests--;
        if (isScene && _pendingSceneRequests > 0)
            _pendingSceneRequests--;
    }

    private void NoteOverflow()
    {
        if (++_untrackedLoads == 1)
            Log.LogWarning("Async load tracking capacity reached; background priority will be restored by the safety timeout.");
    }

    private void OpenWindow()
    {
        _windowOpen = true;
        State.Loading = true;
        _startedAt = Time.realtimeSinceStartup;
        _trackedLoads = 0;
        _untrackedLoads = 0;
        _originalPriority = Application.backgroundLoadingPriority;
        _currentPriority = _originalPriority;
        SetPriority(_asyncPriority.Value);
        Log.LogInfo($"Unity async loading thread set to {_asyncPriority.Value} for tracked loads.");
    }

    private void CloseWindow()
    {
        Application.backgroundLoadingPriority = _originalPriority;
        _windowOpen = false;
        State.Loading = false;
        _pendingRequests = 0;
        _pendingSceneRequests = 0;
        Array.Clear(_operations, 0, _operationCount);
        Array.Clear(_operationIsScene, 0, _operationCount);
        Array.Clear(_tasks, 0, _taskCount);
        _operationCount = 0;
        _taskCount = 0;
    }

    private void SetPriority(UnityThreadPriority priority)
    {
        if (_currentPriority == priority)
            return;
        Application.backgroundLoadingPriority = priority;
        _currentPriority = priority;
    }
}
