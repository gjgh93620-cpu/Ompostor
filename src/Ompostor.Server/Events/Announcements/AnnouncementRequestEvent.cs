using Ompostor.Api.Events.Announcements;
using Ompostor.Api.Innersloth;

namespace Ompostor.Server.Events.Announcements
{
    public class AnnouncementRequestEvent : IAnnouncementRequestEvent
    {
        public AnnouncementRequestEvent(int id, Language language)
        {
            Id = id;
            Language = language;
        }

        public int Id { get; }

        public Language Language { get; }

        public IAnnouncementRequestEvent.IResponse Response { get; set; } = new AnnouncementResponse();

        public class AnnouncementResponse : IAnnouncementRequestEvent.IResponse
        {
            public FreeWeekendState FreeWeekendState { get; set; } = FreeWeekendState.NotFree;

            public bool UseCached { get; set; } = false;

            public Announcement? Announcement { get; set; } = null;
        }
    }
}
