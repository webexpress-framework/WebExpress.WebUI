using WebExpress.WebCore.WebIcon;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A choice the block editor offers: an option of a select field, an operand or an operator
    /// of a condition, or a value a text field can insert. One shape serves all of them because
    /// each is a value the tree stores and a text the user reads, optionally grouped.
    /// </summary>
    public class ControlFormItemInputBlockOption
    {
        /// <summary>
        /// Gets or sets the value stored in the tree, or inserted into a text field.
        /// </summary>
        public string Value { get; set; }

        /// <summary>
        /// Gets or sets the text shown to the user, an internationalization key or plain text.
        /// </summary>
        public string Text { get; set; }

        /// <summary>
        /// Gets or sets the group the choice is listed under, an internationalization key or
        /// plain text; choices without a group are listed first.
        /// </summary>
        public string Group { get; set; }

        /// <summary>
        /// Gets or sets the icon the option of a select field is shown with; an
        /// <see cref="WebIcon.ImageIcon"/> shows its picture, such as the portrait of an account.
        /// Ignored for other choices.
        /// </summary>
        public IIcon Icon { get; set; }

        /// <summary>
        /// Gets or sets whether an operator takes no value on its right side, such as "is empty";
        /// the editor then hides the value input of the rule. Ignored for other choices.
        /// </summary>
        public bool Unary { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ControlFormItemInputBlockOption()
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="value">The value stored in the tree.</param>
        /// <param name="text">The text shown to the user.</param>
        /// <param name="group">The group the choice is listed under.</param>
        public ControlFormItemInputBlockOption(string value, string text, string group = null)
        {
            Value = value;
            Text = text;
            Group = group;
        }
    }
}
