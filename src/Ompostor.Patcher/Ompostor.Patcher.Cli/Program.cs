using System;
using System.CommandLine;
using System.CommandLine.Invocation;
using System.Threading.Tasks;
using Ompostor.Patcher.Shared;
using Ompostor.Patcher.Shared.Events;

namespace Ompostor.Patcher.Cli
{
    internal static class Program
    {
        private static readonly AmongUsModifier Modifier = new AmongUsModifier();

        internal static Task<int> Main(string[] args)
        {
            var rootCommand = new RootCommand
            {
                new Option<string>(
                    "--address",
                    "IP Address or Domain of the server, will prompt if not specified"
                ),
                new Option<string>(
                    "--name",
                    () => AmongUsModifier.DefaultRegionName,
                    "Name for server region"
                ),
            };

            rootCommand.Handler = CommandHandler.Create<string, string>((address, name) =>
            {
                Modifier.RegionName = name;
                Modifier.Error += ModifierOnError;
                Modifier.Saved += ModifierOnSaved;

                Console.WriteLine("Welcome to Ompostor Server Patcher");

                // 🚨 修改：调用 TryLoadIp 而不是 TryLoadRegionInfo
                if (Modifier.TryLoadIp(out var currentIp))
                {
                    Console.WriteLine($"Currently selected server: {currentIp}");
                }

                if (address != null)
                {
                    return Modifier.SaveIpAsync(address);
                }

                return PromptAsync();
            });

            return rootCommand.InvokeAsync(args);
        }

        private static void ModifierOnSaved(object sender, SavedEventArgs e)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("The IP Address was saved, please (re)start Among Us v2021.3.5.");
            Console.ResetColor();
        }

        private static void WriteError(string message)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine(message);
            Console.ResetColor();
        }

        private static void ModifierOnError(object sender, ErrorEventArgs e)
        {
            WriteError(e.Message);
        }

        private static async Task PromptAsync()
        {
            Console.WriteLine("Please enter the IP Address or Domain of the Ompostor server you would like to use:");
            Console.WriteLine("If you want to stop playing on the private server, simply select another region in-game.");

            while (true)
            {
                Console.Write("> ");

                var input = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(input)) continue;

                if (await Modifier.SaveIpAsync(input))
                {
                    return;
                }
            }
        }
    }
}