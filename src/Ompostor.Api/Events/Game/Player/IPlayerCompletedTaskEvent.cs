using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Api.Events.Player
{
    public interface IPlayerCompletedTaskEvent : IPlayerEvent
    {
        ITaskInfo Task { get; }
    }
}
