using System.Threading.Tasks;
using Ompostor.Api.Games.Managers;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Plugins;
using Microsoft.Extensions.Logging;

namespace Ompostor.Plugins.Example
{
    [OmpostorPlugin(
        package: "gg.Ompostor.example",
        name: "Example",
        author: "AeonLucid",
        version: "1.0.0")]
    public class ExamplePlugin : PluginBase
    {
        private readonly ILogger<ExamplePlugin> _logger;
        private readonly IGameManager _gameManager;

        public ExamplePlugin(ILogger<ExamplePlugin> logger, IGameManager gameManager)
        {
            _logger = logger;
            _gameManager = gameManager;
        }

        public override async ValueTask EnableAsync()
        {
            _logger.LogInformation("Example is being enabled.");

            var game = await _gameManager.CreateAsync(new GameOptionsData());
            game.DisplayName = "Example game";
            await game.SetPrivacyAsync(true);

            _logger.LogInformation("Created game {0}.", game.Code.Code);
        }

        public override ValueTask DisableAsync()
        {
            _logger.LogInformation("Example is being disabled.");
            return default;
        }
    }
}
