using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A form input that edits a sequence of blocks graphically, a block editor for users who
    /// should not have to learn a notation: rules of an automation, steps of a process, a recipe.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The consumer declares the types of blocks (<see cref="ControlFormItemInputBlockType"/>):
    /// plain steps with fields and containers with branches, such as a condition with "then",
    /// "else if" and "else" or a loop with its body. The user adds blocks from a palette, fills
    /// their fields, nests them in branches, reorders them by dragging or by buttons, and reads a
    /// collapsed block as a sentence (<see cref="ControlFormItemInputBlockType.Summary"/>).
    /// </para>
    /// <para>
    /// The value is the tree as JSON, submitted through one hidden input:
    /// <c>[{ "type", "fields": { name: value }, "branches": [{ "key", "fields", "blocks": [ … ] }] }]</c>.
    /// The framework gives the tree no meaning; the consumer translates it into whatever it
    /// stores and back. A condition field holds
    /// <c>{ "mode": "rules" | "expression", "match": "all" | "any", "rules": [{ "left", "op", "right" }], "expression" }</c>,
    /// built from the editor's <see cref="Operands"/> and <see cref="Operators"/>, so a condition
    /// a consumer cannot express as rules is still edited, as a free expression.
    /// </para>
    /// </remarks>
    public class ControlFormItemInputBlocks : ControlFormItemInput<ControlFormInputValueString>, IControlFormItemInputBlocks
    {
        private static readonly JsonSerializerOptions _json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        private readonly List<ControlFormItemInputBlockType> _types = [];

        /// <summary>
        /// Gets the types of blocks the editor knows.
        /// </summary>
        public IEnumerable<ControlFormItemInputBlockType> Types => _types;

        /// <summary>
        /// Gets the operands a rule of a condition compares, such as the fields of a record.
        /// </summary>
        public List<ControlFormItemInputBlockOption> Operands { get; } = [];

        /// <summary>
        /// Gets the operators a rule of a condition compares with.
        /// </summary>
        public List<ControlFormItemInputBlockOption> Operators { get; } = [];

        /// <summary>
        /// Gets the values a text field with insertions can place into its text.
        /// </summary>
        public List<ControlFormItemInputBlockOption> Insertions { get; } = [];

        /// <summary>
        /// Gets the keys of the types the top lane takes; empty for every type. A type that only
        /// makes sense inside another block is left out here and named by the branch that takes it
        /// (<see cref="ControlFormItemInputBlockBranch.Accepts"/>).
        /// </summary>
        public List<string> Accepts { get; } = [];

        /// <summary>
        /// Gets or sets the text shown while the sequence holds no block.
        /// </summary>
        public Func<IRenderControlContext, string> Placeholder { get; set; }

        /// <summary>
        /// Gets the operands a rule of a condition compares.
        /// </summary>
        IEnumerable<ControlFormItemInputBlockOption> IControlFormItemInputBlocks.Operands => Operands;

        /// <summary>
        /// Gets the operators a rule of a condition compares with.
        /// </summary>
        IEnumerable<ControlFormItemInputBlockOption> IControlFormItemInputBlocks.Operators => Operators;

        /// <summary>
        /// Gets the values a text field with insertions can place into its text.
        /// </summary>
        IEnumerable<ControlFormItemInputBlockOption> IControlFormItemInputBlocks.Insertions => Insertions;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ControlFormItemInputBlocks()
            : this(DeterministicId.Create())
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The control id.</param>
        /// <param name="types">The types of blocks the editor knows.</param>
        public ControlFormItemInputBlocks(string id, params ControlFormItemInputBlockType[] types)
            : base(id)
        {
            Name = _ => id;
            _types.AddRange(types);
        }

        /// <summary>
        /// Adds types of blocks.
        /// </summary>
        /// <param name="types">The types.</param>
        /// <returns>The control, for chaining.</returns>
        public virtual IControlFormItemInputBlocks Add(params ControlFormItemInputBlockType[] types)
        {
            _types.AddRange(types);

            return this;
        }

        /// <summary>
        /// Adds types of blocks.
        /// </summary>
        /// <param name="types">The types.</param>
        /// <returns>The control, for chaining.</returns>
        public virtual IControlFormItemInputBlocks Add(IEnumerable<ControlFormItemInputBlockType> types)
        {
            _types.AddRange(types);

            return this;
        }

        /// <summary>
        /// Tells whether the control can be the target of its label. The editor is a group of
        /// inputs; the label names the group instead of one element.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <returns>Always <see langword="false"/>.</returns>
        public override bool IsLabelable(IRenderControlFormContext renderContext)
        {
            return false;
        }

        /// <summary>
        /// Converts the control to an HTML representation: a host element carrying the type
        /// definitions, the choices and the value, from which the client script builds the editor.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>An HTML node representing the control.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var value = renderContext.GetValue<ControlFormInputValueString>(this)?.Text;
            var name = Name?.Invoke(renderContext);
            var disabled = Disabled?.Invoke(renderContext) ?? false;
            var classes = new List<string>();
            classes.AddRange(Classes);

            if (disabled)
            {
                classes.Add("disabled");
            }

            string Translate(string key) => string.IsNullOrEmpty(key) ? null : I18N.Translate(renderContext, key);

            object Option(ControlFormItemInputBlockOption x) => new
            {
                value = x.Value,
                text = Translate(x.Text) ?? x.Value,
                group = Translate(x.Group),
                icon = (x.Icon as Icon)?.Class,
                image = (x.Icon as ImageIcon)?.Uri?.ToString(),
                unary = x.Unary ? true : (bool?)null
            };

            object Field(ControlFormItemInputBlockField x) => new
            {
                name = x.Name,
                label = Translate(x.Label),
                kind = x.Kind.ToString().ToLowerInvariant(),
                options = x.Options.Count > 0 ? x.Options.Select(Option).ToList() : null,
                placeholder = Translate(x.Placeholder),
                help = Translate(x.Help),
                required = x.Required ? true : (bool?)null,
                @default = x.Default,
                insertions = x.Insertions ? true : (bool?)null
            };

            var types = _types.Select(x => new
            {
                key = x.Key,
                label = Translate(x.Label) ?? x.Key,
                description = Translate(x.Description),
                category = Translate(x.Category),
                icon = (x.Icon as Icon)?.Class,
                summary = Translate(x.Summary),
                hidden = x.Hidden ? true : (bool?)null,
                fields = x.Fields.Select(Field).ToList(),
                branches = x.Branches.Select(b => new
                {
                    key = b.Key,
                    label = Translate(b.Label),
                    fields = b.Fields.Select(Field).ToList(),
                    repeatable = b.Repeatable ? true : (bool?)null,
                    optional = b.Optional ? true : (bool?)null,
                    accepts = b.Accepts.Count > 0 ? b.Accepts : null
                }).ToList()
            }).ToList();

            return new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-input-blocks", classes),
                Style = GetStyles(renderContext)
            }
                .AddUserAttribute("name", name)
                .AddUserAttribute("data-required", RequiredMark(renderContext))
                .AddUserAttribute("placeholder", Translate(Placeholder?.Invoke(renderContext)))
                .AddUserAttribute("data-types", types.Count > 0 ? JsonSerializer.Serialize(types, _json) : null)
                .AddUserAttribute("data-accepts", Accepts.Count > 0 ? JsonSerializer.Serialize(Accepts, _json) : null)
                .AddUserAttribute("data-operands", Operands.Count > 0 ? JsonSerializer.Serialize(Operands.Select(Option), _json) : null)
                .AddUserAttribute("data-operators", Operators.Count > 0 ? JsonSerializer.Serialize(Operators.Select(Option), _json) : null)
                .AddUserAttribute("data-insertions", Insertions.Count > 0 ? JsonSerializer.Serialize(Insertions.Select(Option), _json) : null)
                .AddUserAttribute("data-value", string.IsNullOrEmpty(value) ? null : value);
        }

        /// <summary>
        /// Creates the value of the control from the submitted text, the tree as JSON.
        /// </summary>
        /// <param name="value">The submitted text.</param>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <returns>The value.</returns>
        protected override ControlFormInputValueString CreateValue(string value, IRenderControlFormContext renderContext)
        {
            return new ControlFormInputValueString(value);
        }
    }
}
