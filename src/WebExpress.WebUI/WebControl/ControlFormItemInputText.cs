using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebEditor;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a text box input form item control.
    /// </summary>
    public class ControlFormItemInputText : ControlFormItemInput<ControlFormInputValueString>
    {
        /// <summary>
        /// Determines whether it is a multi-line text box.
        /// </summary>
        public Func<IRenderControlContext, TypeEditTextFormat> Format { get; set; }

        /// <summary>
        /// Gets or sets the description.
        /// </summary>
        public Func<IRenderControlContext, string> Description { get; set; }

        /// <summary>
        /// Gets or sets a placeholder text.
        /// </summary>
        public Func<IRenderControlContext, string> Placeholder { get; set; }

        /// <summary>
        /// Gets or sets the minimum length.
        /// </summary>
        public Func<IRenderControlContext, uint?> MinLength { get; set; }

        /// <summary>
        /// Gets or sets the maximum length.
        /// </summary>
        public Func<IRenderControlContext, uint?> MaxLength { get; set; }

        /// <summary>
        /// Gets or sets a search pattern that checks the content.
        /// </summary>
        public Func<IRenderControlContext, string> Pattern { get; set; }

        /// <summary>
        /// Gets or sets the height of the text field (for Multiline and WYSIWYG).
        /// </summary>
        public Func<IRenderControlContext, uint?> Rows { get; set; } = _ => 8;

        /// <summary>
        /// Gets or sets whether the rich-text surface takes the height its dialog or page has
        /// left over instead of the fixed box a field among many fields gets.
        /// </summary>
        /// <remarks>
        /// This is for the form whose text <i>is</i> the work - an article, a page, a post -
        /// where everything that is not the writing area is overhead. It applies to
        /// <see cref="TypeEditTextFormat.Wysiwyg"/> only; the other formats size themselves
        /// from <see cref="Rows"/>.
        /// <para>
        /// The height is a viewport calculation rather than a share of the parent, because a
        /// form has no height to share: inside a modal the form element is laid out as
        /// <c>display: contents</c>, so a percentage resolves to auto the whole way down. How
        /// much stands above and below the surface is the caller's to know, so the amount is
        /// subtracted through the <c>--wx-editor-fill-offset</c> custom property, which
        /// defaults to the chrome of a full-screen dialog.
        /// </para>
        /// </remarks>
        public Func<IRenderControlContext, bool> Fill { get; set; }

        /// <summary>
        /// Gets or sets the endpoint images are uploaded to.
        /// </summary>
        /// <remarks>
        /// A document only holds image addresses, so the editor uploads pasted and dropped images
        /// here and inserts them at the uri the endpoint answers with. A page that uploads - such
        /// as the one WebApp adds to the image dialog - is offered only to an editor that names
        /// this endpoint. Applies to <see cref="TypeEditTextFormat.Wysiwyg"/> only.
        /// </remarks>
        public Func<IRenderControlContext, IUri> ImageUploadUri { get; set; }

        /// <summary>
        /// Gets or sets the endpoint that lists the images an image page of another module offers.
        /// </summary>
        /// <remarks>
        /// Applies to <see cref="TypeEditTextFormat.Wysiwyg"/> only.
        /// </remarks>
        public Func<IRenderControlContext, IUri> ImageLibraryUri { get; set; }

        /// <summary>
        /// Gets or sets the endpoint that lists the link targets a link page of another module offers.
        /// </summary>
        /// <remarks>
        /// Applies to <see cref="TypeEditTextFormat.Wysiwyg"/> only.
        /// </remarks>
        public Func<IRenderControlContext, IUri> LinkLibraryUri { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ControlFormItemInputText()
            : this(DeterministicId.Create())
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ControlFormItemInputText(string id)
            : base(id)
        {
            Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.Two, PropertySpacing.Space.None, PropertySpacing.Space.None);
        }

        /// <summary>
        /// Initializes the form element.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        public override void Initialize(IRenderControlFormContext renderContext)
        {
            base.Initialize(renderContext);
        }

        /// <summary>
        /// Determines whether a label element may point at the field. Only the rich-text format keeps its
        /// id on a host div; the other formats render a native input or text area.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <returns>True if a label element may point at the field.</returns>
        public override bool IsLabelable(IRenderControlFormContext renderContext)
        {
            return (Format?.Invoke(renderContext) ?? TypeEditTextFormat.Default) != TypeEditTextFormat.Wysiwyg;
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var id = Id;
            var value = renderContext.GetValue<ControlFormInputValueString>(this);
            var name = Name?.Invoke(renderContext);
            var disabled = Disabled?.Invoke(renderContext) ?? false;
            var required = Required?.Invoke(renderContext) ?? false;
            var format = Format?.Invoke(renderContext) ?? TypeEditTextFormat.Default;
            var placeholder = Placeholder?.Invoke(renderContext);
            var pattern = Pattern?.Invoke(renderContext);
            var rows = Rows?.Invoke(renderContext);
            var fill = Fill?.Invoke(renderContext) ?? false;
            var minLength = MinLength?.Invoke(renderContext);
            var maxLength = MaxLength?.Invoke(renderContext);
            var role = Role?.Invoke(renderContext);

            var classes = new List<string>(Classes)
            {
                "form-control"
            };

            if (disabled)
            {
                classes.Add("disabled");
            }

            return format switch
            {
                TypeEditTextFormat.Multiline => new HtmlElementFormTextarea()
                {
                    Id = Id,
                    Value = value?.Text,
                    Name = name,
                    Class = string.Join(" ", classes.Where(x => !string.IsNullOrWhiteSpace(x))),
                    Style = string.Join("; ", Styles.Where(x => !string.IsNullOrWhiteSpace(x))),
                    Role = role,
                    Placeholder = I18N.Translate(renderContext, placeholder),
                    Rows = rows?.ToString()
                },
                TypeEditTextFormat.Wysiwyg => new HtmlElementTextContentDiv()
                {
                    Id = id,
                    Class = Css.Concatenate("wx-webui-editor", classes),
                    Style = GetStyles(renderContext),
                    Role = role,
                }
                    .AddUserAttribute("name", name)
                    .AddUserAttribute("value", value?.Text)
                    .AddUserAttribute("data-disabled", disabled ? "true" : null)
                    .AddUserAttribute("aria-disabled", disabled ? "true" : null)
                    .AddUserAttribute("data-fill", fill ? "true" : null)
                    .AddUserAttribute("data-image-upload-uri", ImageUploadUri?.Invoke(renderContext)?.ToString())
                    .AddUserAttribute("data-image-library-uri", ImageLibraryUri?.Invoke(renderContext)?.ToString())
                    .AddUserAttribute("data-link-library-uri", LinkLibraryUri?.Invoke(renderContext)?.ToString()),
                _ => new HtmlElementFieldInput()
                {
                    Id = Id,
                    Value = value?.Text,
                    Name = name,
                    MinLength = minLength?.ToString(),
                    MaxLength = maxLength?.ToString(),
                    Required = required,
                    Pattern = pattern,
                    Type = "text",
                    Disabled = disabled,
                    Class = string.Join(" ", classes.Where(x => !string.IsNullOrWhiteSpace(x))),
                    Style = string.Join("; ", Styles.Where(x => !string.IsNullOrWhiteSpace(x))),
                    Role = role,
                    Placeholder = I18N.Translate(renderContext.Request?.Culture, placeholder)
                },
            };
        }

        /// <summary>
        /// Gets the i18n key of the message the required rule reports.
        /// </summary>
        protected override string RequiredMessage => "webexpress.webui:form.inputtextbox.validation.required";

        /// <summary>
        /// Determines whether the text is missing. A rich text counts by what it shows rather than
        /// by the state it is stored in, which is never blank; a state that cannot be read is no
        /// missing value but an invalid one, which the validation reports on its own.
        /// </summary>
        /// <param name="value">The submitted value.</param>
        /// <param name="renderContext">The context in which the inputs are validated.</param>
        /// <returns>True when no text was entered.</returns>
        protected override bool IsEmpty(ControlFormInputValueString value, IRenderControlFormContext renderContext)
        {
            var text = value?.Text;

            if ((Format?.Invoke(renderContext) ?? TypeEditTextFormat.Default) == TypeEditTextFormat.Wysiwyg && EditorState.IsState(text))
            {
                try
                {
                    text = EditorState.ValidationText(text);
                }
                catch (System.Text.Json.JsonException)
                {
                    return false;
                }
            }

            return string.IsNullOrWhiteSpace(text);
        }

        /// <summary>
        /// Validates the input elements within a form for correctness of the data.
        /// </summary>
        /// <param name="renderContext">The context in which the inputs are validated, containing form data and state.</param>
        /// <returns>A collection of <see cref="ValidationResult"/> objects representing the validation
        /// results for each input element. Each result indicates whether the input is valid or contains errors.
        /// </returns>
        public override IEnumerable<ValidationResult> Validate(IRenderControlFormContext renderContext)
        {
            var validationResults = new List<ValidationResult>(base.Validate(renderContext));
            var value = renderContext.GetValue<ControlFormInputValueString>(this)?.Text;
            var disabled = Disabled?.Invoke(renderContext) ?? false;
            var minLength = MinLength?.Invoke(renderContext);
            var maxLength = MaxLength?.Invoke(renderContext);

            if (disabled)
            {
                return [];
            }

            // the base has reported the missing value already
            if (IsMissing(renderContext))
            {
                return validationResults;
            }

            if ((Format?.Invoke(renderContext) ?? TypeEditTextFormat.Default) == TypeEditTextFormat.Wysiwyg && value?.TrimStart().StartsWith('{') == true)
            {
                try
                {
                    value = EditorState.ValidationText(value);
                }
                catch (System.Text.Json.JsonException)
                {
                    validationResults.Add(new ValidationResult(TypeInputValidity.Error, "webexpress.webui:editor.state.invalid"));
                    return validationResults;
                }
            }

            if (value is not null && minLength > value.Length)
            {
                validationResults.AddRange(new ValidationResult(TypeInputValidity.Error, string.Format(I18N.Translate(renderContext.Request?.Culture, "webexpress.webui:form.inputtextbox.validation.min"), minLength)));
            }

            if (value is not null && maxLength < value.Length)
            {
                validationResults.AddRange(new ValidationResult(TypeInputValidity.Error, string.Format(I18N.Translate(renderContext.Request?.Culture, "webexpress.webui:form.inputtextbox.validation.max"), maxLength)));
            }

            return validationResults;
        }

        /// <summary>
        /// Creates an value from the specified string representation.
        /// </summary>
        /// <param name="value">
        /// The string representation of the value to be converted. Cannot be null.
        /// </param>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <returns>
        /// The value created from the specified string representation.
        /// </returns>
        protected override ControlFormInputValueString CreateValue(string value, IRenderControlFormContext renderContext)
        {
            return new ControlFormInputValueString(value);
        }
    }
}
