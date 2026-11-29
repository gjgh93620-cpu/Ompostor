using Ompostor.Api.Events;
using Ompostor.Api.Games;
using Ompostor.Api.Net;

namespace Ompostor.Server.Events
{
    public class GamePlayerJoinedEvent : IGamePlayerJoinedEvent
    {
        public GamePlayerJoinedEvent(IGame game, IClientPlayer player)
        {
            Game = game;
            Player = player;
        }

        public IGame Game { get; }

        public IClientPlayer Player { get; }
    }
}
