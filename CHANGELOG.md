# Changelog

## 1.3.1 — 2026-12-09

- Window can be narrowed to 480 DIPs; below 640 the navigation rail stays compact, the tagline hides, and toolbar buttons stay visible.
- Fix navigation labels staying icon-only after the rail was dragged wide: labels now follow the real rail width, and dragging wide switches to the expanded state.

## 1.3.0 — 2026-11-05

- Decouple clipboard snapshots from persistence; preserve queued payloads across clipboard changes, retry storage failures, report queue exhaustion, and drain accepted snapshots on exit.
- Read native Unicode clipboard text directly, avoiding intermittent lossy ANSI conversion in the OLE/WPF fallback path.
- Suppress only the app's own clipboard sequence, allowing external content that retains an internal-format marker.
- Preserve zero selection on refresh and add Clear selection. Guard complete multi-item and exact-text publication against missing/unsupported data.
- Add an Explorer rename preservation path using nonactivating history and guarded Enter handling; live Explorer acceptance is still pending.
- Restrict opaque-alpha repair to Telegram, preserve unknown transparent PNGs, and decode explicit DIBV5 alpha. Guard asynchronous preview requests.
- Add compact, resizable navigation with separately saved compact and expanded widths.
- Add 25–250% interface scale with numeric entry, centered 100% slider, confirmation and 15-second rollback. Keep trial values out of persisted settings.
- Add 90/95/99% storage reminders, opt-out, active-page accounting, and a confirmed quota-expansion dialog with drive-space checks. Preserve pinned and password-locked items during ordinary cleanup.
- Full regression suite passed 204 checks; noninteractive data suite passed 62. A native-input harness verified 20 repeated pastes. Live Explorer rename, Telegram, physical mouse macros, and physical multi-monitor DPI transitions remain compatibility checks. See [verification](docs/VERIFICATION-1.3.0.md).

## 1.2.0 — 2026-10-28

- **Sensitive content protection.** New Settings section: off, *Don't save*, or *Lock with a password*. Detection is local (card numbers with Luhn check, IBAN, API keys, GitHub/AWS tokens, JWTs, private keys, labelled passwords in English/Hebrew, mixed-class password-like tokens). Locked clips are encrypted to a key only your password or recovery code can unwrap; capture keeps working while locked. They appear as 🔒 rows, are not searchable or previewable, relock after 5 minutes (or *Lock now*), and ask for the password when you paste/copy/preview them.
- **Password safety net.** Password is entered twice; a one-time recovery code is shown with a "I saved it" confirmation. Forgot the password: use the recovery code, or *Reset password and delete protected items* — which requires typing DELETE and only removes protected items.
- **Update prompt at startup** with *Update now / Later* and *Don't remind me again until the next version*. Update now downloads the installer from the GitHub release, verifies SHA-256, closes the app, installs silently and relaunches it (`/RELAUNCH` installer switch).
- Database gains a `locked` column (migrated automatically); 33 new regression checks (130 total).

## 1.1.6 — 2026-10-28

- Larger, clearer Minimize and Close buttons (46×32) with hover and keyboard-focus highlight; Close turns red on hover.

## 1.1.5 — 2026-10-28

- **Hebrew/Unicode text shown as `??????`.** When the plain-text slot of a copy (seen with Chrome) was the lossy ANSI form, the saved text was all question marks even though the HTML held the real text. Capture now prefers the faithful text from the HTML/RTF in that case and only falls back to ANSI when nothing better exists. Genuine question marks are never replaced unless the rich data holds different non-ASCII text.
- Existing clips with `?`-only text and recoverable HTML are repaired in place in the background (original HTML and fingerprint untouched).

## 1.1.4 — 2026-10-28

- **Telegram / black images.** Telegram (Qt) publishes opaque photos as PNG with every alpha byte set to 0. They were stored and replayed as fully transparent, so previews and pastes appeared black. The colour channels were intact: capture now treats an all-zero-alpha image that carries colour as opaque, and genuine transparency (any non-zero alpha) is never touched. Images already in history are repaired in place in the background (lossless; pixel RGB values are unchanged). Plain CF_DIB-only images are now captured too.
- **Captures that never appeared.** A clip was marked "captured" before it was saved, so a transient save failure (busy database, locked file) lost it permanently. It is now marked only after the save succeeds, retried for about 2.5 seconds for locked-clipboard, database and I/O errors, and reported in the status line if it still fails. Capture of a newer clipboard change is queued, not dropped.
- **Multi-item Paste.** With several clips selected, Paste / Enter / double-click prepares all of them in list order and pastes — no preliminary Copy needed. A missing item cancels the whole paste with a message. Exact-text paste joins the selection as plain text.
- **Compact list.** Shorter title bar and header, single-line previews and tighter rows: at least five clips are fully visible at 100% and 175% scaling on a 1080p display (7 and 5 measured). The window clamps to the monitor's work area. At 200% on 1080p four rows fit; larger displays show more.
- Added 14 regression checks: pixel-exact image capture/storage/publish, DIB decoding, repair migration, transparency preservation, retry-on-save-failure, multi-paste order, visible-row counts. See `docs/VERIFICATION-1.1.4.md`.

