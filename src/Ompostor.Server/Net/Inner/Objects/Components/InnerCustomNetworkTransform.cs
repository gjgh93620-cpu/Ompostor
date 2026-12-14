using System.Numerics;
using System.Threading.Tasks;
using Ompostor.Api;
using Ompostor.Api.Events.Managers;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.Rpcs;
using Ompostor.Server.Events.Player;
using Ompostor.Server.Net.State;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.ObjectPool;

namespace Ompostor.Server.Net.Inner.Objects.Components
{
    internal partial class InnerCustomNetworkTransform : InnerNetObject
    {
        private readonly ILogger<InnerCustomNetworkTransform> _logger;
        private readonly InnerPlayerControl _playerControl;
        private readonly Game _game;
        private readonly IEventManager _eventManager;
        private readonly ObjectPool<PlayerMovementEvent> _pool;

        private ushort _lastSequenceId;

        public InnerCustomNetworkTransform(ILogger<InnerCustomNetworkTransform> logger, InnerPlayerControl playerControl, Game game, IEventManager eventManager, ObjectPool<PlayerMovementEvent> pool)
        {
            _logger = logger;
            _playerControl = playerControl;
            _game = game;
            _game = game;
            _eventManager = eventManager;
            _pool = pool;
        }

        public Vector2 Position { get; private set; }

        public Vector2 Velocity { get; private set; }

        public override ValueTask<bool> SerializeAsync(IMessageWriter writer, bool initialState)
        {
            if (initialState)
            {
                writer.Write(_lastSequenceId);
                writer.Write(Position);
                writer.Write(Velocity);
                return new ValueTask<bool>(true);
            }

            // TODO: DirtyBits == 0 return false.
            _lastSequenceId++;

            writer.Write(_lastSequenceId);
            writer.Write(Position);
            writer.Write(Velocity);
            return new ValueTask<bool>(true);
        }

        public override async ValueTask DeserializeAsync(IClientPlayer sender, IClientPlayer? target, IMessageReader reader, bool initialState)
        {
            var sequenceId = reader.ReadUInt16();

            if (initialState)
            {
                _lastSequenceId = sequenceId;
                await SetPositionAsync(sender, ReadVector(reader), ReadVector(reader));
            }
            else
            {
                if (!await ValidateOwnership(CheatContext.Deserialize, sender) || !await ValidateBroadcast(CheatContext.Deserialize, sender, target))
                {
                    return;
                }

                if (!SidGreaterThan(sequenceId, _lastSequenceId))
                {
                    return;
                }

                _lastSequenceId = sequenceId;
                await SetPositionAsync(sender, ReadVector(reader), ReadVector(reader));
            }
        }

        private Vector2 ReadVector(IMessageReader reader)
        {
            if (!_game.IsLegacy2018)
            {
                return reader.ReadVector2();
            }

            // 2018.11.14 uses X[-29, 24] and Y[-22, 10] instead of the modern [-50, 50].
            var x = reader.ReadUInt16() / 65535f;
            var y = reader.ReadUInt16() / 65535f;

            return new Vector2(
                -29f + (53f * x),
                -22f + (32f * y));
        }

        public override async ValueTask<bool> HandleRpcAsync(ClientPlayer sender, ClientPlayer? target, RpcCalls call, IMessageReader reader)
        {
            if (call == RpcCalls.SnapTo)
            {
                if (!await ValidateOwnership(call, sender))
                {
                    return false;
                }

                // 2018 teleports every player to the meeting point, not just impostors.
                if (!_game.IsLegacy2018 && !await ValidateImpostor(RpcCalls.MurderPlayer, sender, _playerControl.PlayerInfo))
                {
                    return false;
                }

                Vector2 position;
                ushort minSid;

                if (_game.IsLegacy2018)
                {
                    Rpc21SnapTo.DeserializeLegacy(reader, out position, out minSid);
                }
                else
                {
                    Rpc21SnapTo.Deserialize(reader, out position, out minSid);
                }

                await SnapToAsync(sender, position, minSid);
                return true;
            }

            return await UnregisteredCall(call, sender);
        }

        internal async ValueTask SetPositionAsync(IClientPlayer sender, Vector2 position, Vector2 velocity)
        {
            Position = position;
            Velocity = velocity;

            var playerMovementEvent = _pool.Get();
            playerMovementEvent.Reset(_game, sender, _playerControl);
            await _eventManager.CallAsync(playerMovementEvent);
            _pool.Return(playerMovementEvent);
        }

        private static bool SidGreaterThan(ushort newSid, ushort prevSid)
        {
            var num = (ushort)(prevSid + (uint)short.MaxValue);

            return (int)prevSid < (int)num
                ? newSid > prevSid && newSid <= num
                : newSid > prevSid || newSid <= num;
        }

        private ValueTask SnapToAsync(IClientPlayer sender, Vector2 position, ushort minSid)
        {
            if (!SidGreaterThan(minSid, _lastSequenceId))
            {
                return default;
            }

            _lastSequenceId = minSid;
            return SetPositionAsync(sender, position, Velocity);
        }
    }
}
