using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Ompostor.Api.Games;
using Ompostor.Api.Games.Managers;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Manager;

namespace Ompostor.Plugins.HQ
{
    public class HQHttpServer : IDisposable
    {
        private readonly IGameManager _games;
        private readonly IClientManager _clients;
        private readonly BanStore _bans;
        private readonly AuditLog _audit;
        private readonly SessionStore _sessions;
        private readonly MetricsService _metrics;
        private readonly HQConfig _config;
        private readonly ILogger<HQHttpServer> _logger;
        private readonly JsonSerializerOptions _json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        };

        private HttpListener? _listener;
        private CancellationTokenSource? _cts;
        private Task? _loop;

        public HQHttpServer(
            IGameManager games,
            IClientManager clients,
            BanStore bans,
            AuditLog audit,
            SessionStore sessions,
            MetricsService metrics,
            HQConfig config,
            ILogger<HQHttpServer> logger)
        {
            _games = games;
            _clients = clients;
            _bans = bans;
            _audit = audit;
            _sessions = sessions;
            _metrics = metrics;
            _config = config;
            _logger = logger;
        }

        public void Start()
        {
            if (_listener != null)
            {
                return;
            }

            var bind = _config.Host == "0.0.0.0" || _config.Host == "::" || _config.Host == "*"
                ? "*"
                : _config.Host;
            var listener = new HttpListener();
            listener.Prefixes.Add($"http://{bind}:{_config.Port}/");
            listener.Start();
            _listener = listener;
            _cts = new CancellationTokenSource();
            _loop = Task.Run(() => AcceptLoopAsync(listener, _cts.Token));
            _logger.LogInformation("OmpostorHQ listening on http://{Host}:{Port}{Path}", bind, _config.Port, _config.DashboardPath);
        }

        public void Stop()
        {
            try
            {
                _cts?.Cancel();
                _listener?.Stop();
                _listener?.Close();
            }
            catch
            {
            }

            _listener = null;
            _loop = null;
        }

