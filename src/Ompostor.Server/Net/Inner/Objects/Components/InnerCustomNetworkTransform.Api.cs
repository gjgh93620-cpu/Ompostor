using System.Numerics;
using System.Threading.Tasks;
using Ompostor.Api.Net.Inner.Objects.Components;
using Ompostor.Api.Net.Messages.Rpcs;

namespace Ompostor.Server.Net.Inner.Objects.Components
{
    internal partial class InnerCustomNetworkTransform : IInnerCustomNetworkTransform
    {
        public async ValueTask SnapToAsync(Vector2 position)
        {
            var minSid = (ushort)(_lastSequenceId + 5U);

            // Snap in the server.
            await SnapToAsync(_game.GetClientPlayer(OwnerId)!, position, minSid);

            // Broadcast to all clients.
            using (var writer = _game.StartRpc(NetId, RpcCalls.SnapTo))
            {
                if (_game.IsLegacy2018)
                {
                    Rpc21SnapTo.SerializeLegacy(writer, position, _lastSequenceId);
                }
                else
                {
                    writer.Write(position);
                    writer.Write(_lastSequenceId);
                }

                await _game.FinishRpcAsync(writer);
            }
        }
    }
}
