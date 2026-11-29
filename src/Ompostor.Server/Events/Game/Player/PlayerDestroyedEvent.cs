using Ompostor.Api.Events.Player;
using Ompostor.Api.Games;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Server.Events.Player
{
    public class PlayerDestroyedEvent : IPlayerDestroyedEvent
    {
        public PlayerDestroyedEvent(IGame game, IClientPlayer clientPlayer, IInnerPlayerControl playerControl)
        {
            Game = game;
            ClientPlayer = clientPlayer;
            PlayerControl = playerControl;
        }

        public IGame Game { get; }

        public IClientPlayer ClientPlayer { get; }

        public IInnerPlayerControl PlayerControl { get; }
    }
}
