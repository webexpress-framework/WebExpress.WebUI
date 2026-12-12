# Elevation

`webexpress.webui.Elevation` (`webexpress.webui.elevation.js`) confirms privileged actions for every request a control sends through `webexpress.webui.Transport`. The server refuses an action declared privileged (`[Elevation<TAction>]` or `IElevationManager.Demand`, see the WebCore user guide, "Privileged actions") until the caller has confirmed it. It refuses with `403` and `{"error":"elevation_required","elevation":{...}}`. The middleware answers that refusal: it shows `webexpress.webui.ModalElevation`, and once the user has confirmed it sends the very same request again. A control needs no code path of its own for a privileged request. It gets the result of the repeated request, or the refusal unchanged if the user cancelled.

## The prompt

The prompt is a standard dialog (`ModalCtrl`), built like `ModalConfirm`. Everything it shows comes from the challenge: the action's name and description, the resource it concerns (`subject`), the account that confirms (`account`), whether the confirmation holds for one execution only (`singleUse`) and the one method the server chose (`method`) - the strongest the user has, so there is nothing to pick. No end is shown: every use of a confirmation extends it. The method lists the inputs it asks for: a field of kind `password` is the framework's password input (`wx-webui-input-password`) with `autocomplete="current-password"`, `otp` asks for a one-time code with `autocomplete="one-time-code"` and a numeric keypad, and `text` is a plain input. A method without inputs is a mere confirmation and shows a hint to continue only for an action the user started. The first input, or the confirm button, takes the focus, so Enter confirms; while the proof is on its way the dialog cannot be closed. So a verifier a plugin adds on the server is asked for without any script of its own. The texts are set as text, never as markup.

The proof is posted to `/api/auth/elevate?application=<id>` with the header `X-WebExpress-Auth: 1`. The server can answer in these ways:

|Answer                                   |The prompt ...
|-----------------------------------------|-----------------------------------------------
|`200`                                    |closes; the request is sent again
|`elevation_failed`                       |stays open and says the entry was wrong
|`try_again_later` (429)                  |stays open and asks the user to wait
|`elevation_rejected`                     |closes; the request is sent again, which brings a fresh challenge
|`elevation_unavailable`, network failure |stays open with an error

Whatever the answer, typed secrets are cleared, so none stays in the page after it was used.

## Behaviour

- On a WebApp page the service layer sends every query and write of the data controls through the same middleware (`Transport.through`). A button with `ActionRequest` or a data table that deletes a row is prompted for like a WebUI control.
- The middleware sends `X-WebExpress-Elevation: 1` with every same-origin request. This tells the server the page can prompt. A request to another origin or to `/api/auth/*` passes through untouched.
- Prompts are shown one at a time. A request whose challenge arrived while another prompt was open is first sent again, because the confirmation given meanwhile may already cover it.
- A request is confirmed at most `MAX_ROUNDS` (3) times. An aborted request is not prompted for.
- A challenge is not announced as a transport failure (`webexpress.webui.transport.error`), nor on the WebApp error channel. A cancelled prompt hands the refusal to the control, which reports it like any other result.
- Each confirmation is announced on the document as `webexpress.webui.elevation.granted` with `{ action, subject }`.

## API

|Member                               |Purpose
|-------------------------------------|-----------------------------------------------------
|`Elevation.isChallenge(result)`      | tells whether a transport result is a challenge
|`Elevation.prompt(elevation)`        | shows the prompt for a challenge; resolves to `"granted"`, `"stale"` or `"cancelled"`
|`Elevation.drop(applicationId)`      | gives up every confirmation held in the application (`DELETE /api/auth/elevate`)
|`Transport.intercept(middleware)`    | installs a middleware `(next, url, init) => result` around every request; the elevation prompt is one
|`Transport.through(url, init, send)` | sends a request of a network layer of its own through the middlewares
|`Elevation.confirm(url)`             | asks the server what a page needs, prompts for it and resolves to `"granted"`, `"cancelled"` or `"unavailable"`

## Page controls

Two controls carry elevation onto pages the browser navigates to:

- `ControlElevationPrompt` (`wx-webui-elevation-prompt`) is the content of the page the server answers a navigation with that lacks a confirmation. It names the action, opens the prompt with a button and loads the page once it was confirmed; a back link returns to `ReturnUri`.
- `ControlElevationNotice` (`wx-webui-elevation-notice`) tells the user that the page works with elevated rights. It names no end, because working on the page extends the confirmation. Its button gives the confirmations up (`Elevation.drop`) and leaves for `ReturnUri`. WebApp's visual tree (`VisualTreeWebApp.CreateElevationNotice`) places it on every page while a confirmation holds; a page that requires the action returns to the application's root, any other page stays where it is.

## Limits

- An upload (`Transport.upload`) is not confirmed through the middleware. A privileged upload confirms first, for example with a request to an endpoint that demands the same action and subject.
- A page navigation cannot prompt before the page exists. The server answers it with the prompt page an identity provider renders (`IIdentityProvider.CreateElevationPrompt`, the WebApp brings one), or with a forbidden page that explains the requirement.
- A confirmation at the consent level protects against accidental clicks and forged cross-site requests, not against a script injected into the page. An action that has to withstand that asks for a credential.
