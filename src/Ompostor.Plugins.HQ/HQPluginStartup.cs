using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ompostor.Api.Events;
using Ompostor.Api.Plugins;

namespace Ompostor.Plugins.HQ
{
    public class HQPluginStartup : IPluginStartup
    {
        public void ConfigureHost(IHostBuilder host)
        {
        }

        public void ConfigureServices(IServiceCollection services)
        {
            var config = HQConfig.Load();
            services.AddSingleton(config);
            services.AddSingleton<AuditLog>();
            services.AddSingleton<BanStore>();
            services.AddSingleton<SessionStore>();
            services.AddSingleton<MetricsService>();
            services.AddSingleton<HQHttpServer>();
            services.AddSingleton<HQEventListener>();
            services.AddSingleton<IEventListener>(sp => sp.GetRequiredService<HQEventListener>());
        }
    }
}
