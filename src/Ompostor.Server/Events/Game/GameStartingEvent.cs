using Ompostor.Api.Events;
using Ompostor.Api.Games;

namespace Ompostor.Server.Events
{
    public class GameStartingEvent : IGameStartingEvent
    {
        public GameStartingEvent(IGame game)
        {
            Game = game;
        }

        public IGame Game { get; }
    }
}
