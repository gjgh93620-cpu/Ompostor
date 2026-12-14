using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Ompostor.Plugins.HQ
{
    public class HQConfig
    {
        public string Host { get; set; } = "0.0.0.0";

        public int Port { get; set; } = 22025;

        public string DashboardPath { get; set; } = "/hq";

        public bool PublicShame { get; set; } = true;

        public int SessionHours { get; set; } = 8;

        public string DataDirectory { get; set; } = "OmpostorHQ";

        public int MaxPlayers { get; set; } = 10;

        public int MaxImpostors { get; set; } = 3;

        public Dictionary<string, string> Users { get; set; } = new();

        public List<string> ApiKeys { get; set; } = new();

        public static string ConfigPath => Path.Combine(Directory.GetCurrentDirectory(), "OmpostorHQ.json");

        public static HQConfig Load()
        {
            HQConfig config;
            if (File.Exists(ConfigPath))
            {
                try
                {
                    config = JsonSerializer.Deserialize<HQConfig>(
                        File.ReadAllText(ConfigPath),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new HQConfig();
                }
                catch
                {
                    config = new HQConfig();
                }
            }
            else
            {
                config = new HQConfig();
            }

            if (config.Users.Count == 0)
            {
                config.Users["admin"] = "admin";
            }

            if (string.IsNullOrWhiteSpace(config.DashboardPath))
            {
                config.DashboardPath = "/hq";
            }

            config.DashboardPath = "/" + config.DashboardPath.Trim('/');

            if (config.Port < 1 || config.Port > 65535)
            {
                config.Port = 22025;
            }

            if (config.SessionHours < 1 || config.SessionHours > 168)
            {
                config.SessionHours = 8;
            }

            if (config.MaxPlayers < 4 || config.MaxPlayers > 15)
            {
                config.MaxPlayers = 10;
            }

            if (config.MaxImpostors < 1 || config.MaxImpostors > 3)
            {
                config.MaxImpostors = 3;
            }

            config.DataDirectory = Path.GetFullPath(
                Path.IsPathRooted(config.DataDirectory)
                    ? config.DataDirectory
                    : Path.Combine(Directory.GetCurrentDirectory(), config.DataDirectory));

            if (!File.Exists(ConfigPath))
            {
                File.WriteAllText(ConfigPath, JsonSerializer.Serialize(
                    new HQConfig
                    {
                        Host = config.Host,
                        Port = config.Port,
                        DashboardPath = config.DashboardPath,
                        PublicShame = config.PublicShame,
                        SessionHours = config.SessionHours,
                        DataDirectory = config.DataDirectory,
                        MaxPlayers = config.MaxPlayers,
                        MaxImpostors = config.MaxImpostors,
                        Users = config.Users,
                        ApiKeys = config.ApiKeys,
                    },
                    new JsonSerializerOptions { WriteIndented = true }));
            }

            return config;
        }

        public bool HasDefaultCredentials()
        {
            return Users.TryGetValue("admin", out var password) && password == "admin";
        }
    }
}
