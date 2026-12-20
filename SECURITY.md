# Security Policy / 安全策略

**Report vulnerabilities privately**: use the **Security** tab of this repository → *Report a vulnerability* (GitHub private security advisory). Do not open a public issue for exploitable bugs such as path traversal, privilege escalation, or archive-parser memory corruption — those get fixed before disclosure.

Scope: the shell DLL runs inside `explorer.exe` and parses untrusted packages, so parser bugs there count as security issues. In the modern edition, `apkshellext share` and the app's Share page open a temporary HTTP server on the local network; issues that expose files beyond the one being shared are in scope too.

For already-fixed issues this project tracks the upstream advisories of its bundled dependencies (e.g. libwebp CVE-2023-4863, fixed in 1.6.0 / release 3.1.0); the changelog on the releases page records each dependency security bump.

---

**请通过私密渠道报告漏洞**：在本仓库 **Security** 页 → *Report a vulnerability* 提交 GitHub 私密安全通告。路径穿越、提权、压缩包解析内存破坏类可利用漏洞请勿直接开公开 issue——修复会先于披露完成。

范围：外壳 DLL 运行在 `explorer.exe` 中并解析不受信任的安装包，因此其中的解析缺陷按安全问题处理。现代版中 `apkshellext share` 与应用的共享页面会在局域网开启临时 HTTP 服务；导致共享文件以外内容外泄的问题同样在范围内。

本项目的依赖安全升级（如 libwebp CVE-2023-4863 已于 1.6.0 / 3.1.0 修复）均记录在 Releases 的更新日志中。
