using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Api.Events.Meeting
{
    public interface IMeetingEvent : IGameEvent
    {
        IInnerMeetingHud MeetingHud { get; }
    }
}
