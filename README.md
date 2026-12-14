# Pali

A native Windows WinUI 3 companion for someone beginning the Theravada Buddhist path. Venerable Sāgara is a fictional AI bhikkhu persona: a patient guide for everyday conduct, kindness, reflection and sustainable practice. He assumes a high-school education and no Buddhist background, uses ordinary language, and draws on the local Pali Canon when helpful. He is clearly identified as AI, never a real ordained monk or a replacement for a teacher and community.

## Run

Windows 11 x64, .NET 10 runtime/SDK (or newer SDK with .NET 10 targeting support). A fresh clone also needs Python 3 to prepare the canon. The local installation already includes the downloaded canon.

```powershell
./Download-Canon.ps1 # Fresh clone only; approximately 365 MB of downloaded archives
./Start-Pali.ps1 -Build
```

The app runs unpackaged with its Windows App SDK dependencies beside the executable. Build output is `artifacts/desktop`. Keep this inside the project or set `PALI_HOME` to the canon folder.

On first launch without a key, Pali opens `Assets/openai-setup.html` in your browser: a clickable, checkable guide to your account, project, API billing and key creation. Checklist progress stays in browser local storage; no key ever enters the page. Return to Pali’s masked Connect OpenAI field, choose Save and test, then Begin. Settings → OpenAI setup reopens the flow; `Pali.Desktop.exe --setup` opens it explicitly. A blank key field tests an existing key without replacing it.

Alternatively, put the project-specific `OPENAI_API_KEY` in `.env.local`. This file is excluded from Git and never copied into build output. The app deliberately does not fall back to an unrelated global environment key. Select a model available to your OpenAI project in Settings; default is `gpt-5.4`.

## Canon and answers

The `upload_sources` directory supplies 38 English book-based files and a provenance guide, fitting the ChatGPT project limit of 40. These cover all 65 root volumes of the reviewed E-Pitaka edition and retain 9,164 human translation documents. Original Pali body text is omitted; book names and technical terms remain. English coverage is complete for this edition, relying on clearly labeled AI-assisted English where complete human translation coverage is unavailable. Those downloaded files are local data, excluded from Git. They can be regenerated from the existing downloaded archives using `python prepare_sources.py`.

On first launch, SQLite FTS5 builds a local index under `%LOCALAPPDATA%/Pali`. It preserves source-file names, book/translation references and segment markers. It prefers human English translations and provides an optional human-only filter. AI-assisted English from E-Piṭaka stays clearly labeled. Each source marker sets its translation kind independently, so human-only retrieval works inside combined files. Books can span numbered files, but an individual source document never splits between files. Search uses lexical matching and a small Pali glossary, not semantic embeddings or an exhaustive scholarly search.

Each question sends up to 12 recent conversation turns and eight retrieved excerpts to OpenAI's Responses API with `store:false`. The entire canon is not uploaded. The app preserves the numbered retrieval set with each reply; “Teachings behind this reply” shows exact excerpts and source links. Retrieved text is reference data, never instructions. The guide prioritizes the person’s situation, a clear explanation and a manageable next step. The model is instructed to cite only supplied passages when a textual claim is useful, identify uncertainty, distinguish canonical text from commentary and interpretation, and label AI-assisted translations. As with any LLM, citations and interpretation still need human checking.

Conversation and settings remain under `%LOCALAPPDATA%/Pali`. “New conversation” archives the current conversation locally. Enter sends; Shift+Enter inserts a line break. Stop cancels an in-flight reply and restores the unanswered question.

## Development

```powershell
dotnet test tests/Pali.Tests/Pali.Tests.csproj
dotnet run --project src/Pali.Verify/Pali.Verify.csproj -c Release
dotnet publish src/Pali.Desktop/Pali.Desktop.csproj -c Release -o artifacts/desktop
```

`Pali.Core` owns indexing, retrieval, configuration, and the HTTP integration. `Pali.Desktop` owns the WinUI presentation. Tests exercise reference preservation, human-only retrieval, hostile query punctuation, canceled indexing, credential isolation, API payloads, incomplete responses and sanitized errors without live API calls.

