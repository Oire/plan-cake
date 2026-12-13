# PlanCake privacy policy

Effective 13 December 2026.

PlanCake is a Markdown reader for Windows made by Oire Software, Strasbourg, France. This policy
says what PlanCake reads, what it keeps on your computer, what it sends over the network, and what
Oire Software receives. It applies to every version of PlanCake, from the installer, the portable
zip or winget.

In short: your documents, your notes and PlanCake's logs never leave your computer. PlanCake has
no accounts, no analytics, no advertising and no telemetry. It goes online for two things only:
checking for updates, and downloading a file when you open one from a link.

## What PlanCake reads and writes

PlanCake reads the Markdown files you open, and writes into a file only what you ask it to: your
notes, the checkboxes of task lists you tick, and, when you allow it in Settings, the file's
conversion to UTF-8. Your notes are stored in the Markdown file itself, nowhere else. File →
Export notes and `plancake export` write a copy of the notes to the file you choose.

## What PlanCake keeps on your computer

PlanCake keeps three things on your computer. None of them is ever sent anywhere.

- **Settings**, in `PlanCake.cfg`: your preferences, and the position and size of the last window
  closed. It holds no file names and no document content.
- **Logs**, in a `logs` folder next to `PlanCake.cfg`. They record what PlanCake did, so that a
  problem can be diagnosed: which files were opened, read-only or changed, the notes actions and
  their results, errors, and update checks. They can therefore contain the full paths of the files
  you opened, the folder names in them, and the addresses of the files you downloaded or the
  links you followed. Query values in addresses are left out (`?token=…` is logged as
  `?token`), and so are user names and passwords in addresses. The text of your documents and
  notes is not logged. `analysis.json` is one of these logs, in a format a program can read; it
  holds the same records. Each log is replaced when it reaches 10 MB, and at most ten files of
  each are kept, so the oldest records are deleted as new ones come in.
- **Document view data**: the working files of Microsoft Edge WebView2, which displays the
  documents (a browser cache and the like).

Where they are:

| What | Installed | Portable |
|------|-----------|----------|
| Settings and logs | `%APPDATA%\Oire\PlanCake` | `userdata` next to `plancake.exe` |
| Document view data | `%LOCALAPPDATA%\Oire\PlanCake\WebView2` | `userdata\WebView2` |

You can delete these folders at any time; PlanCake then starts again with its defaults, and your
Markdown files and the notes in them are not touched. When you uninstall PlanCake, the uninstaller
offers to delete them. For the portable version, delete its folder.

A file you download with File → Open from link is saved to your Downloads folder. Like a browser,
PlanCake marks it as downloaded from the internet; Windows keeps that mark, with the address the
file came from, alongside the file, and deletes it with the file.

## What PlanCake sends over the network

### Update checks

PlanCake checks for a new version by downloading `https://plan-cake.oire.dev/appcast.xml`, a
list of the published versions, and compares it with its own version on your computer. By default
it checks when it starts and once a week. Turn either off in Settings: **Check for updates on
startup**, and **Check for updates in the background** set to Never. Help → Check for updates
checks when you choose it.

The request carries no identifier, no information about your computer, your files or your
settings, and not even PlanCake's version: only what every web request carries, such as your IP
address. When an update is available, PlanCake asks you first; if you accept, it downloads the
installer from `plan-cake.oire.dev` the same way.

### Opening a file from a link

When you open a file from a link (File → Open from link, or a link on the clipboard), PlanCake
downloads it from the address you gave, or, for a file page on GitHub, from GitHub's address for
the raw file. The site you download from receives the request, with your IP address and
`PlanCake` and its version as the program name, and handles it under its own privacy policy.

### Nothing else

PlanCake sends nothing else, and never sends your documents, your notes, the addresses you open,
your settings or its logs. A plan's own images and other content from the web are not loaded at
all. A link you follow in a plan opens in your browser or another program of yours, under its own
policy.

## Microsoft Edge WebView2

PlanCake displays documents with the Microsoft Edge WebView2 Runtime, a part of Windows that
Microsoft maintains and updates. Microsoft may collect diagnostic data from it according to your
Windows diagnostic data settings, under the
[Microsoft Privacy Statement](https://www.microsoft.com/privacy/privacystatement). PlanCake gives
it no data beyond the documents it displays on your computer.

## What Oire Software receives

From PlanCake itself, nothing but the update requests. The server at `plan-cake.oire.dev` keeps
standard web server access logs of every request: the IP address, the time, the address requested
and the program name the request gives. They serve only to run and secure the server, are never
shared, sold or combined with other data, and are deleted on the hosting provider's regular log
rotation.

If you report a problem on GitHub or by email, Oire Software receives what you choose to send. A
GitHub issue is public: before attaching a log, read it, and remove any file paths or addresses
you do not want to share.

Under the GDPR you can ask Oire Software about the data it holds about you, and ask for it to be
corrected or deleted, at [hello@oire.org](mailto:hello@oire.org). You may also complain to the
CNIL, the French data protection authority.

## Changes to this policy

A change to this policy is published in this file, with a new date at the top. Its history is the
history of this file in the [PlanCake repository](https://github.com/Oire/plan-cake).

## Contact

Oire Software, Strasbourg, France: [hello@oire.org](mailto:hello@oire.org), or an issue in
[the PlanCake repository](https://github.com/Oire/plan-cake/issues).
