using System;

namespace Ompostor.Api.Plugins
{
    [AttributeUsage(AttributeTargets.Class)]
    public class OmpostorPluginAttribute : Attribute
    {
        public OmpostorPluginAttribute(string package, string name, string author, string version)
        {
            Package = package;
            Name = name;
            Author = author;
            Version = version;
        }

        public string Package { get; }

        public string Name { get; }

        public string Author { get; }

        public string Version { get; }
    }
}