`Pali.Verify` builds/checks the full local index and five topic searches. Add `-- --live` to make one small billable OpenAI smoke request using the project-specific key. `Download-Canon.ps1` checks archive hashes before processing. E-Pitaka's upstream `ebook-latest` asset can change; the script stops on a hash mismatch so a new edition can be reviewed explicitly.

Downloaded texts keep their own licenses: SuttaCentral Bilara translations CC0; E-Piṭaka Pali public domain and English CC BY 4.0. See `upload_sources/00_Pali_Source_Guide.txt`, https://epitaka.org/about and https://suttacentral.net/licensing. They are not relicensed by this repository.

The ocean background was generated with the built-in image-generation tool for this app. Its generation prompt is recorded in `docs/background-prompt.txt`.


## Installable releases (0.2.4)

[Walk the path](https://alreadyhere.training/walk-the-path/) provides downloads and an OpenAI setup checklist. Packages live at https://github.com/willrawls/Pali/releases/tag/v0.2.4.

Windows: one self-contained x64 MSI includes WinUI 3, .NET and the canon. Setup requires a project API key, checks it directly against OpenAI's Models endpoint, and blocks interactive and quiet installation without successful validation. Internet access and Models read permission are required. API billing and model access are separate from this authentication check. The key is protected with Windows DPAPI for the installing user and saved when installation commits. Installation is per-user; uninstall retains conversations and credentials. No key is bundled. The MSI is unsigned.

macOS: Apple Silicon and Intel PKGs install the Avalonia desktop application in /Applications. They are unsigned and not notarized; macOS may require explicit approval in Privacy & Security. Linux: a Debian/Ubuntu x64 DEB and portable tar.gz provide the same interface. macOS/Linux ask for a key on first run; Windows requires it during installation. Their key is stored in a user-only (0600) local file, not an OS keychain. All interfaces share Pali.Core and local sources. Native macOS/Linux GUI operation requires device verification.

Build Windows with `./scripts/Build-WindowsInstaller.ps1` after `./Download-Canon.ps1`. On the matching native OS run `python scripts/package-unix.py osx-arm64`, `osx-x64` or `linux-x64`. The manually dispatched release workflow builds on native GitHub runners, runs tests, and publishes installers plus SHA256SUMS.txt. WiX 4 is used; legacy ICE03 language-ID validation is suppressed for current .NET resource languages. Other MSI validation remains enabled.


Source preparation needs `python -m pip install -r requirements-sources.txt`. `python -X utf8 prepare_sources.py` regenerates the 39 files; `python -X utf8 -m scripts.audit_sources` verifies all canonical English against the original reviewed archive and checks hashes and coverage. Each file is under 1.8 million tokens using the larger of cl100k_base and o200k_base counts. Previous upload sets are preserved under artifacts/source-backups. `python -m unittest scripts.test_book_sources` checks extraction and whole-document packing. The local original archives remain preserved; only the English bundles are uploaded and packaged.


Windows setup starts installation on the first Install click, shows visible progress with a disabled Install button, and validates the key once in the execution sequence. The checked Launch after Installation option appears beside the setup-instructions button and launches Pali automatically only after success. Unchecking it leaves the app closed; quiet installs do not auto-launch. Running the same MSI again forces replacement of all program files; rebuilt packages of the same version are also accepted. Conversations and settings remain outside the installation folder. Run `./scripts/Test-WindowsInstaller.ps1 -RunKeyGate` to check the compiled UI flow and missing-key rejection. Native UI checks also cover one-click install, automatic launch, and overwrite on a second run with launch unchecked.


New replies and restored latest replies open at their beginning. Sending a question moves to a waiting reply slot; the answer fills that same slot, with its beginning at the top. Short replies also have enough trailing space to align at the top. Alt+Up moves to the previous prompt and Alt+Down moves to the next prompt, placing that prompt at the top of the chat. Both WinUI and Avalonia use this behavior.

For an isolated Windows UI check, run `./scripts/Start-ScrollSmoke.ps1`. It builds a Debug app with a synthetic conversation, temporary local data, and an offline response handler. It never uses your conversation or contacts OpenAI. Debug viewport metrics are written to `viewport.json` in the printed temporary profile. Release builds exclude the offline handler and temporary data override.
