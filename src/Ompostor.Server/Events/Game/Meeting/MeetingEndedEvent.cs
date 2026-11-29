using Ompostor.Api.Events.Meeting;
using Ompostor.Api.Games;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Server.Events.Meeting
{
    public class MeetingEndedEvent : IMeetingEndedEvent
    {
        public MeetingEndedEvent(IGame game, IInnerMeetingHud meetingHud)
        {
            Game = game;
            MeetingHud = meetingHud;
        }

        public IGame Game { get; }

        public IInnerMeetingHud MeetingHud { get; }
    }
}
