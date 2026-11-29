using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Api.Net.Inner
{
    /// <summary>
    ///     Holds all data that is serialized over the network through GameData packets.
    /// </summary>
    public interface IGameNet
    {
        IInnerLobbyBehaviour? LobbyBehaviour { get; }

        IInnerGameData? GameData { get; }

        IInnerVoteBanSystem? VoteBan { get; }

        IInnerShipStatus? ShipStatus { get; }
    }
}
