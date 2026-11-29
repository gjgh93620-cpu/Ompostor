using System.Threading.Tasks;

namespace Ompostor.Api.Events
{
    public interface IManualEventListener : IEventListener
    {
        EventPriority Priority { get; set; }

        public bool CanExecute<T>();

        public ValueTask Execute(IEvent @event);
    }
}
