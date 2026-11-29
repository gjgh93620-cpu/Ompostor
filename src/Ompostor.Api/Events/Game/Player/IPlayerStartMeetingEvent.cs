using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Api.Events.Player
{
    public interface IPlayerStartMeetingEvent : IPlayerEvent
    {
        /// <summary>
        ///     Gets the player who's body got reported. Is null when the meeting started by Emergency call button.
        /// </summary>
        IInnerPlayerControl? Body { get; }
    }
}
