# Pali

A native Windows WinUI 3 conversation space for studying Theravada Buddhism with the local Pali Canon and OpenAI. Venerable Sāgara is a fictional AI scholar persona, clearly identified as an AI companion, never a real ordained monk.

## Run

Windows 11 x64, .NET 10 runtime/SDK (or newer SDK with .NET 10 targeting support). A fresh clone also needs Python 3 to prepare the canon. The local installation already includes the downloaded canon.

```powershell
./Download-Canon.ps1 # Fresh clone only; approximately 365 MB of downloaded archives
./Start-Pali.ps1 -Build
```

The app runs unpackaged with its Windows App SDK dependencies beside the executable. Build output is `artifacts/desktop`. Keep this inside the project or set `PALI_HOME` to the canon folder.

Put the project-specific `OPENAI_API_KEY` in `.env.local`. This file is excluded from Git and never copied into build output. The app deliberately does not fall back to an unrelated global environment key. Select a model available to your OpenAI project in Settings; default is `gpt-5.4`.

## Canon and answers

The existing `upload_sources` directory supplies 26 bilingual root-canon files, 13 human-English translation files, and a provenance guide. Those downloaded files are local data, excluded from Git. They can be regenerated from the existing downloaded archives using `python prepare_sources.py`.

On first launch, SQLite FTS5 builds a local index under `%LOCALAPPDATA%/Pali`. It preserves source-file names, book/translation references and segment markers. It prefers human English translations and provides an optional human-only filter. AI-assisted English from E-Piṭaka stays clearly labeled alongside its original Pali. Book boundaries use the downloaded `===== ... =====` markers; a split-file continuation falls back to its source filename until the next book marker. Search uses lexical matching and a small Pali glossary, not semantic embeddings or an exhaustive scholarly search.

Each question sends up to 12 recent conversation turns and eight retrieved excerpts to OpenAI's Responses API with `store:false`. The entire canon is not uploaded. The app preserves the numbered retrieval set with each reply; “View retrieved passages” shows exact excerpts and source links. Retrieved text is reference data, never instructions. The model is instructed to cite only supplied passages, identify uncertainty, distinguish canonical text from commentary and interpretation, and label AI-assisted translations. As with any LLM, citations and interpretation still need human checking.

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
