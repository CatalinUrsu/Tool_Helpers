using Cysharp.Threading.Tasks;

namespace Helpers.Services
{
public interface ISplashScreen
{
    /// <summary>Call once after the splash scene is loaded and injected.</summary>
    public void Init();
    public UniTask Show(bool skipAnimation = false);
    public UniTask Hide();
}
}
