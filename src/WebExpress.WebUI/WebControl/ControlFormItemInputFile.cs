using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebUI.Internationalization;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A form input that lets the user select one or more files to upload.
    /// </summary>
    public class ControlFormItemInputFile : ControlFormItemInput<ControlFormInputValueFile>
    {
        private readonly List<string> _acceptFile = [];

        /// <summary>
        /// Gets or sets the description.
        /// </summary>
        public Func<IRenderControlContext, string> Description { get; set; }

        /// <summary>
        /// Gets or sets a placeholder text.
        /// </summary>
        public Func<IRenderControlContext, string> Placeholder { get; set; }

        /// <summary>
        /// Gets or sets the accepted files.
        /// </summary>
        /// <remarks>
        /// The browser only filters its file dialog by them, so a submitted file is checked against
        /// them again. Name and type are what the client claims: an application that processes the
        /// content still has to check the content itself.
        /// </remarks>
        public IEnumerable<string> AcceptFile => _acceptFile;

        /// <summary>
        /// Gets or sets the largest file, in bytes, the input takes; unset, only the limit of the
        /// whole request applies (<c>WebExpress:Kestrel:MaxRequestBodySize</c>), which serves
        /// every form of the server and is therefore too generous for most of them.
        /// </summary>
        public Func<IRenderControlContext, long?> MaxFileSize { get; set; }

        /// <summary>
        /// Gets or sets where the accepted files come from, for a control that wraps this input
        /// and takes them in another form.
        /// </summary>
        internal Func<IRenderControlContext, IEnumerable<string>> AcceptSource { get; set; }

        /// <summary>
        /// Initializes a new instance of the class with an automatically assigned ID.
        /// </summary>
        public ControlFormItemInputFile()
            : this(DeterministicId.Create())
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ControlFormItemInputFile(string id)
            : base(!string.IsNullOrWhiteSpace(id) ? id : "file")
        {
            Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.Two, PropertySpacing.Space.None, PropertySpacing.Space.None);
        }

        /// <summary>
        /// Adds one or more accepted file types to the control.
        /// </summary>
        public void AddAcceptFile(params string[] controls)
        {
            _acceptFile.AddRange(controls);
        }

        /// <summary>
        /// Removes an accepted file type from the control.
        /// </summary>
        public void RemoveAcceptFile(string control)
        {
            _acceptFile.Remove(control);
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var value = renderContext.GetValue<ControlFormInputValueString>(this)?.Text;
            var name = Name?.Invoke(renderContext);
            var role = Role?.Invoke(renderContext);
            var placeholder = Placeholder?.Invoke(renderContext);

            var html = new HtmlElementFieldInput()
            {
                Id = Id,
                Value = value,
                Name = name,
                Type = "file",
                Class = Css.Concatenate("form-control", GetClasses(renderContext)),
                Style = GetStyles(renderContext),
                Role = role,
                Placeholder = placeholder
            };

            html.AddUserAttribute("accept", string.Join(",", AcceptFile));

            return html;
        }

        /// <summary>
        /// Checks the submitted file against the accepted types and the largest size, ahead of the
        /// handlers of the page: a file that is refused here never reaches them.
        /// </summary>
        /// <param name="renderContext">The context in which the inputs are validated.</param>
        /// <returns>The problems found.</returns>
        public override IEnumerable<ValidationResult> Validate(IRenderControlFormContext renderContext)
        {
            var refusal = Disabled?.Invoke(renderContext) ?? false
                ? null
                : GetRefusal(renderContext);

            return refusal is null
                ? base.Validate(renderContext)
                : [new ValidationResult(TypeInputValidity.Error, refusal)];
        }

        /// <summary>
        /// Tells why the submitted file is not taken.
        /// </summary>
        /// <param name="renderContext">The context in which the inputs are validated.</param>
        /// <returns>The reason, or null when the file is taken or none was submitted.</returns>
        private string GetRefusal(IRenderControlFormContext renderContext)
        {
            if (renderContext?.Request?.GetParameter(Name?.Invoke(renderContext)) is not ParameterFile file)
            {
                return null;
            }

            if (!IsAccepted(file.Value, file.ContentType, AcceptSource?.Invoke(renderContext) ?? AcceptFile))
            {
                return I18N.Translate(renderContext, "webexpress.webui:form.inputfile.validation.type");
            }

            if (MaxFileSize?.Invoke(renderContext) is { } limit && file.Data?.LongLength > limit)
            {
                var size = string.Format(new FileSizeFormatProvider() { Culture = renderContext.Request.Culture }, "{0:fs}", limit);

                return I18N.Translate(renderContext, "webexpress.webui:form.inputfile.validation.size", size);
            }

            return null;
        }

        /// <summary>
        /// Checks a file against a list in the form of the html accept attribute.
        /// </summary>
        /// <remarks>
        /// A known extension decides over the declared type, because the file is stored and served
        /// under its name: "setup.exe" sent as image/png is not an image. The declared type counts
        /// for names that say nothing.
        /// </remarks>
        /// <param name="name">The file name.</param>
        /// <param name="contentType">The type the client declared.</param>
        /// <param name="accept">The accepted extensions and media types; an empty list takes everything.</param>
        /// <returns>True when the file is accepted.</returns>
        internal static bool IsAccepted(string name, string contentType, IEnumerable<string> accept)
        {
            var rules = (accept ?? [])
                .SelectMany(x => (x ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                .ToList();

            if (rules.Count == 0)
            {
                return true;
            }

            var known = ContentTypeExtensions.ToContentType(System.IO.Path.GetExtension(name));
            var types = known == ContentType.Unknown
                ? [contentType]
                : ContentTypeExtensions.ToContentTypeFromMime(contentType) == known
                    ? new[] { known.GetMimeType(), contentType }
                    : [known.GetMimeType()];

            return rules.Any(rule => rule is "*" or "*/*"
                || (rule.StartsWith('.')
                    ? name?.EndsWith(rule, StringComparison.OrdinalIgnoreCase) ?? false
                    : types.Any(type => rule.EndsWith("/*", StringComparison.Ordinal)
                        ? type?.StartsWith(rule[..^1], StringComparison.OrdinalIgnoreCase) ?? false
                        : string.Equals(type, rule, StringComparison.OrdinalIgnoreCase))));
        }

        /// <summary>
        /// Gets the i18n key of the message the required rule reports.
        /// </summary>
        protected override string RequiredMessage => "webexpress.webui:form.inputfile.validation.required";

        /// <summary>
        /// Creates an value from the specified string representation.
        /// </summary>
        /// <param name="value">
        /// The string representation of the value to be parsed and stored.
        /// </param>
        /// <param name="renderContext">
        /// The context in which the control is rendered.
        /// </param>
        /// <returns>
        /// A instance representing the parsed value, or an instance with a default 
        /// value if parsing fails.
        /// </returns>
        protected override ControlFormInputValueFile CreateValue(string value, IRenderControlFormContext renderContext)
        {
            var name = Name?.Invoke(renderContext);
            var file = renderContext?.Request?.GetParameter(name) as ParameterFile;

            return new ControlFormInputValueFile(value)
            {
                ContentType = ContentTypeExtensions.ToContentTypeFromMime(file?.ContentType),
                Data = file?.Data
            };
        }
    }
}
