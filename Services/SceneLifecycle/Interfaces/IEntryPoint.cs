using Cysharp.Threading.Tasks;

namespace Helpers.Services
{
public interface IEntryPoint
{
    UniTask Init(IProgressTrackingService progressTrackingService, SceneLoadProgress sceneLoadProgress);
    UniTask DeInit();
}
}
