# Security Policy

**Report vulnerabilities privately**: use the **Security** tab of this repository → *Report a vulnerability* (GitHub private security advisory). Do not open a public issue for exploitable bugs such as path traversal, privilege escalation, or archive-parser memory corruption — those get fixed before disclosure.

Only the latest 6.x release gets security fixes. Support for 4.x ended with 6.1.1.

Scope: the shell DLL runs inside `explorer.exe` and parses untrusted packages, so parser bugs there count as security issues. In the modern edition, `apkshellext share` and the app's Share page open a temporary HTTPS server on the local network, with a self-signed certificate made for each share (`share --http` turns encryption off); issues that expose files beyond the one being shared are in scope too.

For already-fixed issues this project tracks the upstream advisories of its bundled dependencies (e.g. libwebp CVE-2023-4863, fixed in 1.6.0 / release 3.1.0); [CHANGELOG.md](CHANGELOG.md) records each dependency security bump.

