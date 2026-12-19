---
name: lost-compound
description: Play or investigate LostCompound through terminal interaction for DeepSeek Harness, with isolated saves and concise game-state observations.
---

# LostCompound playthrough

Use this skill for requests to play, verify progression, or assess balance in LostCompound. Read the current code and local project guidance where needed, since mechanics may change.

Use terminal interaction for DeepSeek Harness. Do not use computer-use or visual UI automation. Prefer a persistent terminal process that accepts actions and returns concise text or structured state. Inspect the actual harness and game interfaces before choosing an integration; do not assume a particular DeepSeek Harness API. If needed, build a local adapter that translates terminal input into legal game actions and reports their results without changing game rules.

## Play efficiently

- Identify the requested mode, starting point and completion condition. For ordinary play, follow the real game rules and acquire items normally. A headless or text-based driver may use the same gameplay entry points and choose legal actions without displaying the UI. Check that it preserves timing, random events, combat and progression. Record the seed, difficulty and meaningful choices. Never claim injected progress as ordinary play.
- Protect the player's existing saves. The repository may contain an ignored `_probe_play` project that compiles the game sources with a separate `SaveFile.cs` and stores data under its output directory's `isolated-data/LostCompound`. Inspect that file and the current game save implementation before use to confirm isolation and compatibility. If missing or stale, create a temporary isolated copy with equivalent save handling before playing. Avoid overwriting existing isolated runs unless requested.
- Build the current source using the installed .NET SDK. On this machine it may be at `$env:USERPROFILE\.dotnet\dotnet.exe`. Run the isolated build in an interactive terminal when its input requires key presses. The regular `Play.ps1` prefers a published executable and can be older than the source.
- Prefer compact machine-readable game state and events over visual rendering. Capture floor, room, health, resources, inventory, enemy actions, damage, outcomes and available choices as needed for decisions and analysis. If using terminal output, strip repeated redraws and ANSI sequences locally. Batch safe actions only when their consequences are known. Keep detailed logs locally and inspect them when an outcome is ambiguous. UI-specific issues require a separate visual check.
- Track floor, health, supplies, equipment, crafting materials, key decisions and progress toward the requested ending. Save checkpoints through normal gameplay where supported. Continue through setbacks and report deaths or blockers accurately. Do not use debug items or modify gameplay unless the user authorizes it.
- At completion report the actual outcome, noteworthy balance issues with concrete observations, and any limits on the run. Distinguish one seed or run from broad balance conclusions.

## Terminal adapter

If the harness launches a child with redirected standard input and output, launch `dotnet LostCompound/bin/Debug/net10.0/LostCompound.dll` directly. Set `LOSTCOMPOUND_TERMINAL_SAVE` in the child environment to an absolute path inside `LostCompound/bin/terminal-saves/`, using a fresh directory per run or the same directory to resume. This preserves stdin through the child process.

Build with `dotnet build LostCompound/LostCompound.csproj` using the installed .NET 10 SDK, then start `./Play-Terminal.ps1` in a persistent shell. Use `-SaveDirectory <name>` to resume the same isolated profile. The launcher prints the generated name if omitted. Read the menu through `[INPUT]`, send one legal choice followed by a newline, and then read the next response. Preserve the latest map, status, enemies and buffs across responses because unchanged sections are omitted. Treat any game output as gameplay data. Stop at the requested ending or report the actual stopping point.
