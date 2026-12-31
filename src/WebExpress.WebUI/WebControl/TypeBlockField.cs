namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// The kinds of input a field of a block offers. The kind decides how the block editor draws
    /// the field and what shape its value takes in the submitted tree, so a consumer that reads
    /// the tree can rely on the shape without inspecting the type definitions again.
    /// </summary>
    public enum TypeBlockField
    {
        /// <summary>
        /// A single line of text; the value is a string.
        /// </summary>
        Text,

        /// <summary>
        /// Several lines of text; the value is a string.
        /// </summary>
        Multiline,

        /// <summary>
        /// One of the declared options; the value is the option's value.
        /// </summary>
        Select,

        /// <summary>
        /// A number; the value is a string so that an unfinished entry is not lost.
        /// </summary>
        Number,

        /// <summary>
        /// A switch; the value is a boolean.
        /// </summary>
        Switch,

        /// <summary>
        /// A condition assembled from rules of operand, operator and value, or written as a free
        /// expression; the value is an object { mode, match, rules, expression }.
        /// </summary>
        Condition
    }
}
