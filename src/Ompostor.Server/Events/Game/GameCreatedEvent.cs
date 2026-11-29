using Ompostor.Api.Events;
using Ompostor.Api.Games;

namespace Ompostor.Server.Events
{
    public class GameCreatedEvent : IGameCreatedEvent
    {
        public GameCreatedEvent(IGame game)
        {
            Game = game;
        }

        public IGame Game { get; }
    }
}