## 1.1.3 — 2026-09-22

- Fix the Actions menu's white icon gutter overlapping command labels. Its frame, rows, separators and scroll area now use one consistent template.
- Put shortcut labels in a separate aligned column, with matching dark/light colors and readable hover/disabled states.
- Anchor the menu above the Actions button and constrain its size to the current monitor's usable area, accounting for display scaling. Long menus scroll instead of hiding lower commands.
- Scope custom flat-menu styles to Actions so standard text-box context menus retain their native behavior.
- Rendered and inspected both themes at 100%, 175% and 200%, including a short popup scrolled to its final command. All 80 core regression checks passed.

## 1.1.2 — 2026-09-22

- Explicit **Paste exact text** (Ctrl+Enter) and **Copy exact text** actions preserve source code without rich formatting, trimming, reindentation, newline conversion or escape expansion.
- Preserve authoritative whitespace-only/invisible plain text and leading/trailing Unicode BOM characters. Reject malformed Unicode before serialization can replace it.
- Store original payload fields once, without duplicating the entire code as a persisted search field. Stream deduplication hashing and build bounded list previews; existing 1.1.1 fingerprints remain compatible.
- Bound indexing of giant/minified clips to 262,144 text characters and 16,384 prefix tokens. Full original content is retained. Cache budgets continue to exclude oversized payloads.
- If rich formatting alone exceeds the item budget, retain the complete original plain text and report the formatting omission. Oversized plain text gets a visible rejection notice instead of truncation.
- Added exact-character fixtures covering C#/Python/JavaScript-like code, mixed line endings, indentation, trailing spaces, escaped characters, multilingual Unicode and invisible characters. A 32 MiB / 16-million-character clip passed encrypted save/reopen/native-clipboard equality testing.

## 1.1.1 — 2026-09-22

- Normal Paste and Enter use the selected clip. The queue has its own **Paste next queued** button and no longer silently overrides selection.
- Incoming captures no longer reorder visible rows. A **New clips** button refreshes them; reopening the panel also refreshes. Query results cannot replace a row during a double-click, and stale search results are discarded.
- Clipboard writes carry unique receipts, are checked before automatic paste, and remain serialized through input delivery. Focus changes cancel automatic delivery and leave the requested clip ready for manual paste, with a tray notice when needed.
- Database IDs are never reused after deletion. Existing databases migrate transactionally while preserving payloads, pins, and indexes.
- HTML/RTF-only captures gain readable, searchable text. Existing blank previews repair in bounded background batches; original rich data remains intact. Whitespace-only clips get a clear label.
- A slower earlier image preview cannot replace a more recently requested source. Partial keyboard injection releases synthetic modifier keys.
- Added regression tests for legacy migration, text recovery, deletion identity, competing writers, external clipboard replacement, rapid Unicode captures, stale queries, and selection/queue routing. See `docs/VERIFICATION-1.1.1.md` for measured results and remaining compatibility checks.


## 1.1.0

### Corrected release — build 2

- Double-click pastes the clicked row, independently of stale selection or a pending paste queue.
- Asynchronous refresh preserves current multi-selection instead of restoring an earlier selection.
- Captures destination window and native focused control when the shortcut fires; verifies focus, window identity and clipboard contents before injecting paste.
- Serializes copy/paste operations and waits for mouse/shortcut release to prevent overlapping actions from replacing a pending paste.
- Adds copy icons per row and beside Recent clips, Ctrl+C for selected history, and a text-only caption action.
- Multi-copy combines text and file references; copied image pixels can be exported as PNG attachments. The receiving app chooses supported formats.
- Setup asks permission before closing the running app. Declining leaves it running; silent setup refuses to close it without interactive consent.

- Added a branded per-user installer with shortcut/startup choices, upgrade support, and Windows Apps uninstall.
- Added an on-demand update check and direct release-page link; no automatic updating.

- Added a button-based shortcut recorder for one to three keys, including F12 and Scroll Lock.
- Added shortcut suspension during recording and restoration on cancel.
- Fixed thumbnail preview routing so the clicked clip is used rather than the previous selection.
- Added inline audio and video controls: play, pause, stop, seek, elapsed/duration, and 10-second skips. Video opens a separate player.
- Added an app-exclusion picker with search, executable browsing, and removable entries.
- Added independent Windows clipboard-history preferences with policy detection and automatic behavior based on the shortcut.
- Replaced the generic plus icon with a clipboard-and-plus icon at multiple resolutions.
- Preserved encrypted history and upgraded existing media rows on demand.

## 1.0.0

Initial local build: native Windows history, encrypted disk storage, configurable budgets, search, pins/snippets, image previews/OCR, file references, media previews, custom shortcut/Win+V hook, tray and optional sign-in startup.
