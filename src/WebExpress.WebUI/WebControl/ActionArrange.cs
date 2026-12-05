using System.Collections.Generic;
using WebExpress.WebCore.WebHtml;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// The common base of the actions that choose how the records of a quickbar scope are
    /// arranged. Any button or menu item can carry one, so an application can offer a
    /// "group by assignee" shortcut outside the bar and still stay in step with it.
    /// </summary>
    public abstract class ActionArrange : IAction
    {
        /// <summary>
        /// Gets or sets the id of the option the action chooses. The option has to be offered
        /// by a quickbar item of the same scope.
        /// </summary>
        public string Option { get; set; }

        /// <summary>
        /// Returns the facet the action arranges: sort, group or hierarchy.
        /// </summary>
        protected abstract string Facet { get; }

        /// <summary>
        /// Applies the action to the html node.
        /// </summary>
        /// <param name="htmlNode">The html node the action is applied to.</param>
        /// <param name="typeAction">Whether the action is the primary or secondary one.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IAction ApplyUserAttributes(IHtmlNode htmlNode, TypeAction typeAction)
        {
            var prefix = typeAction == TypeAction.Secondary ? "data-wx-secondary-" : "data-wx-primary-";

            htmlNode?.AddUserAttribute(prefix + "action", Facet)
                .AddUserAttribute(prefix + "option", Option);

            foreach (var (name, value) in Attributes())
            {
                htmlNode?.AddUserAttribute(prefix + name, value);
            }

            return this;
        }

        /// <summary>
        /// Returns the action as the client reads it from a JSON island.
        /// </summary>
        /// <returns>The JSON representation of the action.</returns>
        public virtual Dictionary<string, object> ToJson()
        {
            var json = new Dictionary<string, object>
            {
                ["action"] = Facet,
                ["option"] = Option
            };

            foreach (var (name, value) in Attributes())
            {
                if (value is not null)
                {
                    json[name] = value;
                }
            }

            return json;
        }

        /// <summary>
        /// Returns the attributes particular to the facet, beside the option.
        /// </summary>
        /// <returns>The attribute names and values.</returns>
        protected virtual IEnumerable<(string Name, string Value)> Attributes()
        {
            return [];
        }
    }
}
