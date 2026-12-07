# Workspace Rules (aiBA)

## iOS 迁移协作

在本地 `ios-version` 开工和交付时，先看 [iOS 迁移任务与提交总表](docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md)。任务负责人在同一行登记改动范围、交付证据、实际 Agent / Model、提交 SHA 和当前状态。每交付一项小改动就回填一次。

涉及玩家体验时，按 [iOS 逐项复刻与独立验收](docs/migration/IOS-PARITY-REVIEW.zh-CN.md) 工作。领单先固定冻结 Web 的操作、状态和可观察结果；交付时将同条件证据与候选构建交给独立复核人。总表同时记工程状态和体验判定。待补证、退回和原生差异各自保留，只有独立复核人能签署对应范围的体验通过。

## Before the First Edit (Mandatory)

1. **Read the development rules for every change.** Read this file and [the developer notes](docs/DEVELOPMENT.zh-CN.md). Read the latest handoff in [PROJECT_STATE.md](docs/PROJECT_STATE.md) when it is available in the checkout. Check the shared [project baseline](docs/CURRENT_STATE.md), confirm `index.html` as the game entry, check the working tree for existing edits, and choose how to verify the change before touching project files.
2. **Read the design guide before any change that may affect the player-facing visuals.** Read [the aesthetics and craft guide](docs/AESTHETICS_AND_CRAFT_GUIDE.md) before editing courts, venues, lighting, materials, cameras, character animation, or UI/HUD. This also applies to shared code that changes what the player sees. Identify the existing assets or conventions to reuse and the viewpoints to review. For substantial visual changes, capture muted baseline screenshots before editing so the result can be compared under the same conditions.
3. **State the scope and verification in one line before editing.** Then proceed with the authorized work. For example, “Update the castle deck material and compare muted before/after shots from the top of the key and the corner.”

## Silent Browser Testing (Mandatory Default)

Unless the user explicitly asks to test or debug audio/BGM/SFX/voice:

1. **Always mute before triggering any gameplay or user gesture** that unlocks WebAudio/media playback.
2. **Playwright / headless browser scripts**: Always pass `--mute-audio` when launching Chromium and preload `scripts/silence-browser.js` via `context.addInitScript(...)` (or inject `scripts/silence-browser.js` before calling `ensureAudio` / `beginLastShot` / starting any mode).
3. **Interactive / `browser` subagent verification**: Explicitly instruct the `browser` subagent to click the in-page mute/sound button (top-right sound icon) **immediately after page load and before clicking into any game mode or triggering audio**, and never unmute unless testing audio.

## Aesthetics, Scene & 3D Craft Reference (Read Before Visual/Animation Work)

The craft guide is a living reference. Intentional visual explorations may depart from its defaults. It documents project standards such as:
- **No "vacuum bubble" fog**: Keep continuous atmospheric fog/haze across court & players on all Earth venues (`fog.near` close to camera) so foreground and environment share the same air.
- **Authentic materials & wear**: Reuse `src/rendering/court.js` (`makeCourtTexture`) for NBA staggered maple strips; use organic weathered PBR & subtle seams rather than clean/uniform/grid-like surfaces.
- **Respect curated assets**: Keep T-stage poses (e.g. `dunk_air_jordan`) and unified Mixamo locomotion (`common_run.json`, `common_backstep.json`) as authoritative defaults.
- **Visual self-check**: Always render and visually inspect actual gameplay screenshots (muted) and run `node scripts/stamp-versions.js && node scripts/check.js`.

## PRs, Attribution and Releases

- Follow the [collaboration and release rules](docs/COLLABORATION.md). Put `Agent: <actual agent>` and then `Model: <actual model>` at the end of each contribution commit, and include the same trailer pair(s) in the PR merge commit body (`gh pr merge --merge --body ...`) so `--first-parent` history also records every contributor. Add one pair per contributor and use `none` for both fields on human-only commits. Enable `.githooks` locally (`git config --local core.hooksPath .githooks`) so missing trailers are blocked at commit time.
- Describe contributions, verification and pending checks in the PR. Keep individual contribution commits when merging.
- For player-facing changes, bump the game version, update [CHANGELOG.md](CHANGELOG.md), and validate the release. Register HTML changes in the [entry inventory](docs/HTML_ENTRIES.md).
