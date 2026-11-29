using System.Reflection;
using System.Runtime.Loader;

namespace Ompostor.Server.Plugins
{
    public interface IAssemblyInformation
    {
        AssemblyName AssemblyName { get; }

        bool IsPlugin { get; }

        Assembly Load(AssemblyLoadContext context);
    }
}
