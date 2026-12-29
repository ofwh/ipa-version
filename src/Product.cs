using System.Reflection;

[assembly: AssemblyTitle(iPaVersion.Product.Name)]
[assembly: AssemblyProduct(iPaVersion.Product.Name)]
[assembly: AssemblyDescription("iOS 应用版本查询与替换插件")]
[assembly: AssemblyVersion(iPaVersion.Product.Version + ".0")]
[assembly: AssemblyFileVersion(iPaVersion.Product.Version + ".0")]
[assembly: AssemblyInformationalVersion(iPaVersion.Product.Version)]

namespace iPaVersion
{
    internal static class Product
    {
        public const string Name = "iPa Version";
        public const string Version = "1.0.0";
    }
}
