using System.Collections.Generic;
using WebExpress.WebCore.WebHtml;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Marks a data control as driven by a quickbar. The bar owns which records are visible,
    /// in which order, in which groups and in which hierarchy; the bind only declares that the
    /// control follows the bar of its scope, so the bar stays reusable and knows no reader.
    /// </summary>
    public class BindQuickbar : IBind
    {
        /// <summary>
        /// Gets or sets the scope of the quickbar driving this control. Two bars on one page
        /// keep apart by their scope; an empty scope follows the document-wide bar.
        /// </summary>
        public string Scope { get; set; }

        /// <summary>
        /// Returns the binding name.
        /// </summary>
        public string Name => "quickbar";

        /// <summary>
        /// Applies user-defined attributes to the specified HTML node.
        /// </summary>
        /// <param name="htmlNode">
        /// The HTML node to which user attributes will be applied. Cannot be null.
        /// </param>
        /// <returns>The current instance for method chaining.</returns>
        public IBind ApplyUserAttributes(IHtmlNode htmlNode)
        {
            htmlNode?.AddUserAttribute("data-wx-bind", Name)
                .AddUserAttribute("data-wx-quickbar-scope", Scope);

            return this;
        }

        /// <summary>
        /// Returns the binding as the client reads it from a JSON island - the same
        /// facts the attributes carry, keyed by the names the attributes use.
        /// </summary>
        /// <returns>The JSON representation of the binding.</returns>
        public virtual Dictionary<string, object> ToJson()
        {
            var binding = new Dictionary<string, object>
            {
                ["bind"] = Name
            };

            if (!string.IsNullOrEmpty(Scope))
            {
                binding["scope"] = Scope;
            }

            return binding;
        }
    }
}
