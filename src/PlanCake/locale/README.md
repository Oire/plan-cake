# Localization

This directory holds PlanCake's translations: `messages.pot`, the template of every translatable
string, and one `PlanCake.po` per language, in a folder named for its code, such as
`de/PlanCake.po`. The build compiles each catalog with `msgfmt` and embeds it in `plancake.exe`,
so there are no `.mo` files to compile by hand or to ship. **`.resx` is not used.**

## Prerequisites

Install gettext's tools, which the build uses to compile the catalogs and to merge new strings
into them:

```powershell
winget install mlocati.GetText
```

## Updating the catalogs

After adding or changing text wrapped in `_()`, `_n()`, `_p()` or `_pn()`, extract the strings into
`messages.pot` and merge them into every `PlanCake.po`:

```powershell
dotnet build src/PlanCake/PlanCake.csproj -t:WxKitUpdateCatalogs
```

New strings arrive untranslated, with an empty `msgstr`. Translate them in each `PlanCake.po`.

## Rules

- **No fuzzy entries.** A fuzzy entry is a guess, not a translation: `msgfmt` leaves it out of the
  compiled catalog, so the app quietly shows English and nobody notices for months.
- **Menu mnemonics must be unique per menu level in every catalog**, and so must those of a dialog.
  A duplicate `&` letter makes the key cycle between the two instead of acting, on that locale only.
- Adding a language touches more than the catalog: a `WxKitCatalog` item and
  `<SatelliteResourceLanguages>` in the `.csproj`, `LanguageList.SupportedCodes`,
  `LegacyEncoding.CodePageOf`, `help/<code>/manual.html` plus `help/glossaries/<code>.json`, and
  `installer/Languages/Custom.<code>.isl` plus a `[Languages]` line in `plancake.iss`. The
  interface-language list follows the embedded catalogs by itself. See CLAUDE.md → Localization.

`dotnet test` checks all of this: a missing or empty translation, a fuzzy entry, a placeholder that
the source does not have, and a duplicate mnemonic in any menu or dialog each fail it.
