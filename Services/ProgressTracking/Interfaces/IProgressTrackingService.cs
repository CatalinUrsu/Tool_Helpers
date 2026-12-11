using R3;
using Cysharp.Threading.Tasks;

namespace Helpers.Services
{
public interface IProgressTrackingService
{
    ReadOnlyReactiveProperty<float> Progress { get; }
    ReadOnlyReactiveProperty<string> ProgressTip { get; }

    /// <summary>
    /// Reset Loading and Unloading processes. <br/>
    /// <b>IMPORTANT:</b> Call before show LoadingScreen or whenever need to reset progress (f.e. after hide LoadingScreen).
    /// </summary>
    void ResetProgress();

    /// <summary>
    /// Resister <b>SceneLoadProgress</b> to update total loading progress.
    /// </summary>
    void RegisterLoadingProgress(params SceneLoadProgress[] sceneLoadProgress);

    /// <summary>
    /// Register unload tasks and start track till all tasks are complete<br/>
    /// To check if unloads are finished, use <b><see cref="UnloadsFinished"/></b> field.
    /// </summary>
    void RegisterUnloadProcesses(params UniTask[] unloadingTasks);

    /// <summary>
    /// Update the tip on loading screen. (f.e. "Loading level 1", "Loading assets", etc.)
    /// </summary>
    void UpdateLoadingTip(string progressTip);

    /// <summary>
    /// Check if all loading processes are finished. <br/>
    /// </summary>
    bool CheckLoadsFinished();

    /// <summary>
    /// Check if all unloading processes are finished. <br/>
    /// </summary>
    bool CheckUnloadsFinished();
}
}
