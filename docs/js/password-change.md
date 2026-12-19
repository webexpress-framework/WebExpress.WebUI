![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# PasswordChangeCtrl

The `PasswordChangeCtrl` is the control in which a signed-in user replaces their password: the current password, the new one and its repetition. It checks in the browser what can be checked there, posts the change as JSON to the endpoint the server names and shows a refusal of the server on the field it concerns. The C# counterpart is `ControlPasswordChange`; the dialog that frames it is `ControlModalPasswordChange` (`ModalPasswordChangeCtrl`, see [Modal](modal.md#modalpasswordchangectrl)).

```
   ┌────────────────────────────────────────┐
   │            Change password             │
   │                                        │
   │  Current password                      │
   │  [                                  ]  │
   │  New password                          │
   │  [                                  ]  │
   │  At least 8 characters.                │
   │  Repeat new password                   │
   │  [                                  ]  │
   │                                        │
   │  [          Change password          ] │
   └────────────────────────────────────────┘
```

On its own the control draws a card with a heading around the form. Inside the body of a dialog (`.wx-modal-content` or `.modal-body`) the dialog is the card: the control renders the form plain (`wx-password-change-plain` instead of `wx-password-change`) and hands its submit button to the dialog's footer through `liftSubmitButton(bar, before)`, as the login control does.

## Configuration

The server renders an empty host; the controller reads its attributes, removes them and builds the form.

```html
<div id="pw"
     class="wx-webui-password-change"
     data-uri="/api/password"
     data-username="alice"
     data-title="Change password"
     data-heading-level="2"
     data-description="Your password was set by an administrator."
     data-minimum-length="10"
     data-redirect="/home"></div>
```

| Attribute | C# property | Meaning |
|---|---|---|
| `data-uri` | `Uri` | The address the change is posted to. Without one the control refuses to send and says so. |
| `data-username` | `Username` | The login name of the account. It fills a hidden field (`autocomplete="username"`) so that password managers file the new password under the right entry. |
| `data-title` | `Title` | The heading of the card; the dialog's title bar replaces it. Defaults to *Change password*. |
| `data-heading-level` | `HeadingLevel` | The outline level of the card's heading, 1 to 6; the second level when not set. |
| `data-description` | `Description` | A text above the fields, for example why the password has to be changed now. |
| `data-require-current` | `RequireCurrentPassword` | `false` leaves out the current password, for an application that has confirmed the user otherwise (a one-time link, say). Asked for by default. |
| `data-minimum-length` | `MinimumLength` | The minimum length the browser checks and names below the new password. A convenience only: the endpoint decides. |
| `data-redirect` | `RedirectUri` | Where the browser goes after a success; without one the page reloads. |

The form and its fields take their ids from the host (`pw-form`, `pw-current`, `pw-new`, `pw-confirm`, `pw-submit`), or from a generated id when the host has none, so two controls on one page do not resolve to each other.

## Functionality

- **Fields for password managers**: the fields carry `autocomplete="current-password"` and `autocomplete="new-password"`, and the hidden login name tells password managers which entry the change belongs to. They are plain inputs rather than the password control, which would strip the id and the name the label points at.
- **Checks before sending**: every field filled, the minimum length, the repetition equal to the new password, and a new password that differs from the current one. A failed check is shown above the fields and the field is marked (`is-invalid`) and focused; nothing is sent.
- **The request**: `POST` with `Content-Type: application/json` and the body `{ currentPassword, newPassword, confirmPassword }` (`currentPassword` only when asked for). The plain control sends through `webexpress.webui.Transport`; a variant sends through another channel by overriding `_send(payload)`, which answers the normalised result `{ ok, status, data, error }`.
- **The answer**: the endpoint answers `{ success, message, field }`. Only `success: true` is a success; any other answer - a refusal, or a page answered with 200 instead of the JSON, which changed nothing - is not. A refusal (`ok` false, or `success` false) shows `message` above the fields and marks the field `field` names (`currentPassword`, `newPassword`, `confirmPassword`). An answer without a message (a network failure, say) shows a generic message. A cancelled request shows nothing. The submit button is disabled while the request runs, so a double click does not send twice.
- **After a success** the fields are emptied and the page reloads, which shows it as the changed account now sees it, or the browser follows `data-redirect`.
- **Methods**: `focus()` puts the caret into the first field, `reset()` empties the fields and the error (the dialog calls both on every opening).

## Events

The control dispatches on its host element:

- `webexpress.webui.Event.DATA_REQUESTED_EVENT` before the change is sent.
- `webexpress.webui.Event.DATA_ARRIVED_EVENT` with the answer of the server.

## Server contract

Any endpoint that takes the JSON body above and answers `{ success, message, field }` serves the control. The application layer brings one: `RestApiPasswordChange` of WebExpress.WebApp, together with the REST-backed `ControlDataPasswordChange` / `ControlDataModalPasswordChange`, which post through the data service declared on them (see the WebApp documentation, *PasswordChangeCtrl*).

## Use Case Example

```csharp
new ControlPasswordChange("pw")
{
    Uri = _ => sitemapManager.GetUri<PasswordChange>(pageContext.ApplicationContext),
    Username = _ => identity.Name,
    MinimumLength = _ => 10
}
```
