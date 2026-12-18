namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A relationship read from a package: how one part refers to another or to an address
    /// outside the package.
    /// </summary>
    /// <param name="Id">The id the source part refers to it by.</param>
    /// <param name="Type">The type, a URI whose last segment names the kind of target.</param>
    /// <param name="Target">The package path of an internal target, or the address of an external one.</param>
    /// <param name="External">Whether the target lies outside the package, such as a hyperlink.</param>
    internal sealed record XlsxRelationship(string Id, string Type, string Target, bool External);
}
