using Ompostor.Api.Events;
using Ompostor.Api.Games;

namespace Ompostor.Server.Events
{
    public class GameDestroyedEvent : IGameDestroyedEvent
    {
        public GameDestroyedEvent(IGame game)
        {
            Game = game;
        }

        public IGame Game { get; }
    }
}
