using Ompostor.Api.Games;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Server.Net.State
{
    internal partial class ClientPlayer
    {
        /// <inheritdoc />
        IClient IClientPlayer.Client => Client;

        /// <inheritdoc />
        IGame IClientPlayer.Game => Game;

        /// <inheritdoc />
        IInnerPlayerControl? IClientPlayer.Character => Character;
    }
}
