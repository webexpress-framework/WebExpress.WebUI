/**
 * A modular window/dialog.
 * The following events are triggered:
 * - webexpress.webui.Event.MODAL_SHOW_EVENT
 * - webexpress.webui.Event.MODAL_HIDE_EVENT
 * - webexpress.webui.DATA_REQUESTED_EVENT
 * - webexpress.webui.DATA_ARRIVED_EVENT
 */
webexpress.webui.ModalPageCtrl = class extends webexpress.webui.ModalCtrl {
    constructor(element) {
        super(element);

        // retrieve the uri for loading content
        this._uri = element.getAttribute("data-uri") || "";

        // retrieve the selector for the content area
        this._selector = element.getAttribute("data-selector") || "body";

        // cleanup the dom element
        element.removeAttribute("data-uri");
        element.removeAttribute("data-selector");

        // what the bars were authored with: a loaded page writes its own title onto the title
        // bar and a loaded form its own sections and buttons onto both bars, so every opening
        // starts again from what the dialog itself declared (see _resetBars)
        this._authoredTitle = [...this._titleHeading.childNodes];
        this._authoredFooter = [...this._footerDiv.childNodes].filter(node => node !== this._cancelButton);

        // load content dynamically after the modal is shown
        this._element.addEventListener(webexpress.webui.Event.MODAL_SHOW_EVENT, () => {
            // trigger event when data is requested
            this._dispatch(webexpress.webui.Event.DATA_REQUESTED_EVENT, {});

            if (this._uri) {
                // the served page is shown whatever the status says, an error page included;
                // only an answer that never arrived leaves the dialog as it is
                webexpress.webui.Transport.request(this._uri).then((result) => {
                    const data = result.data && result.data.text !== undefined ? result.data.text : null;

                    if (data === null) {
                        return;
                    }

                    this._update(data);

                    // trigger event when data has successfully arrived
                    this._element.dispatchEvent(new CustomEvent(webexpress.webui.Event.DATA_ARRIVED_EVENT, {
                        detail: { sender: this._element, id: this._element.id, response: data }
                    }));
                });
            } else {
                this._update(this._element.innerHTML);
            }
        });
    }

    /**
     * Updates the modal content with fetched data from the URI.
     * @param {string} response - The HTML response retrieved from the server.
     */
    _update(response) {
        const parser = new DOMParser();
        const doc = parser.parseFromString(response, "text/html");

        // locate the main content area
        const contentNode = doc.querySelector(this._selector);

        this._titleHeading.textContent = doc.title?.trim();

        // clear existing content in body
        this._bodyDiv.innerHTML = "";

        if (contentNode) {
            // append children directly to avoid creating an extra container layer
            const childNodes = Array.from(contentNode.childNodes);
            for (let i = 0; i < childNodes.length; i++) {
                this._bodyDiv.appendChild(childNodes[i]);
            }
        }

        // clear the dom element and append the dialog structure
        this._element.replaceChildren(this._headerDiv, this._bodyDiv, this._footerDiv);

        // bind click event to close the modal when dismiss button is clicked
        const dismissButtons = this._element.querySelectorAll("[data-wx-dismiss='modal']");
        for (let i = 0; i < dismissButtons.length; i++) {
            dismissButtons[i].addEventListener("click", () => {
                this.hide();
            });
        }
    }

    /**
     * Displays the modal by retrieving or creating its WebExpress instance.
     * Ensures the modal is properly initialized before showing it.
     */
    show() {
        // show placeholder while loading content
        const placeholder = document.createElement("p");
        placeholder.classList.add("placeholder-glow");
        placeholder.innerHTML = `
            <div class="placeholder col-4 placeholder-lg"></div>
            <p></p>
            <div class="placeholder col-8"></div>
            <span class="placeholder col-5 me-2"></span>
            <span class="placeholder col-4"></span>
            <div class="placeholder col-7"></div>
        `;

        this._bodyDiv.innerHTML = "";
        this._bodyDiv.appendChild(placeholder);
        this._resetBars();

        this._element.replaceChildren(this._headerDiv, this._bodyDiv, this._footerDiv);

        const dismissButtons = this._element.querySelectorAll("[data-wx-dismiss='modal']");
        for (let i = 0; i < dismissButtons.length; i++) {
            dismissButtons[i].addEventListener("click", () => {
                this.hide();
            });
        }

        // remove all known size classes
        this._element.classList.remove("modal-sm", "modal-md", "modal-lg", "modal-xl", "modal-fullscreen");

        if (this._size) {
            // apply modal size class
            this._element.classList.add(this._size);
        }

        super.show();
    }

    /**
     * Returns the title bar and the footer bar to what the dialog was authored with.
     *
     * The bars outlive an opening: the title, the icon and the badge a loaded form lifted onto
     * them, and the submit buttons it moved to the footer, stay there until the next answer
     * replaces them. A dialog shared by many openers would otherwise show the previous one's
     * title and buttons - a delete button under a loading edit form - until the request
     * returns, and a slow or failed one leaves them for good. The icon an opener lends is not
     * touched: it is set for the opening just before this runs.
     */
    _resetBars() {
        this._titleHeading.replaceChildren(...this._authoredTitle);
        this._footerDiv.replaceChildren(...this._authoredFooter, this._cancelButton);

        // the placeholder fills nothing; a loaded form that does reserves the body again
        this._bodyDiv.classList.remove("wx-modal-fill");
    }

    /**
     * Gets the URI used to load the modal content.
     *
     * @returns {string} The URI from which the modal content is retrieved.
     */
    get uri() {
        return this._uri;
    }

    /**
     * Sets the URI used to load the modal content.
     *
     * @param {string} value The URI from which the modal content will be retrieved.
     */
    set uri(value) {
        this._uri = value;
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-webui-modal-page", webexpress.webui.ModalPageCtrl);