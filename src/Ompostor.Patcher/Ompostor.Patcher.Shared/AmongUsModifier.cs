using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Gameloop.Vdf;
using Gameloop.Vdf.Linq;
using Ompostor.Patcher.Shared.Events;
using ErrorEventArgs = Ompostor.Patcher.Shared.Events.ErrorEventArgs;

namespace Ompostor.Patcher.Shared
{
    public class AmongUsModifier
    {
        private const uint AppId = 945360;
        public const string DefaultRegionName = "Ompostor";
        public const ushort DefaultPort = 22023;
        
        private readonly string _amongUsDir;
        private readonly string _regionFile;

        public string RegionName { get; set; } = DefaultRegionName;

        public AmongUsModifier()
        {
            var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "..", "LocalLow");

            if (!Directory.Exists(appData))
            {
                appData = FindProtonAppData();
            }

            if (appData == null)
                return;

            _amongUsDir = Path.Combine(appData, "Innersloth", "Among Us");
            // 🚨 目标文件锁定为 regionInfo.json
            _regionFile = Path.Combine(_amongUsDir, "regionInfo.json");
        }

        private string FindProtonAppData()
        {
            string steamApps;

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                steamApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".steam", "steam", "steamapps");
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                steamApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "Steam", "steamapps");
            }
            else
            {
                return null;
            }

            if (!Directory.Exists(steamApps))
                return null;

            var libraries = new List<string> { steamApps };

            var vdf = Path.Combine(steamApps, "libraryfolders.vdf");
            if (File.Exists(vdf))
            {
                var libraryFolders = VdfConvert.Deserialize(File.ReadAllText(vdf));
                foreach (var libraryFolder in libraryFolders.Value.Children<VProperty>())
                {
                    if (!int.TryParse(libraryFolder.Key, out _)) continue;
                    libraries.Add(Path.Combine(libraryFolder.Value.Value<string>(), "steamapps"));
                }
            }

            foreach (var library in libraries)
            {
                var path = Path.Combine(library, "compatdata", AppId.ToString(), "pfx", "drive_c", "users", "steamuser", "AppData", "LocalLow");
                if (Directory.Exists(path)) return path;
            }

            return null;
        }

        public async Task<bool> SaveIpAsync(string input)
        {
            input = input.Trim();

            var ip = string.Empty;

            // 因为 3.5 版本不认端口，这里直接解析掉端口，只取 IP
            var parts = input.Split(':');
            if (parts.Length >= 1) ip = parts[0];

            if (!IPAddress.TryParse(ip, out var ipAddress))
            {
                try
                {
                    var hostAddresses = await Dns.GetHostAddressesAsync(ip);
                    if (hostAddresses.Length == 0)
                    {
                        OnError("输入的 IP 地址或域名无效");
                        return false;
                    }
                    ipAddress = hostAddresses.First(x => x.AddressFamily == AddressFamily.InterNetwork);
                }
                catch (SocketException)
                {
                    OnError("解析主机名失败");
                    return false;
                }
            }

            if (ipAddress.AddressFamily == AddressFamily.InterNetworkV6)
            {
                OnError("输入的 IP 地址无效，仅支持 IPv4");
                return false;
            }

            var result = WriteIp(ipAddress);
            OnSaved(ip, 22023); // 默认端口 22023 仅用于 UI 提示

            return result;
        }

        /// <summary>
        ///     Writes an IP Address to the Among Us region file (JSON).
        /// </summary>
        private bool WriteIp(IPAddress ipAddress)
        {
            if (ipAddress == null || ipAddress.AddressFamily != AddressFamily.InterNetwork)
            {
                throw new ArgumentException(nameof(ipAddress));
            }

            if (!Directory.Exists(_amongUsDir))
            {
                OnError("未找到 Among Us 游戏目录，游戏是否已安装？请尝试先运行一次游戏。");
                return false;
            }

            // 🚨 清理旧的 .dat 文件，防止 3.5 版本优先读取旧文件
            var datRegionFile = Path.Combine(_amongUsDir, "regionInfo.dat");
            if (File.Exists(datRegionFile))
            {
                try { File.Delete(datRegionFile); } catch { }
            }

            try
            {
                var ip = ipAddress.ToString();
                
                // 🚨 严格遵循你提供的 2021.3.5 格式（带有混淆字段，且不包含 Port）
                // 注意：Fqdn 和 DefaultIp 都填入输入的 IP/域名
                string jsonContent = $"{{\"NHKLLGFLCLM\":0,\"PBKMLNEHKHL\":[{{\"$type\":\"DnsRegionInfo, Assembly-CSharp\",\"Fqdn\":\"{ip}\",\"DefaultIp\":\"{ip}\",\"Name\":\"{RegionName}\",\"TranslateName\":0}}]}}";

                File.WriteAllText(_regionFile, jsonContent);
                return true;
            }
            catch (Exception ex)
            {
                OnError($"写入 regionInfo.json 失败: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        ///     Loads the existing IP Address from the Among Us region file.
        /// </summary>
        public bool TryLoadIp(out string ipAddress)
        {
            ipAddress = null;

            if (!File.Exists(_regionFile))
            {
                return false;
            }

            try
            {
                var jsonString = File.ReadAllText(_regionFile);
                
                // 🚨 修改了这里：使用 using(){} 语法，兼容 C# 7.3
                using (var document = JsonDocument.Parse(jsonString))
                {
                    var root = document.RootElement;

                    // 🚨 只解析 3.5 版本的混淆字段 PBKMLNEHKHL
                    if (root.TryGetProperty("PBKMLNEHKHL", out var regionsArray) && 
                        regionsArray.ValueKind == JsonValueKind.Array && 
                        regionsArray.GetArrayLength() > 0)
                    {
                        var firstRegion = regionsArray[0];
                        
                        if (firstRegion.TryGetProperty("DefaultIp", out var defaultIp))
                        {
                            ipAddress = defaultIp.GetString();
                        }
                        else if (firstRegion.TryGetProperty("Fqdn", out var fqdn))
                        {
                            ipAddress = fqdn.GetString();
                        }

                        return !string.IsNullOrEmpty(ipAddress);
                    }
                }
            }
            catch (Exception exception)
            {
                OnError("无法解析 regionInfo.json，文件可能已损坏。\n" + exception.Message);
            }

            return false;
        }

        private void OnError(string message)
        {
            Error?.Invoke(this, new ErrorEventArgs(message));
        }

        private void OnSaved(string ipAddress, ushort port)
        {
            Saved?.Invoke(this, new SavedEventArgs(ipAddress, port));
        }

        public event EventHandler<ErrorEventArgs> Error;
        public event EventHandler<SavedEventArgs> Saved;
    }
}