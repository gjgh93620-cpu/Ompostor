using Ompostor.Api.Innersloth;

namespace Ompostor.Api.Events
{
    public interface IGameEndedEvent : IGameEvent
    {
        public GameOverReason GameOverReason { get; }
    }
}
