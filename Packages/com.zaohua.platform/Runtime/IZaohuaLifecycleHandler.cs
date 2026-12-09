using System.Threading.Tasks;

namespace Zaohua.Platform
{
    public interface IZaohuaLifecycleHandler
    {
        Task PauseAsync();
        Task ResumeAsync();
        bool IsPaused { get; }
    }
}
