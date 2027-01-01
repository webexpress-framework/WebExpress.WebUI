![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# File preview

A click on a picture or a linked document of a text in the reading view (`.wx-content`) opens it in
a dialog. Two buttons beside the stage, and the arrow keys, page through everything previewable in
that text. It is loaded with WebUI; a page needs no configuration.

In the editor (`.wx-editor-content`) nothing opens the preview: a click selects the picture or
places the caret in the link, and the bubble menu offers its settings.

|Type |Endings                                       |Shown as
|-----|----------------------------------------------|--------------------------------------------
|image|png, jpg, jpeg, jfif, gif, bmp, svg, webp, avif|the picture
|pdf  |pdf                                           |the browser's PDF viewer in a frame
|csv  |csv, tsv                                      |spreadsheet, read-only; the values stay the texts of the file, tsv is split at tabs only
|docx |docx                                          |its sheets, as Word lays them out
|xlsx |xlsx, xlsm                                    |spreadsheet, read-only: the visible sheets with their formats
|pptx |pptx                                          |its slides, as PowerPoint shows them

The server prepares these formats in `WebExpress.WebUI.WebPreview.FilePreview`; no office
installation is needed. Files above 25 MB are not prepared.

- **CSV and XLSX** become a workbook, which the dialog shows in the
  [spreadsheet control](spreadsheet.md) without toolbar and without editing. Selecting, copying,
  searching, zooming and the sheet tabs work. A formula is replaced by the result stored in the
  file, so the numbers are those the file was saved with; only a formula without a stored result
  is calculated by the control. Hidden sheets are left out. A file of more than a million cells
  is refused rather than cut.
- **DOCX and PPTX** become one page without scripts, its pictures inside, rendered by
  `WebDocx.DocxDocument` and `WebPptx.PptxDocument` (`ToHtml`). The dialog shows it in a frame
  whose `sandbox` allows no script. A presentation shows master, layout and slide with shapes, texts,
  pictures, tables, diagrams (SmartArt) and charts; a document its sheets with margins, headers,
  footers, styles, lists, tables, pictures, text boxes, formulas and notes. WMF and EMF pictures,
  which no browser shows, are converted to SVG.

Each slide has the stage to itself: the wheel, the vertical arrows, space, page up and down, and
two buttons in the footer (*Slide 3 / 22*) go from slide to slide. The buttons and page up and
down turn the sheets of a document as well, which otherwise scrolls freely. The buttons beside the
stage and the horizontal arrows change the file.

What differs from Office: the fonts are those of the reader's computer, so a line may break
elsewhere where one is missing. A sheet of a document ends where Word recorded it when it last
laid the document out; a file without these records gets longer sheets. Hidden slides, animations,
films, comments, ruby annotations and deleted text are not shown; a presentation whose slides are
all hidden shows them nevertheless. The outlines of the less common predefined shapes are close to
those of Office rather than exact. A picture in a format that cannot be shown leaves
a dashed frame with its ending.

## Serving the preview

The dialog asks the address of a document with `preview=true`. The resource that hands out the
file answers it, after the same checks:

```csharp
if (FilePreviewResponse.IsRequested(request))
{
    return FilePreviewResponse.Create(fileName, content);
}
```

A resource that does not do this yields "no preview available" and the download. Pictures need
nothing of it, nor does a PDF whose address already serves it in place.

## Files of a file list

A click on the name or the thumbnail of a file in a file list or file view opens the preview as
well and pages through the files of that list, each in its current version. A click in a text
pages through the text first and then through the file lists of the page, so the attachments of
a record belong to the same sequence. A file without preview follows its link as before.

## What is opened

Pictures of the text, and links to files **of the same origin** whose name has one of the endings
above. The name is taken from the `data-file-name` attribute, a `name`, `filename` or `file`
query parameter, the path, or the link text. A download address without a file name therefore
carries it as `?name=report.docx`.

A PDF is asked with `preview=true` too, so a download address may answer it in place; an address
that answers `Content-Disposition: attachment` nevertheless offers the download only.

- A picture wrapped in a link to something that is no file follows the link in the reading view.
- Modified clicks (Ctrl, Shift, middle button) keep the browser's behaviour.
- Within the editor there is no preview, not even for the files an add-on shows there. A plain
  click on a link to a file does not follow it either, so it never leaves the text being written.
- `data-wx-preview="off"` on a picture or an ancestor leaves it alone. The reading view drops the
  attribute from a stored text, so it belongs on an element around it.

## Script

```js
webexpress.webui.FilePreview.open([{ type: "pdf", src: "/files/a.pdf", name: "a.pdf" }], 0);
```
