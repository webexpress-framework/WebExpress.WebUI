using System;
using System.Collections.Generic;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A form input that edits a sequence of blocks graphically: steps, containers with branches
    /// and conditions assembled from rules, for users who should not have to learn a notation.
    /// </summary>
    public interface IControlFormItemInputBlocks : IControlFormItemInput<ControlFormInputValueString>
    {
        /// <summary>
        /// Gets the types of blocks the editor knows.
        /// </summary>
        IEnumerable<ControlFormItemInputBlockType> Types { get; }

        /// <summary>
        /// Gets the operands a rule of a condition compares, such as the fields of a record.
        /// </summary>
        IEnumerable<ControlFormItemInputBlockOption> Operands { get; }

        /// <summary>
        /// Gets the operators a rule of a condition compares with.
        /// </summary>
        IEnumerable<ControlFormItemInputBlockOption> Operators { get; }

        /// <summary>
        /// Gets the values a text field with insertions can place into its text.
        /// </summary>
        IEnumerable<ControlFormItemInputBlockOption> Insertions { get; }

        /// <summary>
        /// Gets the text shown while the sequence holds no block.
        /// </summary>
        Func<IRenderControlContext, string> Placeholder { get; }

        /// <summary>
        /// Adds types of blocks.
        /// </summary>
        /// <param name="types">The types.</param>
        /// <returns>The control, for chaining.</returns>
        IControlFormItemInputBlocks Add(params ControlFormItemInputBlockType[] types);
    }
}
