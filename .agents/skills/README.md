# AI Coding Assistant Skills for `AdaskoTheBeAsT.Interop`

This directory ships reusable [Agent Skills](https://agentskills.io/) (`SKILL.md` + self-contained `references/`) that teach AI coding assistants how to write, migrate, isolate, and containerize native/COM interop code using `AdaskoTheBeAsT.Interop` (`6.0.0+`).

## Included skills

| Skill | When AI tools should use it |
| --- | --- |
| [`interop-native-api-migration`](interop-native-api-migration/SKILL.md) | Migrating `[DllImport]`, `[LibraryImport]`, `[UnmanagedFunctionPointer]`, or manual `GetRequiredUnmanagedFunction` code to `[NativeApi]` / `[NativeExport]`; mapping every string encoding (UTF-8, UTF-16, Windows ANSI `CP_ACP`, ASCII, Latin-1, Delphi `ShortString`, Fortran `CHARACTER*N`, `BSTR` / `AnsiBStr`, `VARIANT` / `SAFEARRAY`) and every native type (C/C++, Delphi, VB6/PowerBASIC, Fortran, Rust); implementing zero-allocation reverse-interop callbacks; resolving `ATI0001`–`ATI0019`. |
| [`interop-nanoserver-com-sta`](interop-nanoserver-com-sta/SKILL.md) | Running registration-free COM, dedicated STA worker pools, and isolated native DLLs on **Windows Nano Server 2025 (`ltsc2025`)** or `adaskothebeast/nanoserver` (x64 & x86), configuring `NanoServerOptions` / `NanoServerDataAccessCompatibility` / `ComStaRuntimeLease` / `StaWorkerHooks`, and troubleshooting Nano Server COM/STA errors. |
| [`interop-worker-isolation-and-pools`](interop-worker-isolation-and-pools/SKILL.md) | Scaling stateful native or COM DLLs across parallel workers with `IsolatedLibrarySet`, `WorkerSlotAllocator`, `PeImageEditor`, `LoadedModuleMemory`, `ExecutionWorkerPool<TSession>`, `LeasedExecutionSessionFactory`, `VersionedResourceProvider`, `ExecutionBudgetGate`, `ExecutionPipelineCoordinator`, and `win-x86` `LargeAddressAware`. |

## Installing in your project

Every skill directory is **self-contained** (all reference tables live under each skill's `references/` subfolder), so you can install them directly into any consumer repository:

### Universal Agent Skills CLI (`skills`)

```bash
npx skills add AdaskoTheBeAsT/AdaskoTheBeAsT.Interop
```

### Direct copy by AI tool

| AI Tool | Project-local folder | Personal / global folder |
| --- | --- | --- |
| **Factory Droid** | Auto-discovered from `.agents/skills/` (or copy to `.factory/skills/`) | `~/.factory/skills/` or `~/.agents/skills/` |
| **Claude Code** | `.claude/skills/` | `~/.claude/skills/` |
| **OpenAI Codex** | `.agents/skills/` | `~/.agents/skills/` |
| **GitHub Copilot (VS Code)** | `.agents/skills/` or `.github/skills/` | `~/.copilot/skills/` |
| **Cursor** | `.agents/skills/` or `.cursor/skills/` | `~/.cursor/skills/` |

Example copy from a clone of `AdaskoTheBeAsT.Interop` into a consumer repo (PowerShell):

```powershell
# Universal (.agents/skills — works in Droid, Codex, Copilot, Cursor)
Copy-Item -Recurse -Force ".\AdaskoTheBeAsT.Interop\.agents\skills\interop-*" ".\MyConsumerRepo\.agents\skills\"

# Claude Code (.claude/skills)
New-Item -ItemType Directory -Force ".\MyConsumerRepo\.claude\skills" | Out-Null
Copy-Item -Recurse -Force ".\AdaskoTheBeAsT.Interop\.agents\skills\interop-*" ".\MyConsumerRepo\.claude\skills\"
```
