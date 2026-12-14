using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
// 改名为 Ompostor
using Ompostor.Api;
using Ompostor.Api.Events.Managers;
using Ompostor.Api.Games;
using Ompostor.Api.Games.Managers;
using Ompostor.Api.Innersloth;
using Ompostor.Server.Config;
using Ompostor.Server.Events;
using Ompostor.Server.Net.Redirector;
using Ompostor.Server.Net.State;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ompostor.Server.Net.Manager
{
    internal class GameManager : IGameManager
    {
        private readonly ILogger<GameManager> _logger;
        private readonly INodeLocator _nodeLocator;
        private readonly IPEndPoint _publicIp;
        private readonly ConcurrentDictionary<int, Game> _games;
        private readonly IServiceProvider _serviceProvider;
        private readonly IEventManager _eventManager;
        private readonly IGameCodeFactory _gameCodeFactory;

        public GameManager(ILogger<GameManager> logger, IOptions<ServerConfig> config, INodeLocator nodeLocator, IServiceProvider serviceProvider, IEventManager eventManager, IGameCodeFactory gameCodeFactory)
        {
            _logger = logger;
            _nodeLocator = nodeLocator;
            _serviceProvider = serviceProvider;
            _eventManager = eventManager;
            _gameCodeFactory = gameCodeFactory;
            _publicIp = new IPEndPoint(IPAddress.Parse(config.Value.ResolvePublicIp()), config.Value.PublicPort);
            _games = new ConcurrentDictionary<int, Game>();
        }

        IEnumerable<IGame> IGameManager.Games => _games.Select(kv => kv.Value);

        IGame? IGameManager.Find(GameCode code) => Find(code);

        public Game? Find(GameCode code)
        {
            _games.TryGetValue(code, out var game);
            return game;
        }

        // 这里的 count = 10 是大厅列表显示的房间数量。
        public IEnumerable<Game> FindListings(MapFlags map, int impostorCount, GameKeywords language, int count = 10)
        {
            var results = 0;

            // 🚨 排查日志 1：打印 3.5 客户端搜索时带的条件
            _logger.LogInformation($"[Search] Client requested listing: Map={map}, Impostors={impostorCount}, Language={language}");

            // Find games that have not started yet. Legacy 2018 games are listed separately
            // because their client cannot parse the modern game list format.
            foreach (var (_, game) in _games.Where(x =>
                !x.Value.IsLegacy2018 && !x.Value.IsLegacy201896 &&
                x.Value.IsPublic &&
                x.Value.GameState == GameStates.NotStarted &&
                x.Value.PlayerCount < x.Value.Options.MaxPlayers))
            {
                // 🚨 排查日志 2：打印旧版房间的真实属性
                _logger.LogInformation($"[Search] Checking Game {game.Code}: IsPublic={game.IsPublic}, Map={game.Options.Map}, Impostors={game.Options.NumImpostors}, MaxPlayers={game.Options.MaxPlayers}");

                // Check for options.
                if (!map.HasFlag((MapFlags)(1 << (byte)game.Options.Map)))
                {
                    _logger.LogInformation($"[Search] Filtered out {game.Code}: Map mismatch.");
                    continue;
                }

                if (!language.HasFlag(game.Options.Keywords))
                {
                    _logger.LogInformation($"[Search] Filtered out {game.Code}: Language mismatch.");
                    continue;
                }

                if (impostorCount != 0 && game.Options.NumImpostors != impostorCount)
                {
                    _logger.LogInformation($"[Search] Filtered out {game.Code}: Impostor count mismatch.");
                    continue;
                }

                // Add to result.
                yield return game;

                // Break out if we have enough.
                if (++results == count)
                {
                    yield break;
                }
            }
            
            if (results == 0)
            {
                _logger.LogInformation("[Search] No games found matching the criteria.");
            }
        }

        public async ValueTask RemoveAsync(GameCode gameCode)
        {
            if (_games.TryGetValue(gameCode, out var game) && game.PlayerCount > 0)
            {
                foreach (var player in game.Players)
                {
                    await player.KickAsync();
                }

                return;
            }

            if (!_games.TryRemove(gameCode, out game))
            {
                return;
            }

            _logger.LogDebug("Remove game with code {0} ({1}).", GameCodeParser.IntToGameName(gameCode), gameCode);
            await _nodeLocator.RemoveAsync(GameCodeParser.IntToGameName(gameCode));

            await _eventManager.CallAsync(new GameDestroyedEvent(game));
        }

        /// <summary>
        ///     Finds public 2018.11.14 games for the legacy game list (message tag 9).
        /// </summary>
        public IEnumerable<IGame> FindLegacyListings(int count = 10)
        {
            var results = 0;

            foreach (var (_, game) in _games.Where(x =>
                (x.Value.IsLegacy2018 || x.Value.IsLegacy201896) &&
                x.Value.IsPublic &&
                x.Value.GameState == GameStates.NotStarted &&
                x.Value.PlayerCount < x.Value.Options.MaxPlayers))
            {
                yield return game;

                if (++results == count)
                {
                    yield break;
                }
            }
        }

        public ValueTask<IGame> CreateAsync(GameOptionsData options)
        {
            // Plugin/API-created games default to the modern protocol.
            return CreateAsync(options, Ompostor.Api.Innersloth.GameVersion.GetVersion(2021, 3, 5));
        }

        public async ValueTask<IGame> CreateAsync(GameOptionsData options, int hostVersion)
        {
            var isLegacy2018 = hostVersion == Ompostor.Api.Innersloth.GameVersion.Legacy2018;
            var isLegacy201896 = hostVersion == Ompostor.Api.Innersloth.GameVersion.Legacy201896;

            // TODO: Prevent duplicates when using server redirector using INodeProvider.
            var (success, game) = await TryCreateAsync(options, isLegacy2018, isLegacy201896);

            for (var i = 0; i < 10 && !success; i++)
            {
                (success, game) = await TryCreateAsync(options, isLegacy2018, isLegacy201896);
            }

            if (!success || game == null)
            {
                // 改成 OmpostorException
                throw new OmpostorException("Could not create new game"); 
            }

            return game;
        }

        private async ValueTask<(bool Success, Game? Game)> TryCreateAsync(GameOptionsData options, bool isLegacy2018, bool isLegacy201896)
        {
            var isLegacy = isLegacy2018 || isLegacy201896;
            var gameCode = isLegacy ? _gameCodeFactory.CreateLegacy() : _gameCodeFactory.Create();
            var gameCodeStr = gameCode.Code;
            var game = ActivatorUtilities.CreateInstance<Game>(_serviceProvider, _publicIp, gameCode, options, isLegacy2018, isLegacy201896);

            if (await _nodeLocator.ExistsAsync(gameCodeStr) || !_games.TryAdd(gameCode, game))
            {
                return (false, null);
            }

            await _nodeLocator.SaveAsync(gameCodeStr, _publicIp);
            _logger.LogDebug("Created game with code {0}.", game.Code);

            await _eventManager.CallAsync(new GameCreatedEvent(game));

            return (true, game);
        }
    }
}