using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Api.Events.Player
{
    public interface IPlayerMurderEvent : IPlayerEvent
    {
        /// <summary>
        ///     Gets the player who got murdered.
        /// </summary>
        IInnerPlayerControl Victim { get; }
    }
}