        private async Task AcceptLoopAsync(HttpListener listener, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var context = await listener.GetContextAsync();
                    _ = Task.Run(() => HandleAsync(context));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (HttpListenerException)
                {
                    if (token.IsCancellationRequested)
                    {
                        break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "OmpostorHQ accept loop error");
                }
            }
        }

        private async Task HandleAsync(HttpListenerContext context)
        {
            try
            {
                var path = context.Request.Url?.AbsolutePath ?? "/";
                if (path.Length > 1)
                {
                    path = path.TrimEnd('/');
                }

                var method = context.Request.HttpMethod.ToUpperInvariant();

                if (path == "/" && _config.DashboardPath != "/")
                {
                    Redirect(context, _config.DashboardPath);
                    return;
                }

                if (path == _config.DashboardPath || (path == "/" && _config.DashboardPath == "/"))
                {
                    ServeIndex(context);
                    return;
                }

                if (path == "/shame" && _config.PublicShame)
                {
                    ServeShamePage(context);
                    return;
                }

                if (!path.StartsWith("/api/", StringComparison.Ordinal))
                {
                    WriteError(context, 404, "未找到");
                    return;
                }

                if (path == "/api/health")
                {
                    WriteJson(context, 200, new { ok = true, name = "OmpostorHQ", version = PluginVersion(), time = DateTimeOffset.UtcNow });
                    return;
                }

                if (path == "/api/login" && method == "POST")
                {
                    await LoginAsync(context);
                    return;
                }

                if (path == "/api/public/shame")
                {
                    WriteJson(context, 200, PublicShame());
                    return;
                }

                if (!TryAuthorize(context, out var user, out var token))
                {
                    WriteError(context, 401, "未授权");
                    return;
                }

                if (path == "/api/me")
                {
                    WriteJson(context, 200, new { user, usingDefaultCredentials = _config.HasDefaultCredentials() });
                    return;
                }

                if (path == "/api/logout" && method == "POST")
                {
                    if (token != null)
                    {
                        _sessions.Logout(token);
                    }

                    _audit.Log("管理", "退出登录", user, "用户退出登录。");
                    WriteJson(context, 200, new { success = true });
                    return;
                }

                if (path == "/api/status" && method == "GET")
                {
                    WriteJson(context, 200, new
                    {
                        server = new
                        {
                            name = "Ompostor",
                            pluginVersion = PluginVersion(),
                            uptimeSeconds = _metrics.Latest.UptimeSeconds,
                            dashboardPath = _config.DashboardPath,
                            publicShame = _config.PublicShame,
                            usingDefaultCredentials = _config.HasDefaultCredentials(),
                            port = _config.Port,
                        },
                        metrics = _metrics.Latest,
                        history = _metrics.History,
                        counts = new
                        {
                            players = _metrics.Players,
                            games = _metrics.Games,
                            bans = _bans.All.Count,
                        },
                    });
                    return;
                }

                if (path == "/api/metrics" && method == "GET")
                {
                    WriteJson(context, 200, _metrics.History);
                    return;
                }

                if (path == "/api/config" && method == "GET")
                {
                    WriteJson(context, 200, new
                    {
                        dashboardPath = _config.DashboardPath,
                        host = _config.Host,
                        port = _config.Port,
                        publicShame = _config.PublicShame,
                        maxPlayers = _config.MaxPlayers,
                        maxImpostors = _config.MaxImpostors,
                        dataDirectory = _config.DataDirectory,
                        usingDefaultCredentials = _config.HasDefaultCredentials(),
                    });
                    return;
                }

                if (path == "/api/games" && method == "GET")
                {
                    WriteJson(context, 200, _games.Games.ToArray().Select(BuildGame).ToArray());
                    return;
                }

                if (path == "/api/players" && method == "GET")
                {
                    WriteJson(context, 200, AllPlayers().ToArray());
                    return;
                }

                if (path == "/api/players.csv" && method == "GET")
                {
                    WriteDownload(context, "players.csv", "text/csv", PlayersCsv());
                    return;
                }

                if (path == "/api/bans" && method == "GET")
                {
                    WriteJson(context, 200, _bans.All.Select(ToBanDto).ToArray());
                    return;
                }

                if (path == "/api/bans/csv" && method == "GET")
                {
                    WriteDownload(context, "bans.csv", "text/csv", _bans.ToCsv());
                    return;
                }

                if (path == "/api/bans/info" && method == "GET")
                {
                    var ip = context.Request.QueryString["ip"] ?? string.Empty;
                    var ban = _bans.Get(ip);
                    if (ban == null)
                    {
                        WriteError(context, 404, "封禁不存在");
                        return;
                    }

                    WriteJson(context, 200, ToBanDto(ban));
                    return;
                }

                if (path == "/api/bans/add" && method == "POST")
                {
                    await AddBanAsync(context, user);
                    return;
                }

                if (path == "/api/bans/remove" && method == "POST")
                {
                    await RemoveBanAsync(context, user);
                    return;
                }

                if (path == "/api/bans/purge" && method == "POST")
                {
                    var count = _bans.Clear();
                    _audit.Log("管理", "清空封禁", user, $"清空了 {count} 条封禁记录。");
                    WriteJson(context, 200, new { success = true, count });
                    return;
                }

                if (path == "/api/logs" && method == "GET")
                {
                    WriteJson(context, 200, _audit.List());
                    return;
                }

                if (path == "/api/logs/size" && method == "GET")
                {
                    WriteJson(context, 200, new { bytes = _audit.TotalBytes });
                    return;
                }

                if (path.StartsWith("/api/logs/", StringComparison.Ordinal) && method == "GET")
                {
                    var name = Uri.UnescapeDataString(path["/api/logs/".Length..]);
                    var content = _audit.Read(name);
                    if (content == null)
                    {
                        WriteError(context, 404, "日志不存在");
                        return;
                    }

                    WriteDownload(context, name, "text/csv", content);
                    return;
                }

                if (path.StartsWith("/api/games/", StringComparison.Ordinal))
                {
                    await HandleGameRouteAsync(context, path, method, user);
                    return;
                }

                if (path.StartsWith("/api/players/", StringComparison.Ordinal))
                {
                    await HandlePlayerRouteAsync(context, path, method, user);
                    return;
                }

                WriteError(context, 404, "未找到");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "OmpostorHQ request failed");
                try
                {
                    WriteError(context, 500, ex.Message);
                }
                catch
                {
                }
            }
        }

        private async Task HandleGameRouteAsync(HttpListenerContext context, string path, string method, string user)
        {
            var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            // api / games / {code} / {action}
            if (parts.Length < 4)
            {
                WriteError(context, 404, "未找到");
                return;
            }

            var game = _games.Games.FirstOrDefault(x => string.Equals(x.Code.Code, parts[2], StringComparison.OrdinalIgnoreCase));
            if (game == null)
            {
                WriteError(context, 404, "房间不存在");
                return;
            }

            var action = parts[3];
            switch (action)
            {
                case "options" when method == "POST":
                {
                    if (game.GameState != GameStates.NotStarted)
                    {
                        WriteError(context, 400, "只能在游戏开始前修改选项。");
                        return;
                    }

                    if (game.IsLegacy201896)
                    {
                        WriteError(context, 400, "2018.9.6 不支持服务端修改选项。");
                        return;
                    }

                    var patch = await ReadJsonAsync<OptionsPatch>(context);
                    if (patch == null)
                    {
                        WriteError(context, 400, "JSON 格式错误。");
                        return;
                    }

                    string? error;
                    try
                    {
                        error = ApplyOptions(game, patch);
                    }
                    catch (ArgumentOutOfRangeException ex)
                    {
                        error = $"数值超出允许范围：{ex.ParamName}";
                    }

                    if (error != null)
                    {
                        WriteError(context, 400, error);
                        return;
                    }

                    await game.SyncSettingsAsync();
                    _audit.Log("管理", "修改选项", user, $"修改房间 {game.Code.Code} 的选项。");
                    WriteJson(context, 200, BuildGame(game));
                    return;
                }

                case "start" when method == "POST":
                {
                    if (game.IsLegacy201896)
                    {
                        WriteError(context, 400, "2018.9.6 不能由服务端强制开始。");
                        return;
                    }

                    await game.ForceStartGameAsync();
                    _audit.Log("管理", "开始游戏", user, $"强制开始房间 {game.Code.Code}。");
                    WriteJson(context, 200, BuildGame(game));
                    return;
                }

                case "privacy" when method == "POST":
                {
                    if (game.IsLegacy201896)
                    {
                        WriteError(context, 400, "2018.9.6 不支持修改隐私设置。");
                        return;
                    }

                    var request = await ReadJsonAsync<PrivacyRequest>(context);
                    if (request == null)
                    {
                        WriteError(context, 400, "JSON 格式错误。");
                        return;
                    }

                    await game.SetPrivacyAsync(request.IsPublic);
                    _audit.Log("管理", "修改隐私", user, $"房间 {game.Code.Code} 已设为{(request.IsPublic ? "公开" : "私密")}。");
                    WriteJson(context, 200, BuildGame(game));
                    return;
                }

                case "broadcast" when method == "POST":
                {
                    if (game.IsLegacy201896)
                    {
                        WriteError(context, 400, "2018.9.6 没有聊天广播 RPC。");
                        return;
                    }

                    var request = await ReadJsonAsync<BroadcastRequest>(context);
                    if (request == null || string.IsNullOrWhiteSpace(request.Message))
                    {
                        WriteError(context, 400, "请输入消息。");
                        return;
                    }

                    var host = game.Host?.Character;
                    if (host == null)
                    {
                        WriteError(context, 400, "房间没有房主角色。");
                        return;
                    }

                    await host.SendChatAsync(request.Message.Trim());
                    _audit.Log("管理", "广播", user, $"在房间 {game.Code.Code} 广播：{request.Message.Trim()}");
                    WriteJson(context, 200, new { success = true });
                    return;
                }

                default:
                {
                    WriteError(context, 404, "未找到");
                    return;
                }
            }
        }

        private async Task HandlePlayerRouteAsync(HttpListenerContext context, string path, string method, string user)
        {
            var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            // api / players / {id} / {action}
            if (parts.Length < 4 || method != "POST" || !int.TryParse(parts[2], out var id))
            {
                WriteError(context, 404, "未找到");
                return;
            }

            var player = FindPlayer(id);
            if (player == null)
            {
                WriteError(context, 404, "玩家不存在");
                return;
            }

            var action = parts[3];
            switch (action)
            {
                case "kick":
                {
                    var name = PlayerName(player);
                    await player.KickAsync();
                    _audit.Log("管理", "踢出", user, $"踢出 {name}（{id}）。");
                    WriteJson(context, 200, new { success = true });
                    return;
                }

                case "ban":
                {
                    var request = await ReadJsonAsync<ReasonRequest>(context);
                    var reason = string.IsNullOrWhiteSpace(request?.Reason) ? "No reason provided" : request!.Reason.Trim();
                    var ip = PlayerIp(player);
                    if (string.IsNullOrWhiteSpace(ip))
                    {
                        WriteError(context, 400, "玩家没有 IP 地址。");
                        return;
                    }

                    var names = _games.Games.SelectMany(x => x.Players)
                        .Where(x => PlayerIp(x) == ip)
                        .Select(PlayerName)
                        .Distinct()
                        .ToArray();
                    var ban = _bans.Add(ip, names, new[] { $"Dashboard: {user}" }, reason);
                    await BanMatchingPlayers(ip);
                    _audit.Log("管理", "封禁", user, $"封禁 {ip}（{string.Join(", ", ban.PlayerNames)}）：{reason}");
                    WriteJson(context, 200, new { success = true, ban = ToBanDto(ban) });
                    return;
                }

                default:
                {
                    WriteError(context, 404, "未找到");
                    return;
                }
            }
        }

        private async Task LoginAsync(HttpListenerContext context)
        {
            var request = await ReadJsonAsync<LoginRequest>(context);
            if (request == null || string.IsNullOrWhiteSpace(request.Username) || request.Password == null)
            {
                WriteError(context, 400, "请输入用户名和密码。");
                return;
            }

            var token = _sessions.Login(request.Username, request.Password);
            if (token == null)
            {
                _audit.Log("安全", "登录失败", request.Username, "用户名或密码错误。");
                WriteError(context, 401, "用户名或密码错误。");
                return;
            }

            _audit.Log("安全", "登录", request.Username, "用户登录成功。");
            WriteJson(context, 200, new { token, user = request.Username, usingDefaultCredentials = _config.HasDefaultCredentials() });
        }

        private async Task AddBanAsync(HttpListenerContext context, string user)
        {
            var request = await ReadJsonAsync<BanAddRequest>(context);
            if (request == null)
            {
                WriteError(context, 400, "JSON 格式错误。");
                return;
            }

            var mode = (request.Mode ?? "ip").Trim().ToLowerInvariant();
            var offline = request.Offline || mode == "offline";
            var target = (request.Target ?? string.Empty).Trim();
            var reason = string.IsNullOrWhiteSpace(request.Reason) ? "No reason provided" : request.Reason.Trim();

            string ip;
            var names = new List<string>();
            if (mode == "name")
            {
                var player = _games.Games.SelectMany(x => x.Players)
                    .FirstOrDefault(x => string.Equals(PlayerName(x), target, StringComparison.OrdinalIgnoreCase));
                if (player == null)
                {
                    WriteError(context, 404, "当前没有该玩家在线。");
                    return;
                }

                ip = PlayerIp(player);
                names.Add(PlayerName(player));
            }
            else
            {
                if (!IPAddress.TryParse(target, out var parsed))
                {
                    WriteError(context, 400, "IP 地址无效。");
                    return;
                }

                ip = parsed.ToString();
                var online = _games.Games.SelectMany(x => x.Players).Where(x => PlayerIp(x) == ip).ToArray();
                names.AddRange(online.Select(PlayerName));
                if (offline && !string.IsNullOrWhiteSpace(request.PlayerName))
                {
                    names.Add(request.PlayerName.Trim());
                }

                if (online.Length == 0 && !offline)
                {
                    WriteError(context, 404, "没有该 IP 的在线玩家；如需手动添加请启用离线模式。");
                    return;
                }
            }

            if (names.Count == 0)
            {
                names.Add("Unknown");
            }

            var ban = _bans.Add(ip, names, new[] { $"Dashboard: {user}" }, reason);
            await BanMatchingPlayers(ip);
            _audit.Log("管理", "添加封禁", user, $"封禁 {ip}（{string.Join(", ", ban.PlayerNames)}）：{reason}");
            WriteJson(context, 200, new { success = true, ban = ToBanDto(ban) });
        }

        private async Task RemoveBanAsync(HttpListenerContext context, string user)
        {
            var request = await ReadJsonAsync<BanRemoveRequest>(context);
            if (request == null || string.IsNullOrWhiteSpace(request.Ip) || !_bans.Remove(request.Ip.Trim()))
            {
                WriteError(context, 404, "封禁不存在。");
                return;
            }

            _audit.Log("管理", "移除封禁", user, $"移除 {request.Ip.Trim()} 的封禁。");
            WriteJson(context, 200, new { success = true });
        }

        private async Task BanMatchingPlayers(string ip)
        {
            foreach (var player in _games.Games.SelectMany(x => x.Players).Where(x => PlayerIp(x) == ip).ToArray())
            {
                await player.BanAsync();
            }
        }

        private IClientPlayer? FindPlayer(int id)
        {
            return _games.Games.SelectMany(x => x.Players).FirstOrDefault(x => x.Client.Id == id);
        }

        private IEnumerable<PlayerDto> AllPlayers()
        {
            return _games.Games.SelectMany(g => g.Players.Select(p => BuildPlayer(p, g)));
        }

        private GameDto BuildGame(IGame game)
        {
            var canBroadcast = !game.IsLegacy201896;
            return new GameDto
            {
                Code = game.Code.Code,
                State = game.GameState.ToString(),
                IsPublic = game.IsPublic,
                IsLegacy2018 = game.IsLegacy2018,
                IsLegacy201896 = game.IsLegacy201896,
                Map = game.Options.Map.ToString(),
                MaxPlayers = game.Options.MaxPlayers,
                NumImpostors = game.Options.NumImpostors,
                HostName = game.Host == null ? null : PlayerName(game.Host),
                PlayerCount = game.PlayerCount,
                Options = BuildOptions(game.Options),
                Players = game.Players.Select(p => BuildPlayer(p, game)).ToArray(),
                CanEditOptions = game.GameState == GameStates.NotStarted && !game.IsLegacy201896,
                CanStart = !game.IsLegacy201896,
                CanBroadcast = canBroadcast,
                CanPrivacy = !game.IsLegacy201896,
            };
        }

        private static GameOptionsDto BuildOptions(GameOptionsData options)
        {
            return new GameOptionsDto
            {
                Version = options.Version,
                MaxPlayers = options.MaxPlayers,
                Keywords = options.Keywords.ToString(),
                Map = options.Map.ToString(),
                PlayerSpeedMod = options.PlayerSpeedMod,
                CrewLightMod = options.CrewLightMod,
                ImpostorLightMod = options.ImpostorLightMod,
                KillCooldown = options.KillCooldown,
                NumCommonTasks = options.NumCommonTasks,
                NumLongTasks = options.NumLongTasks,
                NumShortTasks = options.NumShortTasks,
                NumEmergencyMeetings = options.NumEmergencyMeetings,
                EmergencyCooldown = options.EmergencyCooldown,
                NumImpostors = options.NumImpostors,
                GhostsDoTasks = options.GhostsDoTasks,
                KillDistance = options.KillDistance.ToString(),
                DiscussionTime = options.DiscussionTime,
                VotingTime = options.VotingTime,
                ConfirmImpostor = options.ConfirmImpostor,
                VisualTasks = options.VisualTasks,
                AnonymousVotes = options.AnonymousVotes,
                TaskBarUpdate = options.TaskBarUpdate.ToString(),
                IsDefaults = options.IsDefaults,
            };
        }

        private static PlayerDto BuildPlayer(IClientPlayer player, IGame game)
        {
            var info = player.Character?.PlayerInfo;
            return new PlayerDto
            {
                ClientId = player.Client.Id,
                Name = info?.PlayerName ?? player.Client.Name,
                GameCode = game.Code.Code,
                Map = game.Options.Map.ToString(),
                IsHost = player.IsHost,
                IsImpostor = info?.IsImpostor ?? false,
                IsDead = info?.IsDead ?? false,
                Ip = PlayerIp(player),
                Color = info?.Color.ToString(),
                Hat = info?.Hat.ToString(),
                Skin = info?.Skin.ToString(),
                Pet = info?.Pet.ToString(),
                State = player.Limbo.ToString(),
            };
        }

        private static string PlayerName(IClientPlayer player)
        {
            return player.Character?.PlayerInfo?.PlayerName ?? player.Client.Name;
        }

        private static string PlayerIp(IClientPlayer player)
        {
            return player.Client.Connection?.EndPoint.Address.ToString() ?? string.Empty;
        }

        private static BanDto ToBanDto(BanRecord ban)
        {
            return new BanDto
            {
                IpAddress = ban.IpAddress,
                Time = ban.Time,
                Witnesses = ban.Witnesses,
                PlayerNames = ban.PlayerNames,
                Reason = ban.Reason,
            };
        }

        private IEnumerable<object> PublicShame()
        {
            return _bans.All.Select(x => new
            {
                names = x.PlayerNames,
                reason = x.Reason,
                time = x.Time,
            });
        }

        private string? ApplyOptions(IGame game, OptionsPatch patch)
        {
            var legacy = game.IsLegacy2018;
            var maxPlayers = Math.Min(_config.MaxPlayers, legacy ? 10 : 15);
            if (patch.MaxPlayers.HasValue)
            {
                if (patch.MaxPlayers.Value < 4 || patch.MaxPlayers.Value > maxPlayers)
                {
                    return $"最大玩家数必须在 4 到 {maxPlayers} 之间。";
                }

                game.Options.MaxPlayers = (byte)patch.MaxPlayers.Value;
            }

            if (patch.NumImpostors.HasValue)
            {
                if (patch.NumImpostors.Value < 1 || patch.NumImpostors.Value > _config.MaxImpostors)
                {
                    return $"内鬼数量必须在 1 到 {_config.MaxImpostors} 之间。";
                }

                game.Options.NumImpostors = patch.NumImpostors.Value;
            }

            if (!string.IsNullOrWhiteSpace(patch.Map))
            {
                if (!Enum.TryParse<MapTypes>(patch.Map, true, out var map) || !Enum.IsDefined(typeof(MapTypes), map))
                {
                    return "地图无效。";
                }

                if (legacy && map != MapTypes.Skeld)
                {
                    return "2018 客户端仅支持 Skeld。";
                }

                game.Options.Map = map;
            }

            if (!string.IsNullOrWhiteSpace(patch.KillDistance))
            {
                if (!Enum.TryParse<KillDistances>(patch.KillDistance, true, out var distance) || !Enum.IsDefined(typeof(KillDistances), distance))
                {
                    return "击杀距离无效。";
                }

                game.Options.KillDistance = distance;
            }

            if (!string.IsNullOrWhiteSpace(patch.TaskBarUpdate))
            {
                if (!Enum.TryParse<TaskBarUpdate>(patch.TaskBarUpdate, true, out var taskBar) || !Enum.IsDefined(typeof(TaskBarUpdate), taskBar))
                {
                    return "任务条模式无效。";
                }

                game.Options.TaskBarUpdate = taskBar;
            }

            if (patch.PlayerSpeedMod.HasValue)
            {
                if (patch.PlayerSpeedMod.Value < 0.5 || patch.PlayerSpeedMod.Value > 3)
                {
                    return "玩家速度必须在 0.5 到 3 之间。";
                }

                game.Options.PlayerSpeedMod = (float)patch.PlayerSpeedMod.Value;
            }

            if (patch.CrewLightMod.HasValue)
            {
                if (patch.CrewLightMod.Value < 0.1 || patch.CrewLightMod.Value > 5)
                {
                    return "船员视野必须在 0.1 到 5 之间。";
                }

                game.Options.CrewLightMod = (float)patch.CrewLightMod.Value;
            }

            if (patch.ImpostorLightMod.HasValue)
            {
                if (patch.ImpostorLightMod.Value < 0.1 || patch.ImpostorLightMod.Value > 5)
                {
                    return "内鬼视野必须在 0.1 到 5 之间。";
                }

                game.Options.ImpostorLightMod = (float)patch.ImpostorLightMod.Value;
            }

            if (patch.KillCooldown.HasValue)
            {
                if (patch.KillCooldown.Value < 0 || patch.KillCooldown.Value > 120)
                {
                    return "击杀冷却必须在 0 到 120 之间。";
                }

                game.Options.KillCooldown = (float)patch.KillCooldown.Value;
            }

            if (patch.NumCommonTasks.HasValue) game.Options.NumCommonTasks = Clamp(patch.NumCommonTasks.Value, 0, 2, "NumCommonTasks");
            if (patch.NumLongTasks.HasValue) game.Options.NumLongTasks = Clamp(patch.NumLongTasks.Value, 0, 5, "NumLongTasks");
            if (patch.NumShortTasks.HasValue) game.Options.NumShortTasks = Clamp(patch.NumShortTasks.Value, 0, 5, "NumShortTasks");
            if (patch.NumEmergencyMeetings.HasValue) game.Options.NumEmergencyMeetings = Clamp(patch.NumEmergencyMeetings.Value, 0, 10, "NumEmergencyMeetings");
            if (patch.EmergencyCooldown.HasValue) game.Options.EmergencyCooldown = Clamp(patch.EmergencyCooldown.Value, 0, 120, "EmergencyCooldown");
            if (patch.DiscussionTime.HasValue) game.Options.DiscussionTime = Clamp(patch.DiscussionTime.Value, 0, 120, "DiscussionTime");
            if (patch.VotingTime.HasValue) game.Options.VotingTime = Clamp(patch.VotingTime.Value, 0, 300, "VotingTime");
            if (patch.GhostsDoTasks.HasValue) game.Options.GhostsDoTasks = patch.GhostsDoTasks.Value;
            if (patch.ConfirmImpostor.HasValue) game.Options.ConfirmImpostor = patch.ConfirmImpostor.Value;
            if (patch.VisualTasks.HasValue) game.Options.VisualTasks = patch.VisualTasks.Value;
            if (patch.AnonymousVotes.HasValue) game.Options.AnonymousVotes = patch.AnonymousVotes.Value;

            game.Options.IsDefaults = false;
            return null;
        }

        private static int Clamp(int value, int min, int max, string name)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(name);
            }

            return value;
        }

        private string PlayersCsv()
        {
            var sb = new StringBuilder();
            sb.AppendLine("NAME,GAME,MAP,IS HOST,IS IMPOSTOR,IS DEAD,ADDRESS");
            foreach (var player in AllPlayers())
            {
                sb.Append(Csv(player.Name)).Append(',');
                sb.Append(Csv(player.GameCode)).Append(',');
                sb.Append(Csv(player.Map)).Append(',');
                sb.Append(player.IsHost).Append(',');
                sb.Append(player.IsImpostor).Append(',');
                sb.Append(player.IsDead).Append(',');
                sb.AppendLine(Csv(player.Ip));
            }

            return sb.ToString();
        }

        private static string Csv(string? value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
        }

        private bool TryAuthorize(HttpListenerContext context, out string user, out string? token)
        {
            token = null;
            var header = context.Request.Headers["Authorization"];
            if (!string.IsNullOrWhiteSpace(header) && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                token = header["Bearer ".Length..].Trim();
            }
            else if (!string.IsNullOrWhiteSpace(context.Request.QueryString["token"]))
            {
                token = context.Request.QueryString["token"];
            }

            var result = _sessions.Authenticate(token);
            user = result.User;
            return result.Success;
        }

        private async Task<T?> ReadJsonAsync<T>(HttpListenerContext context)
            where T : class
        {
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var body = await reader.ReadToEndAsync();
            try
            {
                return JsonSerializer.Deserialize<T>(body, _json);
            }
            catch
            {
                return null;
            }
        }

        private void ServeIndex(HttpListenerContext context)
        {
            _ = context;
            var assembly = typeof(HQPlugin).Assembly;
            using var stream = assembly.GetManifestResourceStream("Ompostor.Plugins.HQ.Resources.index.html");
            if (stream == null)
            {
                WriteError(context, 500, "仪表盘资源缺失。");
                return;
            }

            using var reader = new StreamReader(stream, Encoding.UTF8);
            WriteHtml(context, reader.ReadToEnd());
        }

        private void ServeShamePage(HttpListenerContext context)
        {
            var sb = new StringBuilder();
            sb.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Hall of Shame</title>");
            sb.Append("<style>body{font-family:system-ui,sans-serif;background:#10131a;color:#e8ecf5;margin:0;padding:32px}h1{margin-top:0}a{color:#8ab4ff}table{width:100%;border-collapse:collapse;margin-top:24px}th,td{padding:10px;border-bottom:1px solid #2b3345;text-align:left}th{color:#9aa8c2;font-weight:600}</style></head><body>");
            sb.Append("<h1>耻辱榜</h1><p><a href=\"").Append(WebUtility.HtmlEncode(_config.DashboardPath)).Append("\">返回控制台</a></p>");
            sb.Append("<table><thead><tr><th>玩家</th><th>原因</th><th>日期</th></tr></thead><tbody>");
            foreach (var ban in _bans.All)
            {
                sb.Append("<tr><td>").Append(WebUtility.HtmlEncode(string.Join(", ", ban.PlayerNames))).Append("</td><td>")
                    .Append(WebUtility.HtmlEncode(ban.Reason)).Append("</td><td>")
                    .Append(WebUtility.HtmlEncode(ban.Time.ToString("yyyy-MM-dd HH:mm"))).Append("</td></tr>");
            }

            sb.Append("</tbody></table></body></html>");
            WriteHtml(context, sb.ToString());
        }

        private void Redirect(HttpListenerContext context, string location)
        {
            context.Response.StatusCode = 302;
            context.Response.Headers["Location"] = location;
            context.Response.Close();
        }

        private static string PluginVersion()
        {
            return Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0";
        }

        private void WriteJson(HttpListenerContext context, int status, object value)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(value, _json);
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.ContentLength64 = bytes.Length;
            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
            context.Response.Close();
        }

        private void WriteError(HttpListenerContext context, int status, string message)
        {
            WriteJson(context, status, new { error = message });
        }

        private void WriteHtml(HttpListenerContext context, string html)
        {
            var bytes = Encoding.UTF8.GetBytes(html);
            context.Response.StatusCode = 200;
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.ContentLength64 = bytes.Length;
            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
            context.Response.Close();
        }

        private void WriteDownload(HttpListenerContext context, string filename, string contentType, string content)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            context.Response.StatusCode = 200;
            context.Response.ContentType = contentType + "; charset=utf-8";
            context.Response.Headers["Content-Disposition"] = $"attachment; filename=\"{filename}\"";
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.ContentLength64 = bytes.Length;
            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
            context.Response.Close();
        }

        public void Dispose()
        {
            Stop();
        }

        private class LoginRequest
        {
            public string Username { get; set; } = string.Empty;

            public string? Password { get; set; }
        }

        private class PrivacyRequest
        {
            public bool IsPublic { get; set; }
        }

        private class BroadcastRequest
        {
            public string? Message { get; set; }
        }

        private class ReasonRequest
        {
            public string? Reason { get; set; }
        }

        private class BanAddRequest
        {
            public string? Mode { get; set; }

            public string? Target { get; set; }

            public string? PlayerName { get; set; }

            public string? Reason { get; set; }

            public bool Offline { get; set; }
        }

        private class BanRemoveRequest
        {
            public string? Ip { get; set; }
        }

        private class OptionsPatch
        {
            public int? MaxPlayers { get; set; }
            public int? NumImpostors { get; set; }
            public string? Map { get; set; }
            public double? PlayerSpeedMod { get; set; }
            public double? CrewLightMod { get; set; }
            public double? ImpostorLightMod { get; set; }
            public double? KillCooldown { get; set; }
            public int? NumCommonTasks { get; set; }
            public int? NumLongTasks { get; set; }
            public int? NumShortTasks { get; set; }
            public int? NumEmergencyMeetings { get; set; }
            public int? EmergencyCooldown { get; set; }
            public string? KillDistance { get; set; }
            public int? DiscussionTime { get; set; }
            public int? VotingTime { get; set; }
            public bool? GhostsDoTasks { get; set; }
            public bool? ConfirmImpostor { get; set; }
            public bool? VisualTasks { get; set; }
            public bool? AnonymousVotes { get; set; }
            public string? TaskBarUpdate { get; set; }
        }

        private class BanDto
        {
            public string IpAddress { get; set; } = string.Empty;
            public DateTimeOffset Time { get; set; }
            public string[] Witnesses { get; set; } = Array.Empty<string>();
            public string[] PlayerNames { get; set; } = Array.Empty<string>();
            public string Reason { get; set; } = string.Empty;
        }

        private class GameDto
        {
            public string Code { get; set; } = string.Empty;
            public string State { get; set; } = string.Empty;
            public bool IsPublic { get; set; }
            public bool IsLegacy2018 { get; set; }
            public bool IsLegacy201896 { get; set; }
            public string Map { get; set; } = string.Empty;
            public int MaxPlayers { get; set; }
            public int NumImpostors { get; set; }
            public string? HostName { get; set; }
            public int PlayerCount { get; set; }
            public GameOptionsDto Options { get; set; } = new();
            public PlayerDto[] Players { get; set; } = Array.Empty<PlayerDto>();
            public bool CanEditOptions { get; set; }
            public bool CanStart { get; set; }
            public bool CanBroadcast { get; set; }
            public bool CanPrivacy { get; set; }
        }

        private class GameOptionsDto
        {
            public byte Version { get; set; }
            public byte MaxPlayers { get; set; }
            public string Keywords { get; set; } = string.Empty;
            public string Map { get; set; } = string.Empty;
            public float PlayerSpeedMod { get; set; }
            public float CrewLightMod { get; set; }
            public float ImpostorLightMod { get; set; }
            public float KillCooldown { get; set; }
            public int NumCommonTasks { get; set; }
            public int NumLongTasks { get; set; }
            public int NumShortTasks { get; set; }
            public int NumEmergencyMeetings { get; set; }
            public int EmergencyCooldown { get; set; }
            public int NumImpostors { get; set; }
            public bool GhostsDoTasks { get; set; }
            public string KillDistance { get; set; } = string.Empty;
            public int DiscussionTime { get; set; }
            public int VotingTime { get; set; }
            public bool ConfirmImpostor { get; set; }
            public bool VisualTasks { get; set; }
            public bool AnonymousVotes { get; set; }
            public string TaskBarUpdate { get; set; } = string.Empty;
            public bool IsDefaults { get; set; }
        }

        private class PlayerDto
        {
            public int ClientId { get; set; }
            public string Name { get; set; } = string.Empty;
            public string GameCode { get; set; } = string.Empty;
            public string Map { get; set; } = string.Empty;
            public bool IsHost { get; set; }
            public bool IsImpostor { get; set; }
            public bool IsDead { get; set; }
            public string Ip { get; set; } = string.Empty;
            public string? Color { get; set; }
            public string? Hat { get; set; }
            public string? Skin { get; set; }
            public string? Pet { get; set; }
            public string State { get; set; } = string.Empty;
        }
    }
}
