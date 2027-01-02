/**
 * A control for handling file uploads with drag-and-drop support and fetch API.
 * The following events are triggered:
 * - webexpress.webui.Event.FILE_SELECTED_EVENT
 * - webexpress.webui.Event.UPLOAD_SUCCESS_EVENT
 * - webexpress.webui.Event.UPLOAD_ERROR_EVENT
 * - webexpress.webui.Event.UPLOAD_PROGRESS_EVENT
 *
 * What follows an upload can be declared on the host element:
 * - data-target-field: name of a field of the enclosing form that receives a value of the
 *   server's answer; data-target-property names that value (default "file").
 * - data-reload="true": the page is read again once every file was taken.
 * A refused file is answered with the message of the server below the drop area.
 *
 * data-accept and data-max-size (bytes) also hold for dropped files, which the browser does
 * not filter. They spare the user a useless upload; what may be stored is decided by the server.
 */
webexpress.webui.UploadCtrl = class extends webexpress.webui.Ctrl {

    /**
     * Initializes the control, setting up configuration and the DOM.
     * @param {HTMLElement} element The DOM element for the control.
     */
    constructor(element) {
        super(element);

        // configuration from data attributes
        this._id = this._element.getAttribute("id");
        this._name = this._element.getAttribute("name") || null;
        this._element.removeAttribute("id");
        this._element.removeAttribute("name");
        this._uploadUri = this._element.dataset.uri || "";
        this._multiple = this._element.dataset.multiple !== "false";
        this._accept = this._element.dataset.accept || "*/*";
        this._maxSize = Number(this._element.dataset.maxSize) || Infinity;
        this._fullscreenDropzone = this._element.dataset.fullscreenDropzone === "true";
        this._autoupload = this._element.dataset.autoupload === "true";
        this._showProgress = this._element.dataset.progress === "true" || true;
        this._placeholder = this._element.getAttribute("placeholder") || this._i18n("webexpress.webui:upload.placeholder", "");
        this._reload = this._element.dataset.reload === "true";
        this._targetField = this._element.dataset.targetField || null;
        this._targetProperty = this._element.dataset.targetProperty || "file";

        this.files = [];
        this._pending = 0;
        this._failed = false;

        this._initDOM();
        this._bindEvents();
    }

    /**
     * Initializes the DOM structure of the upload control.
     */
    _initDOM() {
        // clean up the host element
        while (this._element.firstChild) {
            this._element.removeChild(this._element.firstChild);
        }
        this._element.classList.add("wx-upload");

        // create dropzone; the file input behind it is hidden, so the zone is the control
        // the keyboard reaches and the form label names
        this._dropzone = document.createElement("div");
        this._dropzone.className = "wx-upload-dropzone";
        this._dropzone.textContent = this._placeholder;
        this._dropzone.setAttribute("role", "button");
        this._dropzone.tabIndex = 0;
        this._adoptFieldLabel(this._dropzone, this._id, this._element);

        // create a file input for triggering the file dialog
        this._fileInput = document.createElement("input");
        this._fileInput.type = "file";
        if (this._id) {
            this._fileInput.id = this._id;
        }
        if (this._name) {
            this._fileInput.name = this._name;
        }
        this._fileInput.style.display = "none";
        this._fileInput.multiple = this._multiple;
        this._fileInput.accept = this._accept;

        // create preview container
        this._preview = document.createElement("div");
        this._preview.className = "wx-upload-preview";

        // create upload button for manual uploads
        this._uploadButton = document.createElement("button");
        this._uploadButton.type = "button";
        webexpress.webui.Icon.label(this._uploadButton, "upload", this._i18n("webexpress.webui:upload.button", "Upload Files"));
        this._uploadButton.className = "btn btn-primary mt-2";
        this._uploadButton.style.display = "none";

        // append elements to the host element
        this._element.appendChild(this._dropzone);
        this._element.appendChild(this._fileInput);
        this._element.appendChild(this._preview);
        this._element.appendChild(this._uploadButton);
    }

    /**
     * Binds drag-and-drop, click, and file input events.
     */
    _bindEvents() {
        const dropTarget = this._fullscreenDropzone ? document.body : this._element;

        // the whole frame takes the drop, so the frame and not the inner zone shows the area
        ["dragenter", "dragover"].forEach(eventName =>
            dropTarget.addEventListener(eventName, e => {
                e.preventDefault();
                this._element.classList.add("wx-drag-over");
            })
        );

        ["dragleave", "drop"].forEach(eventName =>
            dropTarget.addEventListener(eventName, e => {
                e.preventDefault();
                this._element.classList.remove("wx-drag-over");
            })
        );

        // handle dropped files
        dropTarget.addEventListener("drop", e => {
            this._handleFiles(e.dataTransfer.files);
        });

        // open file picker on click or on the keys a button answers to
        this._dropzone.addEventListener("click", () => this._fileInput.click());
        this._dropzone.addEventListener("keydown", e => {
            if (e.key === "Enter" || e.key === " ") {
                e.preventDefault();
                this._fileInput.click();
            }
        });

        // handle selected files from the file picker
        this._fileInput.addEventListener("change", () => {
            this._handleFiles(this._fileInput.files);
        });

        // handle upload button click
        this._uploadButton.addEventListener("click", () => {
            this.upload();
        });
    }

    /**
     * Processes selected or dropped files, updating the UI and preparing for upload.
     * @param {FileList} fileList The list of files to handle.
     */
    _handleFiles(fileList) {
        const offered = Array.from(fileList);
        const refused = offered.filter(f => this._refusal(f));
        const newFiles = offered.filter(f => !refused.includes(f));
        if (!this._multiple) {
            this.files = newFiles.length > 0 ? [newFiles[0]] : [];
        } else {
            // merge and remove duplicates based on file name
            const existingFileNames = new Set(this.files.map(f => f.name));
            const uniqueNewFiles = newFiles.filter(f => !existingFileNames.has(f.name));
            this.files.push(...uniqueNewFiles);
        }

        this._clearProblem();
        this._renderPreview();
        this._dispatch(webexpress.webui.Event.FILE_SELECTED_EVENT, { files: this.files });

        if (this._autoupload) {
            this.upload();
        } else {
            this._uploadButton.style.display = this.files.length > 0 ? "inline-block" : "none";
        }

        // told last: starting an upload removes what was said about earlier files. A refusal also
        // keeps the page from reloading, which would take the reason away
        refused.forEach(f => this._showProblem(f, { message: this._refusal(f) }));
        this._failed = this._failed || refused.length > 0;
    }

    /**
     * Tells why a file is not taken, as far as the browser can know.
     * @param {File} file The offered file.
     * @returns {string|null} The reason, or null when the file is taken.
     */
    _refusal(file) {
        if (!this._isAccepted(file)) {
            return this._i18n("webexpress.webui:upload.refused.type", "Files of this type are not accepted here.");
        }

        return file.size > this._maxSize
            ? this._i18n("webexpress.webui:upload.refused.size", "The file is larger than {0}.")
                .replace("{0}", () => this._formatSize(this._maxSize))
            : null;
    }

    /**
     * Checks a file against the accepted types. A file whose type the browser does not know
     * passes the media type rules, so the decision is left to the server.
     * @param {File} file The offered file.
     * @returns {boolean} True when the file may be sent.
     */
    _isAccepted(file) {
        const name = String(file.name || "").toLowerCase();
        const type = String(file.type || "").toLowerCase();
        const rules = this._accept.toLowerCase().split(",").map(x => x.trim()).filter(x => x);

        return rules.length === 0 || rules.some(rule => {
            if (rule.startsWith(".")) {
                return name.endsWith(rule);
            }
            if (rule === "*" || rule === "*/*" || !type) {
                return true;
            }

            // windows reports a csv file under the type of the program registered for it, so an
            // extension that equals the subtype counts as well
            return rule.endsWith("/*")
                ? type.startsWith(rule.slice(0, -1))
                : type === rule || name.endsWith("." + rule.split("/")[1]);
        });
    }

    /**
     * Formats a byte count the way the server formats it.
     * @param {number} bytes The byte count.
     * @returns {string} The size with its unit.
     */
    _formatSize(bytes) {
        const unit = [[1024 ** 3, "GB"], [1024 ** 2, "MB"], [1024, "kB"]].find(([limit]) => bytes >= limit) || [1, "B"];

        return (bytes / unit[0]).toLocaleString(document.documentElement?.lang || undefined, { maximumFractionDigits: 1 }) + " " + unit[1];
    }

    /**
     * Renders the preview area with the currently selected files.
     */
    _renderPreview() {
        // clear existing previews by removing all child nodes
        while (this._preview.firstChild) {
            this._preview.removeChild(this._preview.firstChild);
        }

        this.files.forEach(file => {
            const previewElement = this._createPreviewElement(file);
            this._preview.appendChild(previewElement);
        });
    }

    /**
     * Creates a DOM element for a single file preview.
     * @param {File} file The file to create a preview for.
     * @returns {HTMLElement} The preview element.
     */
    _createPreviewElement(file) {
        const previewElement = document.createElement("div");
        previewElement.className = "wx-upload-file-preview";
        previewElement.dataset.fileName = file.name;

        const icon = document.createElement("i");
        icon.className = this._getIconForFilename(file.name);
        previewElement.appendChild(icon);

        const text = document.createElement("span");
        text.textContent = file.name;
        previewElement.appendChild(text);

        const removeBtn = document.createElement("button");
        removeBtn.type = "button";
        removeBtn.className = this._iconClass("xmark");
        removeBtn.title = this._i18n("webexpress.webui:upload.remove.file", "Remove file") + ": " + file.name;
        removeBtn.setAttribute("aria-label", removeBtn.title);
        removeBtn.onclick = (e) => {
            e.stopPropagation();
            this.files = this.files.filter(f => f.name !== file.name);
            previewElement.remove();
            if (!this._autoupload) {
                this._uploadButton.style.display = this.files.length > 0 ? "inline-block" : "none";
            }
        };
        previewElement.appendChild(removeBtn);

        return previewElement;
    }

    /**
     * Uploads all selected files to the server.
     */
    upload() {
        if (!this._autoupload) {
            this._uploadButton.style.display = "none";
        }
        // create a copy of the files array to avoid issues with modification during iteration
        const filesToUpload = [...this.files];
        this.files = []; // clear the main files array
        this._clearProblem();
        if (this._pending === 0) {
            this._failed = false;
        }
        this._pending += filesToUpload.length;

        filesToUpload.forEach(file => {
            this._uploadFile(file);
        });
    }

    /**
     * Uploads a single file through the transport, which reports the progress on the way.
     * @param {File} file The file to upload.
     */
    _uploadFile(file) {
        const formData = new FormData();
        formData.append("file", file);
        if (this._name) {
            formData.append(this._name, this._id || "true");
        }

        webexpress.webui.Transport.upload(this._uploadUri, formData, {
            onProgress: (percent) => {
                if (this._showProgress) {
                    this._dispatch(webexpress.webui.Event.UPLOAD_PROGRESS_EVENT, { file, percent });
                    this._updateProgress(file.name, percent);
                }
            }
        }).then((result) => {
            const previewElement = this._preview.querySelector(`[data-file-name="${file.name}"]`);

            if (result.ok) {
                this._dispatch(webexpress.webui.Event.UPLOAD_SUCCESS_EVENT, { file, data: result.data });
                if (previewElement) {
                    previewElement.remove();
                }
                this._fillTarget(result.data);
                this._settle();
                return;
            }

            this._dispatch(webexpress.webui.Event.UPLOAD_ERROR_EVENT, { file, error: result.error.message, status: result.status, data: result.data });
            if (previewElement) {
                previewElement.classList.add("error");
            }
            this._failed = true;
            // the server refuses an oversized request as a whole, before any endpoint could explain it
            this._showProblem(file, result.status === 413 && !result.data?.message
                ? { message: this._i18n("webexpress.webui:upload.refused.server", "The file is larger than the server accepts.") }
                : result.data);
            this._settle();
        });
    }

    /**
     * Enters a value of the server's answer into the declared field of the enclosing form.
     * @param {object} data The answer of the server.
     */
    _fillTarget(data) {
        if (!this._targetField) {
            return;
        }

        const value = data?.[this._targetProperty];
        const scope = this._element.closest("form") || document;
        const input = Array.from(scope.querySelectorAll("[name]"))
            .find(x => x.getAttribute("name") === this._targetField);

        if (value === undefined || value === null || !input) {
            return;
        }

        input.value = String(value);
        input.dispatchEvent(new Event("input", { bubbles: true }));
        input.dispatchEvent(new Event("change", { bubbles: true }));
    }

    /**
     * Counts a finished upload and reads the page again after the last one, unless a file was
     * refused: the reason has to stay readable.
     */
    _settle() {
        this._pending -= 1;

        if (this._pending === 0 && !this._failed && this._reload) {
            window.location.reload();
        }
    }

    /**
     * Tells why a file was not taken, in the words of the server where it gave any.
     * @param {File} file The refused file.
     * @param {object} data The answer of the server.
     */
    _showProblem(file, data) {
        const reason = typeof data?.message === "string" && data.message
            ? data.message
            : this._i18n("webexpress.webui:upload.failed", "The file could not be uploaded.");

        if (!this._problem) {
            this._problem = document.createElement("div");
            this._problem.className = "wx-upload-problem alert alert-danger mt-2";
            this._problem.setAttribute("role", "alert");
            this._element.appendChild(this._problem);
        }

        const line = document.createElement("div");
        line.textContent = file.name + ": " + reason;
        this._problem.appendChild(line);
    }

    /**
     * Removes what was told about earlier files.
     */
    _clearProblem() {
        this._problem?.remove();
        this._problem = null;
    }

    /**
     * Renders or updates a progress bar for a file upload.
     * @param {string} filename The name of the file being uploaded.
     * @param {number} percent The completion percentage.
     */
    _updateProgress(filename, percent) {
        const previewElement = this._preview.querySelector(`[data-file-name="${filename}"]`);
        if (!previewElement) return;

        let progressBar = previewElement.querySelector(".wx-upload-progress");
        if (!progressBar) {
            progressBar = document.createElement("div");
            progressBar.className = "wx-upload-progress";

            const bar = document.createElement("div");
            bar.className = "bar";
            bar.style.width = "0%";
            progressBar.appendChild(bar);

            // insert progress bar before the remove button
            previewElement.insertBefore(progressBar, previewElement.querySelector("button"));
        }

        const bar = progressBar.querySelector(".bar");
        if (bar) {
            bar.style.width = `${percent}%`;
        }
    }

    /**
     * Dispatches a custom event from the control's host element.
     * @param {string} type The event type.
     * @param {object} detail The event's detail object.
     */
    _dispatch(type, detail) {
        document.dispatchEvent(new CustomEvent(type, {
            detail: {
                sender: this._element,
                id: this._element.id,
                ...detail
            },
            bubbles: true,
            composed: true
        }));
    }

    /**
     * Returns the icon class for a file extension, in the icon theme the page
     * carries. The map is written in the legacy names because that is the
     * vocabulary a caller reads a file glyph in; the icon set derives the light
     * counterpart, so the two sets stay declared in one place.
     * @param {string} filename The name of the file (e.g., "report.pdf").
     * @returns {string} The icon class for the active theme.
     */
    _getIconForFilename(filename) {
        const ext = filename.split(".").pop().toLowerCase();
        const iconMap = {
            "doc": "file-word",
            "docx": "file-word",
            "xls": "file-excel",
            "xlsx": "file-excel",
            "csv": "file-csv",
            "ppt": "file-powerpoint",
            "pptx": "file-powerpoint",
            "pdf": "file-pdf",
            "txt": "file",
            "jpg": "file-image",
            "jpeg": "file-image",
            "png": "file-image",
            "gif": "file-image",
            "zip": "file-zipper",
            "rar": "file-zipper",
            "mp3": "file-audio",
            "wav": "file-audio",
            "mp4": "file-video",
            "mov": "file-video"
        };
        return webexpress.webui.IconSet.resolve(iconMap[ext] || "file");
    }
};

// register the class with the controller
webexpress.webui.Controller.registerClass("wx-webui-upload", webexpress.webui.UploadCtrl);