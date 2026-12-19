using System.Collections.Generic;
using WebExpress.WebCore.WebHtml;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// An action that applies the current filter criteria to a list or table, so only matching rows are shown.
    /// </summary>
    public class ActionFilter : IAction
    {
        /// <summary>
        /// Gets or sets the group name associated with the current instance.
        /// </summary>
        public string Group { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the operation should be performed exclusively.
        /// </summary>
        public bool Exclusive { get; set; }

        /// <summary>
        /// Gets or sets the field a control holding its rows or items itself compares: a field
        /// of the row (<c>ControlTableRow.Fields</c>) or a column. Together with
        /// <see cref="Value"/> it is the condition of the filter; a filter without it is
        /// evaluated by the server a data control sends the active filters to.
        /// </summary>
        public string Field { get; set; }

        /// <summary>
        /// Gets or sets the value the <see cref="Field"/> of an admitted row carries. Filters of
        /// one group are alternatives, filters of different groups narrow each other.
        /// </summary>
        public string Value { get; set; }

        /// <summary>
        /// Initializes a new instance of the class with the specified identifier.
        /// </summary>
        public ActionFilter()
        {
        }

        /// <summary>
        /// Applies user-defined attributes to the specified HTML node.
        /// </summary>
        /// <param name="htmlNode">
        /// The HTML node to which user attributes will be applied. Cannot be null.
        /// </param>
        /// <param name="typeAction">
        /// The type of action being applied, which may influence how attributes are applied.
        /// </param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IAction ApplyUserAttributes(IHtmlNode htmlNode, TypeAction typeAction)
        {
            switch (typeAction)
            {
                case TypeAction.Secondary:
                    htmlNode?.AddUserAttribute("data-wx-secondary-action", "filter");
                    htmlNode?.AddUserAttribute("data-wx-secondary-group", Group);
                    htmlNode?.AddUserAttribute("data-wx-secondary-exclusive", Exclusive ? "true" : null);
                    htmlNode?.AddUserAttribute("data-wx-secondary-field", Field);
                    htmlNode?.AddUserAttribute("data-wx-secondary-value", Field is not null ? Value : null);
                    break;
                default:
                    htmlNode?.AddUserAttribute("data-wx-primary-action", "filter");
                    htmlNode?.AddUserAttribute("data-wx-primary-group", Group);
                    htmlNode?.AddUserAttribute("data-wx-primary-exclusive", Exclusive ? "true" : null);
                    htmlNode?.AddUserAttribute("data-wx-primary-field", Field);
                    htmlNode?.AddUserAttribute("data-wx-primary-value", Field is not null ? Value : null);
                    break;
            }

            return this;
        }

        /// <summary>
        /// Returns a string that represents the value of the property.
        /// </summary>
        /// <returns>A string that contains the value of the property.</returns>
        public virtual Dictionary<string, object> ToJson()
        {
            var dict = new Dictionary<string, object>
            {
                ["action"] = "filter",
                ["group"] = Group
            };

            if (Exclusive)
            {
                dict["exclusive"] = true;
            }

            if (!string.IsNullOrEmpty(Field))
            {
                dict["field"] = Field;
                dict["value"] = Value;
            }

            return dict;
        }
    }
}
