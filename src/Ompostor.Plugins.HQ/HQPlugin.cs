using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Ompostor.Api.Plugins;

namespace Ompostor.Plugins.HQ
{
    [OmpostorPlugin(
        package: "gg.Ompostor.hq",
        name: "OmpostorHQ",
        author: "Ompostor",
        version: "1.0.0")]
    public class HQPlugin : PluginBase
    {
        private readonly HQHttpServer _server;
        private readonly AuditLog _audit;
        private readonly ILogger<HQPlugin> _logger;

        public HQPlugin(HQHttpServer server, AuditLog audit, ILogger<HQPlugin> logger)
        {
            _server = server;
            _audit = audit;
            _logger = logger;
        }

        public override ValueTask EnableAsync()
        {
            _logger.LogInformation("OmpostorHQ is starting.");
            _server.Start();
            _audit.Log("系统", "启动", "系统", "OmpostorHQ 控制台已启动。");
            return default;
        }

        public override ValueTask DisableAsync()
        {
            _logger.LogInformation("OmpostorHQ is stopping.");
            _server.Stop();
            _audit.Log("系统", "停止", "系统", "OmpostorHQ 控制台已停止。");
            return default;
        }
    }
}
