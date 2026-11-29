using System.Threading.Tasks;
using Ompostor.Server.Net.Redirector;

namespace Ompostor.Server
{
    public static class NodeLocatorExtensions
    {
        public static async ValueTask<bool> ExistsAsync(this INodeLocator nodeLocator, string gameCode)
        {
            return await nodeLocator.FindAsync(gameCode) != null;
        }
    }
}
