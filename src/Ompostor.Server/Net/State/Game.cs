using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Ompostor.Api.Events.Managers;
using Ompostor.Api.Games;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.S2C;
using Ompostor.Hazel; // 🚨 修复 MessageWriter
using Ompostor.Server.Events;
using Ompostor.Server.Net.Inner;
using Ompostor.Server.Net.Manager;
using Microsoft.Extensions.Logging;

namespace Ompostor.Server.Net.State
{
    internal partial class Game
    {
        // 🚨 假玩家常量
        private const int FakeClientId = int.MaxValue - 1;

        private readonly ILogger<Game> _logger;
        private readonly IServiceProvider _serviceProvider;
        private readonly GameManager _gameManager;
        private readonly ClientManager _clientManager;
        private readonly ConcurrentDictionary<int, ClientPlayer> _players;
        private readonly HashSet<IPAddress> _bannedIps;
        private readonly IEventManager _eventManager;

        // 🚨 假玩家初始化状态
        private int _gamedataInitialized;
        private bool _gamedataFakeReceived;

        public Game(
            ILogger<Game> logger,
            IServiceProvider serviceProvider,
            GameManager gameManager,
            IPEndPoint publicIp,
            GameCode code,
            GameOptionsData options,
            ClientManager clientManager,
            IEventManager eventManager)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
            _gameManager = gameManager;
            _players = new ConcurrentDictionary<int, ClientPlayer>();
            _bannedIps = new HashSet<IPAddress>();

            PublicIp = publicIp;
            Code = code;
            HostId = -1;
            GameState = GameStates.NotStarted;
            GameNet = new GameNet();
            Options = options;
            _clientManager = clientManager;
            _eventManager = eventManager;
            Items = new ConcurrentDictionary<object, object>();
        }

        public IPEndPoint PublicIp { get; }

        public GameCode Code { get; }

        public bool IsPublic { get; private set; }

        public string? DisplayName { get; set; }

        public int HostId { get; private set; }

        public GameStates GameState { get; private set; }

        public GameOptionsData Options { get; }

        public IDictionary<object, object> Items { get; }

        public int PlayerCount => _players.Count;

        public ClientPlayer? Host => _players.GetValueOrDefault(HostId);

        public IEnumerable<IClientPlayer> Players => _players.Select(p => p.Value);

        internal GameNet GameNet { get; }

        public bool TryGetPlayer(int id, [MaybeNullWhen(false)] out ClientPlayer player)
        {
            if (_players.TryGetValue(id, out var result))
            {
                player = result;
                return true;
            }

            player = default;
            return false;
        }

        public IClientPlayer? GetClientPlayer(int clientId)
        {
            return _players.TryGetValue(clientId, out var clientPlayer) ? clientPlayer : null;
        }

        public ValueTask EndAsync()
        {
            return _gameManager.RemoveAsync(Code);
        }

        internal async ValueTask StartedAsync()
        {
            if (GameState == GameStates.Starting)
            {
                for (var i = 0; i < _players.Values.Count; i++)
                {
                    var player = _players.Values.ElementAt(i);
                    if (player.Character == null) continue;

                    var spawnIndex = i % 15;
                    var spawnLocation = MapSpawn.Maps[Options.Map].GetSpawnLocation(spawnIndex, PlayerCount, true);
                    
                    await player.Character.NetworkTransform.SetPositionAsync(player, spawnLocation, Vector2.Zero);
                }

                GameState = GameStates.Started;

                await _eventManager.CallAsync(new GameStartedEvent(this));
            }
        }

        // 🚨 新增：诱饵假玩家逻辑（仅对旧版生效）
        private async ValueTask InitGameDataAsync(ClientPlayer player)
        {
            if (Interlocked.Exchange(ref _gamedataInitialized, 1) != 0)
            {
                return;
            }

            // 🚨 双版本共存核心：只有旧版房主（< 2021.3.5）才需要骗包
            if (player.Client.GameVersion >= GameVersion.GetVersion(2021, 3, 5))
            {
                return;
            }

            using (var message = MessageWriter.Get(MessageType.Reliable))
            {
                // Spawn a fake player.
                Message01JoinGameS2C.SerializeJoin(message, false, Code, FakeClientId, HostId);

                message.StartMessage(MessageFlags.GameData);
                message.Write(Code);
                message.StartMessage(GameDataTag.SceneChangeFlag);
                message.WritePacked(FakeClientId);
                message.Write("OnlineGame");
                message.EndMessage();
                message.EndMessage();

                await player.Client.Connection.SendAsync(message);
            }
        }

        private ValueTask BroadcastJoinMessage(IMessageWriter message, bool clear, ClientPlayer player)
        {
            Message01JoinGameS2C.SerializeJoin(message, clear, Code, player.Client.Id, HostId);

            return SendToAllExceptAsync(message, player.Client.Id);
        }

        private IEnumerable<IHazelConnection> GetConnections(Func<IClientPlayer, bool> filter)
        {
            return Players
                .Where(filter)
                .Select(p => p.Client.Connection)!;
        }
    }
}