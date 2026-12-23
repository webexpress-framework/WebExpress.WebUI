using System.Collections.Generic;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A branch of a container block: a lane that holds blocks of its own, such as the "then" and
    /// the "else" of a condition or the body of a loop. A block's branches are kept in the order
    /// they are declared, so a repeatable branch ("else if") always stands before the branches
    /// declared after it ("else").
    /// </summary>
    public class ControlFormItemInputBlockBranch
    {
        /// <summary>
        /// Gets or sets the key that identifies the branch within its block.
        /// </summary>
        public string Key { get; set; }

        /// <summary>
        /// Gets or sets the label the lane is headed by.
        /// </summary>
        public string Label { get; set; }

        /// <summary>
        /// Gets the fields of the branch, drawn in the lane's head, such as the condition of an
        /// "else if".
        /// </summary>
        public List<ControlFormItemInputBlockField> Fields { get; } = [];

        /// <summary>
        /// Gets or sets whether the branch may occur several times.
        /// </summary>
        public bool Repeatable { get; set; }

        /// <summary>
        /// Gets or sets whether the branch may be left out; a new block starts without it and the
        /// user adds it. A branch that is neither optional nor repeatable occurs exactly once.
        /// </summary>
        public bool Optional { get; set; }

        /// <summary>
        /// Gets the keys of the types the lane takes; empty for every type. The palette offers no
        /// other, and no other is dropped there.
        /// </summary>
        public List<string> Accepts { get; } = [];

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ControlFormItemInputBlockBranch()
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="key">The key that identifies the branch.</param>
        /// <param name="label">The label the lane is headed by.</param>
        public ControlFormItemInputBlockBranch(string key, string label)
        {
            Key = key;
            Label = label;
        }
    }
}
