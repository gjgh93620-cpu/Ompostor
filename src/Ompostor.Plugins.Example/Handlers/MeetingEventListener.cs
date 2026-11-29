using System;
using Ompostor.Api.Events;
using Ompostor.Api.Events.Meeting;

namespace Ompostor.Plugins.Example.Handlers
{
    public class MeetingEventListener : IEventListener
    {
        [EventListener]
        public void OnMeetingStarted(IMeetingStartedEvent e)
        {
            Console.WriteLine("Meeting > started");
        }

        [EventListener]
        public void OnMeetingEnded(IMeetingEndedEvent e)
        {
            Console.WriteLine("Meeting > ended");
        }
    }
}
