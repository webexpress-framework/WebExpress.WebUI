using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a single row within a table control.
    /// </summary>
    public class ControlTableRow : IControlTableRow
    {
        private readonly List<IControlTableCell> _cells = [];
        private readonly List<IControlDropdownItem> _options = [];
        private readonly List<IControlTableRow> _children = [];

        /// <summary>
        /// Gets or sets the unique identifier for the entity.
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// Gets or sets the color scheme used for the row.
        /// </summary>
        public Func<IRenderControlContext, TypeColorTable> Color { get; set; } = _ => TypeColorTable.Default;

        /// <summary>
        /// Gets or sets the expand state of the type, indicating whether it is expanded or collapsed.
        /// </summary>
        public Func<IRenderControlContext, TypeExpandState> ExpandState { get; set; } = _ => TypeExpandState.None;

        /// <summary>
        /// Gets or sets the icon that identifies the row as a whole. It is rendered ahead of
        /// the first cell, which keeps a purely decorative marker out of the column layout.
        /// </summary>
        public Func<IRenderControlContext, IIcon> Icon { get; set; }

        /// <summary>
        /// Returns the values that arrange the row without being shown, such as the id of its
        /// parent for a quickhierarchy or a key for a quickgroup. A quickbar option names them as
        /// its field; a column of the same id is the fallback.
        /// </summary>
        public IDictionary<string, string> Fields { get; } = new Dictionary<string, string>();

        /// <summary>
        /// Gets or sets further CSS classes of the row, separated by spaces, which the table
        /// keeps on the rendered row - a state a stylesheet tells rows apart by.
        /// </summary>
        public Func<IRenderControlContext, string> Class { get; set; }

        /// <summary>
        /// Returns the cells.
        /// </summary>
        public IEnumerable<IControlTableCell> Cells => _cells;

        /// <summary>
        /// Returns the options.
        /// </summary>
        public IEnumerable<IControlDropdownItem> Options => _options;

        /// <summary>
        /// Returns the collection of child rows associated with the current control table row.
        /// </summary>
        public IEnumerable<IControlTableRow> Children => _children;

        /// <summary>
        /// Gets or sets the secondary action, typically triggered by a 
        /// click to open a modal or similar target.
        /// </summary>
        public Func<IRenderControlContext, IAction> PrimaryAction { get; set; }

        /// <summary>
        /// Gets or sets the secondary action, typically triggered by a 
        /// double‑click to open a modal or similar target.
        /// </summary>
        public Func<IRenderControlContext, IAction> SecondaryAction { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        /// <param name="cells">The cells to be added to the row.</param>
        public ControlTableRow(string id = null, params IControlTableCell[] cells)
        {
            _cells.AddRange(cells);
            Id = id;
        }

        /// <summary>
        /// Adds the specified cells to the row.
        /// </summary>
        /// <param name="cells">The cells to be added to the row.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlTableRow Add(params IControlTableCell[] cells)
        {
            _cells.AddRange(cells);

            return this;
        }

        /// <summary>
        /// Adds the specified cells to the row.
        /// </summary>
        /// <param name="cells">The cells to be added to the row.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlTableRow Add(IEnumerable<IControlTableCell> cells)
        {
            _cells.AddRange(cells);

            return this;
        }

        /// <summary>
        /// Adds the specified child rows to the current control table row.
        /// </summary>
        /// <param name="childen">A collection of child rows to add. Cannot be null.</param>
        /// <returns>The current control table row, allowing for method chaining.</returns>
        public IControlTableRow Add(params IControlTableRow[] childen)
        {
            _children.AddRange(childen);

            return this;
        }

        /// <summary>
        /// Adds the specified child rows to the current control table row.
        /// </summary>
        /// <param name="childen">A collection of child rows to add. Cannot be null.</param>
        /// <returns>The current control table row, allowing for method chaining.</returns>
        public IControlTableRow Add(IEnumerable<IControlTableRow> childen)
        {
            _children.AddRange(childen);

            return this;
        }

        /// <summary>
        /// Adds one or more items to the options.
        /// </summary>
        /// <param name="items">The items to add to the options.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlTableRow Add(params IControlDropdownItem[] items)
        {
            _options.AddRange(items);

            return this;
        }

        /// <summary>
        /// Adds one or more items to the options.
        /// </summary>
        /// <param name="items">The items to add to the options.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlTableRow Add(IEnumerable<IControlDropdownItem> items)
        {
            _options.AddRange(items);

            return this;
        }

        /// <summary>
        /// Adds a new separator.
        /// </summary>
        /// <returns>The current instance for method chaining.</returns>
        public IControlTableRow AddSeparator()
        {
            _options.Add(null);

            return this;
        }

        /// <summary>
        /// Adds a new head.
        /// </summary>
        /// <param name="text">The headline text.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlTableRow AddHeader(string text)
        {
            _options.Add(new ControlDropdownItemHeader() { Text = _ => text });

            return this;
        }

        /// <summary>
        /// Removes the specified cell from the row.
        /// </summary>
        /// <param name="cell">The cell to be removed from the row.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlTableRow Remove(IControlTableCell cell)
        {
            _cells.Remove(cell);

            return this;
        }

        /// <summary>
        /// Removes the specified child row from the control table.
        /// </summary>
        /// <param name="child">The child row to remove.</param>
        /// <returns>The current instance of the control table row, allowing for method chaining.</returns>
        public IControlTableRow Remove(IControlTableRow child)
        {
            _children.Remove(child);

            return this;
        }

        /// <summary>
        /// Removes the specified item from the options.
        /// </summary>
        /// <param name="item">The item to remove.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlTableRow Remove(IControlDropdownItem item)
        {
            _options.Remove(item);

            return this;
        }

        /// <summary>
        /// Converts the row to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public virtual IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var expandState = ExpandState?.Invoke(renderContext) ?? TypeExpandState.None;
            var icon = Icon?.Invoke(renderContext);

            var html = new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = string.Join(" ", new[] { "wx-table-row", Class?.Invoke(renderContext)?.Trim() }.Where(x => !string.IsNullOrEmpty(x)))
            }
                .AddUserAttribute("data-color", (Color?.Invoke(renderContext) ?? TypeColorTable.Default).ToClass())
                .AddUserAttribute("data-collapsed", expandState == TypeExpandState.Collapsed ? "true" : null)
                .AddUserAttribute("data-wx-fields", Fields.Count > 0 ? JsonSerializer.Serialize(Fields) : null)
                .AddUserAttribute("data-icon", (icon as Icon)?.Class)
                .AddUserAttribute("data-image", (icon as ImageIcon)?.Uri?.ToString())
                .Add
                (
                    Cells.Select
                    (
                        cell => cell.Render(renderContext, visualTree)
                    )
                )
                .Add
                (
                    Options.Any() ? new HtmlElementTextContentDiv()
                    {
                        Class = "wx-table-options"
                    }
                        .Add
                        (
                            Options.Select
                            (
                                option => option.Render(renderContext, visualTree)
                            )
                        )
                        : null
                )
                .Add
                (
                    Children.Select
                    (
                        child => child.Render(renderContext, visualTree)
                    )
                );

            PrimaryAction?.Invoke(renderContext)?.ApplyUserAttributes(html, TypeAction.Primary);
            SecondaryAction?.Invoke(renderContext)?.ApplyUserAttributes(html, TypeAction.Secondary);

            return html;
        }
    }
}
