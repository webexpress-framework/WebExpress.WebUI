using System.Collections.Generic;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A field of a block or of a branch: what a user fills in to configure it. Texts are
    /// internationalization keys or plain text and are translated when the editor is rendered.
    /// </summary>
    public class ControlFormItemInputBlockField
    {
        /// <summary>
        /// Gets or sets the name under which the value is stored in the block's fields.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets the label of the field.
        /// </summary>
        public string Label { get; set; }

        /// <summary>
        /// Gets or sets the kind of input the field offers.
        /// </summary>
        public TypeBlockField Kind { get; set; } = TypeBlockField.Text;

        /// <summary>
        /// Gets the options of a select field.
        /// </summary>
        public List<ControlFormItemInputBlockOption> Options { get; } = [];

        /// <summary>
        /// Gets or sets the placeholder of a text, multiline or number field.
        /// </summary>
        public string Placeholder { get; set; }

        /// <summary>
        /// Gets or sets the help text shown below the field.
        /// </summary>
        public string Help { get; set; }

        /// <summary>
        /// Gets or sets whether the field must be filled; the editor marks a block whose required
        /// field is empty, so an incomplete block is visible before the form is submitted.
        /// </summary>
        public bool Required { get; set; }

        /// <summary>
        /// Gets or sets the value a new block starts with.
        /// </summary>
        public string Default { get; set; }

        /// <summary>
        /// Gets or sets whether a text or multiline field offers the editor's insertions, the
        /// values a consumer lets users place into a text without knowing their notation.
        /// </summary>
        public bool Insertions { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ControlFormItemInputBlockField()
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The name under which the value is stored.</param>
        /// <param name="label">The label of the field.</param>
        /// <param name="kind">The kind of input the field offers.</param>
        public ControlFormItemInputBlockField(string name, string label, TypeBlockField kind = TypeBlockField.Text)
        {
            Name = name;
            Label = label;
            Kind = kind;
        }
    }
}
