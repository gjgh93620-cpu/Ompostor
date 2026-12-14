using System.Collections.Generic;
using System.Threading.Tasks;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Reactor;

namespace Ompostor.Api.Net
{
    /// <summary>
    ///     Represents a connected game client.
    /// </summary>
    public interface IClient
    {
        /// <summary>
        ///     Gets or sets the unique ID of the client.
        /// </summary>
        /// <remarks>
        ///     This ID is generated when the client is registered in the client manager and should not be used
        ///     to store persisted data.
        /// </remarks>
        int Id { get; set; }

        /// <summary>
        ///     Gets the name that was provided by the player in the client.
        /// </summary>
        /// <remarks>
        ///     The name is provided by the player and should not be used to store persisted data.
        /// </remarks>
        string Name { get; }

        /// <summary>
        ///     Gets a value indicating whether the client uses the 2018.11.14 protocol.
        /// </summary>
        bool IsLegacy2018 { get; }

        /// <summary>
        ///     Gets a value indicating whether the client uses the 2018.9.6 protocol.
        /// </summary>
        bool IsLegacy201896 { get; }

        /// <summary>
        ///     Gets mods sent by client in modded handshake.
        /// </summary>
        ISet<Mod> Mods { get; }

        /// <summary>
        ///     Gets the connection of the client.
        /// </summary>
        /// <remarks>
        ///     Null when the client was not registered by the matchmaker.
        /// </remarks>
        IHazelConnection? Connection { get; }

        /// <summary>
        ///     Gets a key/value collection that can be used to share data between messages.
        /// </summary>
        /// <remarks>
        ///     <para>
        ///         The stored data will not be saved.
        ///         After the connection has been closed all data will be lost.
        ///     </para>
        ///     <para>
        ///         Note that the values will not be disposed after the connection has been closed.
        ///         This has to be implemented by the plugin.
        ///     </para>
        /// </remarks>
        IDictionary<object, object> Items { get; }

        /// <summary>
        ///     Gets the current game data of the <see cref="IClient" />.
        /// </summary>
        IClientPlayer? Player { get; }

        ValueTask<bool> ReportCheatAsync(CheatContext context, string message);

        ValueTask HandleMessageAsync(IMessageReader message, MessageType messageType);

        ValueTask HandleDisconnectAsync(string reason);

        /// <summary>
        ///     Disconnect the client with a <see cref="DisconnectReason" />.
        /// </summary>
        /// <param name="reason">
        ///     The message to show to the player.
        /// </param>
        /// <param name="message">
        ///     Only used when <paramref name="reason" /> is set to <see cref="DisconnectReason.Custom" />.
        /// </param>
        /// <returns>
        ///     A <see cref="ValueTask" /> representing the asynchronous operation.
        /// </returns>
        ValueTask DisconnectAsync(DisconnectReason reason, string? message = null);
    }
}
