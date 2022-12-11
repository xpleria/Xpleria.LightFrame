namespace Xpleria.Example.Web;

using System.Reflection;

public class WebRootInfo
{
    /// <summary>
    /// Gets the web root namespace.
    /// </summary>
    public static string WebRootNamespace => typeof(WebRootInfo).Namespace + ".WebRoot";

    /// <summary>
    /// Gets the web root assembly.
    /// </summary>
    public static Assembly WebRootAssembly => typeof(WebRootInfo).Assembly;
}
