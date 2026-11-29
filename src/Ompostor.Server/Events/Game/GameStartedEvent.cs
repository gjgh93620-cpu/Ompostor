using Ompostor.Api.Events;
using Ompostor.Api.Games;

namespace Ompostor.Server.Events
{
    public class GameStartedEvent : IGameStartedEvent
    {
        public GameStartedEvent(IGame game)
        {
            Game = game;
        }

        public IGame Game { get; }
    }
}
