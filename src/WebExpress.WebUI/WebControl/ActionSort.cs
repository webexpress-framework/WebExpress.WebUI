using System.Collections.Generic;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Chooses an order of the quickbar scope. Without a direction, choosing the active order
    /// again reverses it, so one button serves both directions.
    /// </summary>
    public class ActionSort : ActionArrange
    {
        /// <summary>
        /// Gets or sets the direction the action chooses, or null to start with the option's
        /// direction and reverse on every further click.
        /// </summary>
        public TypeSortDirection? Direction { get; set; }

        /// <summary>
        /// Returns the facet the action arranges.
        /// </summary>
        protected override string Facet => "sort";

        /// <summary>
        /// Returns the direction, when one is set.
        /// </summary>
        /// <returns>The attribute names and values.</returns>
        protected override IEnumerable<(string Name, string Value)> Attributes()
        {
            yield return ("dir", Direction?.ToValue());
        }
    }
}
