# Changelog

All notable changes to PlanCake are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions have four parts, `X.Y.Z.N`,
set by GitVersion and never written by hand: a `vX.Y.Z` tag opens a development cycle, `N` counts
the commits since it, and a release is the commit tagged `vX.Y.Z.N`, with the version it builds
as. Until that tag exists, the changes wait under Unreleased. The release notes shown in the
update window come from `changelogs/<X.Y.Z>.md`.

## [Unreleased]

### Changed

- PlanCake's windows, menus and dialogs are now made with WxKit, a .NET binding to wxWidgets,
  instead of Windows Forms. They have the same controls, labels and keys as before, and are still
  the native ones of Windows.
- PlanCake needs only the .NET 10 Runtime, a smaller download than the .NET 10 Desktop Runtime,
  which contains it: if you have that one, there is nothing to install.
- The update window shows the release notes as plain text, which a screen reader reads line by
  line, and follows the interface language.
- The translations are part of `plancake.exe`; the `locale` folder beside it is gone.

## [1.2.1.14] - 2026-12-13

### Added

- A [privacy policy](PRIVACY.md): what PlanCake keeps on your computer, what it sends over the
  network, and what Oire Software receives.

### Fixed

- A link pasted from the clipboard is now written to the log without the values in its query,
  like every other address PlanCake logs.

### Changed

- The components PlanCake is built on are updated, among them the Markdown renderer (Markdig
  1.6), the document view (WebView2 SDK 1.0.4370), the command line (System.CommandLine 3) and
  logging (Serilog 4.4).

## [1.2.0.9] - 2026-11-04

### Changed

- **Signed by Oire Software**: the installer, its uninstaller and `plancake.exe` now carry Oire
  Software's digital signature ([#16](https://github.com/Oire/plan-cake/issues/16)). When you
  install, Windows' permission prompt names Oire Software as the verified publisher instead of
  an unknown one, and a file's Properties show the signature on the Digital Signatures tab.
  Windows SmartScreen may still warn for a while after a release; the manual's "Installing
  PlanCake" section explains what to check.
- The publisher shown in Windows' list of installed apps is now **Oire Software**, the
  company's name as registered and as the signature gives it.
- A screen reader now calls every task-list checkbox **"Done"**, followed by its state, instead
  of the task's first sentence. Reading a plan line by line, with Say All or on a braille
  display, you no longer hear the start of each task twice: "Done, check box, not checked, Write
  the tests".

## [1.1.0.8] - 2026-10-19

### Added

- **Plans in WSL**: a plan in a WSL distribution, or on a network share or drive, is now checked
  for outside changes about once a second, since Windows reports none for files in WSL, so a plan
  an AI assistant updates in WSL reloads as it does on a local disk. The manual's new "Plans in
  WSL" section gives the `pk` shell function that opens a plan from WSL.
- **Open Markdown files with PlanCake**: the installer lists PlanCake among the programs that
  open `.md` and `.markdown` files, in Open with and in Windows Settings → Default apps, without
  changing which program opens them. The new button in Settings → Advanced opens PlanCake's page
  in Default apps, where you make it the default.

### Changed

- **A shorter installer**: Setup no longer shows the Ready to Install page, which only repeated
  the choices just made. The button on the Select Additional Tasks page now says Install.

## [1.0.0.11] - 2026-10-04

The first release. PlanCake lets you read Markdown files comfortably and leave notes
right where they belong. It was made for the long implementation plans that AI coding assistants
write, and works with any Markdown file. It runs as a window, or without one from the command
line.

### Added

- **Read Markdown as a document**: real headings, lists, tables and code blocks instead of hash
  signs and asterisks, with GitHub-style tables, task lists, footnotes and more. Zoom from 50 to
  300 percent.
- **Leave notes on any block**: click a paragraph, heading, list item, table row or code block,
  or press Enter on it, and type a note. PlanCake writes it straight into the `.md` file, right
  after that block, between a pair of markers (`[usernote]` … `[/usernote]` by default). There
  is nothing to save and no side file.
- **Notes in the document and in a list**: notes show after their blocks, with the Markdown in
  them formatted, and in a notes list beside the document. Edit, delete, delete all, jump from
  note to note with F9 and Shift+F9, and undo and redo everything PlanCake writes.
- **Check off tasks**: task-list checkboxes toggle from the document and write `[x]` or `[ ]` to
  the file, after a question that can be turned off.
- **Open files every way**: from the command line, the Open dialog, drag and drop, the clipboard
  (a copied file or path), and a link, which is downloaded to the Downloads folder (GitHub file
  links work as they are). Links between Markdown files open in the same window, with Back and
  Forward.
- **One window per file**: opening a file that is already open brings its window to the front,
  so two windows never write into the same file.
- **Follows changes on disk**: when something else changes the file, PlanCake reloads it and
  keeps your reading position, or asks first if you prefer. A note is never written over a
  change you have not seen.
- **Safe with older files**: a file in a legacy encoding opens read-only unless you let PlanCake
  convert it to UTF-8, and a file whose encoding cannot be recognized is never changed.
- **Command line** for scripts and AI assistants: `plancake list` (text or JSON), `check` (exit
  code 3 while notes remain), `clear` and `export` to a standalone HTML page that carries its
  local pictures inside it, with other markers for a single run.
- **Keyboard, mouse and screen readers alike**: every action works from the keyboard alone and
  with the mouse, block-to-block movement with Alt+Shift+Down and Up Arrow, and status messages
  that screen readers speak wherever the focus is. Keyboard shortcuts are listed in the Help
  menu.
- **Settings** for the interface and document languages, the note markers, what Enter and a
  click do, confirmations, reloading and update checks, applied without a restart.
- **Six languages**: English, Russian, Ukrainian, French, Hebrew (with a right-to-left
  interface) and German, for the interface, the user manual (F1) and the installer. The
  document language is set apart from the interface language.
- **Automatic updates**, signed, with adjustable frequency.
- **Installer, portable zip and winget** (`Oire.PlanCake`). The installer puts `plancake` on the
  `PATH` and installs the .NET 10 Desktop Runtime and the WebView2 Runtime when missing.
- **Licenses**: PlanCake's license and the notices of the components it includes ship with it,
  and **Licenses** in About PlanCake opens them.

[Unreleased]: https://github.com/Oire/plan-cake/compare/v1.2.1.14...master
[1.2.1.14]: https://github.com/Oire/plan-cake/releases/tag/v1.2.1.14
[1.2.0.9]: https://github.com/Oire/plan-cake/releases/tag/v1.2.0.9
[1.1.0.8]: https://github.com/Oire/plan-cake/releases/tag/v1.1.0.8
[1.0.0.11]: https://github.com/Oire/plan-cake/releases/tag/v1.0.0.11
