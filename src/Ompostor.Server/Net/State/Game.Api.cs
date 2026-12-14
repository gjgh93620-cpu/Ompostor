using System.IO;
using System.Net;
using System.Threading.Tasks;
using Ompostor.Api;
using Ompostor.Api.Games;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Inner;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.Rpcs;
using Ompostor.Hazel;
using Ompostor.Server.Net.Inner;

namespace Ompostor.Server.Net.State
{
    internal partial class Game : IGame
    {
        IClientPlayer? IGame.Host => Host;

        IGameNet IGame.GameNet => GameNet;

        public void BanIp(IPAddress ipAddress)
        {
            _bannedIps.Add(ipAddress);
        }

        public async ValueTask SyncSettingsAsync()
        {
            if (Host?.Character == null)
            {
                throw new OmpostorException("Attempted to set infected when the host was not spawned.");
            }

            using (var writer = StartRpc(Host.Character.NetId, RpcCalls.SyncSettings))
            {
                // Someone will probably forget to do this, so we include it here.
                // If this is not done, the host will overwrite changes later with the defaults.
                Options.IsDefaults = false;

                if (IsLegacy2018)
                {
                    Rpc02SyncSettings.SerializeLegacy(writer, Options);
                }
                else
                {
                    await using (var memory = new MemoryStream())
                    await using (var writerBin = new BinaryWriter(memory))
                    {
                        Options.Serialize(writerBin, GameOptionsData.LatestVersion);
                        writer.WriteBytesAndSize(memory.ToArray());
                    }
                }

                await FinishRpcAsync(writer);
            }
        }

        public async ValueTask SetPrivacyAsync(bool isPublic)
        {
            IsPublic = isPublic;

            using (var writer = MessageWriter.Get(MessageType.Reliable))
            {
                WriteAlterGameMessage(writer, false, IsPublic);

                await SendToAllAsync(writer);
            }
        }
    }
}
