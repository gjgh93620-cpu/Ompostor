using Ompostor.Api.Games;

namespace Ompostor.Tools.ServerReplay.Mocks
{
    public class MockGameCodeFactory : IGameCodeFactory
    {
        public GameCode Result { get; set; }

        public GameCode Create()
        {
            return Result;
        }

        public GameCode CreateLegacy()
        {
            return Result;
        }
    }
}
