# Workspace Rules (aiBA)

## Silent Browser Testing (Mandatory Default)

Unless the user explicitly asks to test or debug audio/BGM/SFX/voice:

1. **Always mute before triggering any gameplay or user gesture** that unlocks WebAudio/media playback.
2. **Playwright / headless browser scripts**: Always pass `--mute-audio` when launching Chromium and preload `scripts/silence-browser.js` via `context.addInitScript(...)` (or inject `scripts/silence-browser.js` before calling `ensureAudio` / `beginLastShot` / starting any mode).
3. **Interactive / `browser` subagent verification**: Explicitly instruct the `browser` subagent to click the in-page mute/sound button (top-right sound icon) **immediately after page load and before clicking into any game mode or triggering audio**, and never unmute unless testing audio.

## Aesthetics, Scene & 3D Craft Reference (Read Before Visual/Animation Work)

Before creating or modifying any court, venue, lighting, material, camera presentation, or character animation, read [docs/AESTHETICS_AND_CRAFT_GUIDE.md](docs/AESTHETICS_AND_CRAFT_GUIDE.md).
It is a living reference (not a rigid blocker — bold new explorations may intentionally depart from it), capturing hard-won project standards such as:
- **No "vacuum bubble" fog**: Keep continuous atmospheric fog/haze across court & players on all Earth venues (`fog.near` close to camera) so foreground and environment share the same air.
- **Authentic materials & wear**: Reuse `src/rendering/court.js` (`makeCourtTexture`) for NBA staggered maple strips; use organic weathered PBR & subtle seams rather than clean/uniform/grid-like surfaces.
- **Respect curated assets**: Keep T-stage poses (e.g. `dunk_air_jordan`) and unified Mixamo locomotion (`common_run.json`, `common_backstep.json`) as authoritative defaults.
- **Visual self-check**: Always render and visually inspect actual gameplay screenshots (muted) and run `node scripts/stamp-versions.js && node scripts/check.js`.
