using System;
using System.IO;
using System.Text;
using WebExpress.WebCore;
using WebExpress.WebCore.WebMessage;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// Lets the resource that serves a file also answer its preview: the file preview dialog
    /// asks the address of a document with <c>preview=true</c>.
    /// </summary>
    /// <remarks>
    /// The resource stays the only way to the file, so whatever it checks before it hands the
    /// file out holds for the preview as well. It asks <see cref="IsRequested"/> once it has
    /// found and authorized the file, and answers <see cref="Create"/>.
    /// </remarks>
    public static class FilePreviewResponse
    {
        /// <summary>
        /// Determines whether the request asks for the preview of a file.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><see langword="true"/> with <c>preview=true</c>.</returns>
        public static bool IsRequested(IRequest request)
        {
            return request?.GetParameter("preview")?.Value == "true";
        }

        /// <summary>
        /// Answers the preview of a file: a workbook as the JSON of the spreadsheet control, a
        /// document as a page, and a PDF as it is, shown in place. Regional dates of a workbook are
        /// written in the culture of the current request.
        /// </summary>
        /// <param name="fileName">The file name, whose ending names the format.</param>
        /// <param name="content">The file.</param>
        /// <returns>The preview; not found for a format without one, payload too large
        /// above <see cref="FilePreview.MaxBytes"/>, bad request for a file that cannot be read.</returns>
        public static IResponse Create(string fileName, byte[] content)
        {
            // the signature decides, not the name: nothing else is ever shown under this type
            var pdf = content.AsSpan().StartsWith("%PDF-"u8);

            var workbook = !pdf && FilePreview.IsWorkbook(fileName);

            if (content is null || !pdf && !workbook && !FilePreview.IsDocument(fileName))
            {
                return new ResponseNotFound();
            }

            if (!pdf && content.Length > FilePreview.MaxBytes)
            {
                return new ResponsePayloadTooLarge();
            }

            byte[] data;

            try
            {
                data = pdf ? content
                    : workbook ? Encoding.UTF8.GetBytes(FilePreview.ReadWorkbook(fileName, content, WebEx.CurrentRequest?.Culture).ToJson())
                    : Encoding.UTF8.GetBytes(FilePreview.Render(fileName, content));
            }
            catch (InvalidDataException)
            {
                return new ResponseBadRequest();
            }

            var response = new ResponseOK { Content = data };
            response.Header.ContentLength = data.Length;
            response.Header.ContentType = pdf ? "application/pdf" : workbook ? "application/json" : "application/xhtml+xml; charset=utf-8";
            response.Header.ContentDisposition = "inline";

            // for a PDF the dialog asks first and then lets its frame load the same address
            response.Header.CacheControl = "private, max-age=60";

            return response;
        }
    }
}
