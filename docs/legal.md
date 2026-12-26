# Privacy Policy and Terms of Service

The texts are in `src/ApkShell.App/Strings/<language>/Resources.resw`, under the names that start with `Privacy` and `Terms`.
The app shows them on the pages opened from **About**. The site shows the English and Arabic ones.

They state facts about the program, so a change to any of these needs a look at the texts:

- network requests (`UpdateChecker`), links that open a browser, or `ShareServer`
- files under `%LOCALAPPDATA%\ApkShell`, the settings key, or what the logs contain
- what the Devices page reads, keeps or changes

After a change, in all three languages:

1. Set the new date in `LegalUpdated`.
2. Run `eng\build-legal-pages.ps1` in PowerShell 7 to write `docs/privacy*.html` and `docs/terms*.html` again.

In the strings, a line that starts with `- ` is a bullet, `**text**` is bold, and backticks mark a path or an address.
`LegalTextTests` checks that every section exists and that the site matches the app.
