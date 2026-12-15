---
name: desktop-deployment
description: "Plan or verify SmartFashionInventory Windows startup, first run, managed services, packaging, updates, and multi-device deployment."
---

# Desktop deployment

- Map current startup, API health, app icon, shortcuts and the first-run server-address flow. Plan separate client and server artifacts. Desktop startup uses only the API endpoint and accepts trusted HTTPS. Keep database, Gemini and administrative bootstrap credentials on the server.
- For authorized work, define interactive and service run modes. Give the Windows Service an explicit least-privilege identity, scoped data/config access, bounded startup and recovery, safe logging, and documented backup and TLS renewal. Check service mode and foreground mode against separate test targets.
- Design installer and uninstaller behavior for permissions, shortcut/icon registration, repair and preservation of data/config/backups. Keep migration, app startup and data deletion as separately controlled actions. Define version compatibility, signed artifact/update verification, rollout and rollback with database compatibility.
- Verify runtime and prerequisites, clean installation on a test Windows device, startup without IDE or shell, connectivity loss/recovery, upgrade, uninstall and repeat install when available. Record unavailable checks.
- Review DevExpress licensing and redistribute only permitted artifacts after authorization. A setup plan or evaluation build is insufficient evidence of distribution rights.

Read [deployment decisions](../../../docs/ARCHITECTURE.md), [setup procedures](../../../docs/SETUP_GUIDE_TR.md), [Microsoft Windows Services](https://learn.microsoft.com/dotnet/core/extensions/windows-service) and the [DevExpress EULA](https://www.devexpress.com/Support/EULAs/winforms-controls.xml) as needed.
