using Ompostor.Api.Games;

namespace Ompostor.Server.Net
{
    public class GameCodeFactory : IGameCodeFactory
    {
        public GameCode Create()
        {
            return GameCode.Create();
        }

        public GameCode CreateLegacy()
        {
            return GameCode.CreateLegacy();
        }
    }
}
