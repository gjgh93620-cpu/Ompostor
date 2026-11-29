using System.Threading.Tasks;
using Ompostor.Api.Events;

namespace Ompostor.Api.Plugins
{
    public interface IPlugin : IEventListener
    {
        ValueTask EnableAsync();

        ValueTask DisableAsync();

        ValueTask ReloadAsync();
    }
}
