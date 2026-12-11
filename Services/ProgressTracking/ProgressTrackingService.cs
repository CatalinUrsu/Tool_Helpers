using R3;
using System;
using System.Linq;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;

namespace Helpers.Services
{
public class ProgressTrackingService : IProgressTrackingService
{
#region Fields

    public ReadOnlyReactiveProperty<float> Progress => _progress;
    public ReadOnlyReactiveProperty<string> ProgressTip => _progressTip;

    float _loadsProgress;
    float _unloadsProgress;
    readonly List<SceneLoadProgress> _loadingTasks = new();
    readonly List<UniTask> _unloadingTasks = new();
    readonly CompositeDisposable _loadDisposable = new();
    readonly CompositeDisposable _unloadDisposable = new();

    readonly ReactiveProperty<float> _progress = new(0f);
    readonly ReactiveProperty<string> _progressTip = new(string.Empty);

    readonly TimeSpan _delayTimeSpan = TimeSpan.FromSeconds(.25f);

#endregion

#region Public methods

    public ProgressTrackingService() => ResetProgress();

    public void ResetProgress()
    {
        _loadingTasks.Clear();
        _unloadingTasks.Clear();

        _loadDisposable.Clear();
        _unloadDisposable.Clear();

        _loadsProgress = 0f;
        _unloadsProgress = 0f;

        _progress.Value = 0f;
        _progressTip.Value = string.Empty;
    }

    public void RegisterLoadingProgress(params SceneLoadProgress[] sceneLoadProgress)
    {
        _loadingTasks.AddRange(sceneLoadProgress);

        UpdateLoadingProgress();
        TryCreateLoadDisposable();
    }

    public void RegisterUnloadProcesses(params UniTask[] unloadingTasks)
    {
        // Check if the provided unloading tasks are null or empty
        if (unloadingTasks == null || unloadingTasks.Length == 0)
        {
            Debug.LogWarning("No unloading tasks provided.");
            return;
        }

        // Add each unloading task to the internal list
        foreach (var unloadTask in unloadingTasks)
            _unloadingTasks.Add(unloadTask);

        TryCreateUnloadDisposable();
    }

    public void UpdateLoadingTip(string progressTip) => _progressTip.Value = progressTip;

#endregion

#region Private methods

    void TryCreateLoadDisposable()
    {
        if (_loadDisposable.Count == 0)
        {
            // Start observing progress updates at regular intervals until all loads are finished
            Observable.Interval(_delayTimeSpan)
                      .TakeUntil(_ => CheckLoadsFinished())
                      .Subscribe(_ => UpdateProgress())
                      .AddTo(_loadDisposable);
        }
    }

    void TryCreateUnloadDisposable()
    {
        if (_unloadDisposable.Count == 0)
        {
            // Start observing progress updates at regular intervals until all unloads are finished
            Observable.Interval(_delayTimeSpan)
                      .TakeUntil(_ => CheckUnloadsFinished())
                      .Subscribe(_ => UpdateProgress())
                      .AddTo(_unloadDisposable);
        }
    }

    void UpdateProgress()
    {
        UpdateLoadingProgress();
        UpdateUnloadingProgress();
        _progress.Value = (_loadsProgress + _unloadsProgress) / 2;
    }

    void UpdateLoadingProgress()
    {
        if (_loadingTasks.Count > 0)
            _loadsProgress = _loadingTasks.Average(progress => progress.GetAvgProgress());
        else
            _loadsProgress = 0;
    }

    void UpdateUnloadingProgress()
    {
        if (_unloadingTasks.Count > 0)
            _unloadsProgress = _unloadingTasks.Select(task => task.GetAwaiter().IsCompleted ? 1 : 0).Average(progress => (float)progress);
        else
            _unloadsProgress = 1;
    }

    public bool CheckLoadsFinished() => Mathf.Approximately(_loadsProgress, 1);

    public bool CheckUnloadsFinished() => _unloadingTasks.Count <= 0 || Mathf.Approximately(_unloadsProgress, 1);

#endregion
}
}
