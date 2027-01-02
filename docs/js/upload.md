![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# UploadCtrl

The UploadCtrl component is used for uploading files via drag-and-drop or manual selection. It provides a user-friendly interface that allows users to drop files directly onto a designated area or choose them through a file picker. Once selected, the files are automatically sent to a configured server endpoint using a multipart/form-data POST request.
The component is designed to be declaratively configured via HTML data- attributes and can be fully controlled programmatically after initialization. It supports multiple files, visual feedback during drag operations, and customizable upload behavior.

```
   ┌────────────────────────────────────┐
   │                                    │
   │ 📁 Drag files here                 │  // Dropzone
   │ or click to select                 │
   │                                    │
   └────────────────────────────────────┘

   ┌────────────────────────────────────┐
   │ index.html                         │
   │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓░░░░░░░░  75%      │  // Progress bar
   └────────────────────────────────────┘

```

### Declarative Configuration

Initialization is handled through `data-` attributes on the host element. The component automatically binds drag-and-drop and file input events to enable seamless file selection and upload.

Host Element Attributes:

**Host Element Attributes:**

| Attribute         | Description
|-------------------|------------------------------------------------------------------------------------------------------
| `data-upload-url` | The server endpoint to which files will be uploaded.
| `data-multiple`   | If set to `false`, only a single file can be selected. Default is `true`.
| `data-accept`     | A comma-separated list of accepted MIME types and extensions (e.g., `image/*,application/pdf,.csv`). Also holds for dropped files (`ControlUpload.Accept`).
| `data-max-size`   | The largest accepted file in bytes (`ControlUpload.MaxFileSize`). Without it only the limit of the server applies.
| `data-autoupload` | If `true`, files are uploaded immediately after selection. If `false`, manual triggering is required.
| `data-label`      | Custom label text displayed inside the dropzone.
| `data-progress`   | If `true`, a visual progress bar is shown during upload.
| `data-target-field` | Name of a field of the enclosing form that receives a value of the server's answer (`ControlUpload.TargetField`).
| `data-target-property` | Which value of the answer the field receives, default `file` (`ControlUpload.TargetProperty`).
| `data-reload`     | If `true`, the page is read again once every file was taken (`ControlUpload.ReloadOnSuccess`).

A refused file is named below the drop area together with the `message` of the server's answer, or
a general sentence where there is none. A refusal keeps the page from reloading.

`data-accept` and `data-max-size` spare the user an upload that is going to be refused. They are no
protection on their own, because a request can be sent without the page: `ControlUpload`,
`ControlFormItemInputFile` and `ControlModalFormFileUpload` therefore check `Accept` / `AcceptFile`
and `MaxFileSize` again on the server, before the handlers of the page see the file. An endpoint of
your own has to check both itself. Above all of them stands `WebExpress:Kestrel:MaxRequestBodySize`,
the limit of the whole request; a request beyond it is answered with `413`.

### Architecture and Functionality

The `UploadCtrl` is designed as a lightweight, reactive component.

- **Drag-and-Drop Support:** The dropzone reacts to drag events with visual feedback and accepts dropped files.
- **File Selection:** Clicking the dropzone opens a native file picker. Selected files are handled identically to dropped files.
- **Automatic Upload:** If data-autoupload is enabled, files are sent immediately to the server using fetch() and FormData.
- **Progress Feedback (optional):** The component can be extended to show upload progress using XMLHttpRequest or fetch with streams.
- **Error Handling:** Upload failures are logged and can be intercepted via event listeners.
- **Progress Feedback:** A progress bar is shown per file using XMLHttpRequest with onprogress.
- **Server-Side Validation:** The upload proceeds only if the server returns a positive validation result.

### Programmatic Control

The component can be fully controlled via its JavaScript instance after initialization. There are two primary ways to obtain or create an instance.

#### 1. Accessing an Automatically Created Instance

```javascript
const element = document.getElementById('my-upload');
const uploadCtrl = webexpress.webui.Controller.getInstanceByElement(element);

if (uploadCtrl) {
    // manually trigger upload
    uploadCtrl.upload();

    // access selected files
    console.log(uploadCtrl.files);
}

```

#### 2. Manual Instantiation

```javascript
const container = document.getElementById('upload-container');
const uploadCtrl = new webexpress.webui.UploadCtrl(container, {
    uploadUrl: '/api/upload',
    multiple: true,
    accept: 'image/*',
    autoupload: false
});

// manually trigger upload
uploadCtrl.upload();

```

### Event Handling

The `UploadCtrl` component dispatches events to communicate upload status and user interactions.

- **webexpress.webui.Event.FILE_SELECTED_EVENT**: Fired when files are selected or dropped. event.detail.files contains the list of selected files.
- **webexpress.webui.Event.UPLOAD_SUCCESS_EVENT**: Fired after successful upload. event.detail.response contains the server response.
- **webexpress.webui.Event.UPLOAD_ERROR_EVENT**: Fired if the upload fails. event.detail.error contains the error object.
- **webexpress.webui.Event.VALIDATION_SUCCESS_EVENT**: Fired after successful server-side validation.
- **webexpress.webui.Event.VALIDATION_ERROR_EVENT**: Fired if validation fails.
- **webexpress.webui.Event.UPLOAD_PROGRESS_EVENT**:	Fired during upload with progress percentage.

```javascript
document.addEventListener(webexpress.webui.Event.UPLOAD_SUCCESS_EVENT, (event) => {
    console.log('Upload erfolgreich:', event.detail.response);
});
```

### Use Case Example

```html
<!--
    Host element for file upload.
    Automatically initialized as UploadCtrl.
-->
<div id="my-upload"
     class="wx-webui-upload"
     data-upload-url="/api/upload"
     data-validate-url="/api/validate"
     data-multiple="true"
     data-accept="image/*,application/pdf"
     data-autoupload="true"
     data-progress="true"
     data-label="Drag files here or click to upload">
</div>
```

`UPLOAD_SUCCESS_EVENT` carries `{ file, data }`, where `data` is the parsed answer of the server.
