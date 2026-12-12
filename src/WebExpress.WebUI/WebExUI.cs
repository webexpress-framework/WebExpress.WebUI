using System.Runtime.CompilerServices;
using WebExpress.WebCore.WebAttribute;

[assembly: SystemPlugin()]
[assembly: Icon("/assets/img/webexpress.svg")]
[assembly: InternalsVisibleTo("WebExpress.WebUI.Test")]

namespace WebExpress.WebUI
{
    /// <summary>
    /// Represents the WebExUI class which is a part of the WebExpress.WebUI namespace.
    /// This class is internal and is intended for use within the WebExpress.WebUI assembly.
    /// </summary>
    internal class WebExUI
    {
    }
}
