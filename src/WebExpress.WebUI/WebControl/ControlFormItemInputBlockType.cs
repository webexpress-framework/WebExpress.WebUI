using System.Collections.Generic;
using WebExpress.WebCore.WebIcon;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A kind of block the editor offers in its palette: an action to perform, a condition with
    /// branches, a loop. The type defines how a block looks and what it is configured by; the
    /// meaning of a block is the consumer's, which reads the submitted tree by the type keys.
    /// </summary>
    public class ControlFormItemInputBlockType
    {
        /// <summary>
        /// Gets or sets the key the blocks of the type carry in the tree.
        /// </summary>
        public string Key { get; set; }

        /// <summary>
        /// Gets or sets the label of the type, shown in the palette and on every block.
        /// </summary>
        public string Label { get; set; }

        /// <summary>
        /// Gets or sets a sentence telling a user what the block does, shown in the palette.
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Gets or sets the category the palette lists the type under.
        /// </summary>
        public string Category { get; set; }

        /// <summary>
        /// Gets or sets the icon of the type.
        /// </summary>
        public IIcon Icon { get; set; }

        /// <summary>
        /// Gets or sets the line a collapsed block shows next to its label, with the values of its
        /// fields in braces, such as "{to}: {subject}"; a block reads as a sentence without being
        /// opened.
        /// </summary>
        public string Summary { get; set; }

        /// <summary>
        /// Gets the fields that configure a block of the type.
        /// </summary>
        public List<ControlFormItemInputBlockField> Fields { get; } = [];

        /// <summary>
        /// Gets the branches of a container block; a type without branches is a plain step.
        /// </summary>
        public List<ControlFormItemInputBlockBranch> Branches { get; } = [];

        /// <summary>
        /// Gets or sets whether the palette leaves the type out: blocks of it can still be shown
        /// and edited, such as a step a consumer could not read into a structured block.
        /// </summary>
        public bool Hidden { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ControlFormItemInputBlockType()
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="key">The key the blocks of the type carry.</param>
        /// <param name="label">The label of the type.</param>
        public ControlFormItemInputBlockType(string key, string label)
        {
            Key = key;
            Label = label;
        }
    }
}
