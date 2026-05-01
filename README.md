# Cuphead AutoFire

BepInEx mod for Cuphead that inverts the fire button: weapons fire automatically when the button is **not** held, and stop when it **is** held. Works in both ground and plane levels.

## Requirements

- Cuphead (Steam)
- Linux with Proton (other platforms untested)
- [just](https://github.com/casey/just) — task runner

## Install BepInEx (one-time)

```sh
just setup-bepinex
```

Then in Steam → Cuphead → Properties → Launch Options:

```
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

## Build & install the mod

```sh
just debug      # debug build → deploys to BepInEx/plugins/
just release    # release build → deploys to BepInEx/plugins/
```

Override the game path if needed:

```sh
CUPHEAD_DIR=/path/to/Cuphead just debug
```

Package or publish a release build:

```sh
just package    # builds release DLL and creates CupheadAutoFire.zip
just publish v1.0.0   # builds, zips, creates GitHub release
just upload v1.0.0     # uploads the zip to an existing GitHub release
```

## How it works

Four Harmony patches in `plugin/Patches.cs`:

1. **`CommonFireButtonPatch`** — transpiler applied to 8 methods (both managers); negates every `GetButton(3)` / `GetButtonDown(3)` IL call.
2. **`HandleWeaponFiringPatch`** — same transpiler with `skipCount: 1` to leave the charm_EX trigger untouched.
3. **`OnRevivePatch`** — postfix that sets `IsShooting = true` on revive so auto-fire resumes immediately.
4. **`CheckBasicPatch`** — direct prefix replacement for `PlanePlayerWeaponManager.CheckBasic`, matching the reference mod's plane-fire behavior.

The `src/` folder contains the decompiled vanilla and modded `Assembly-CSharp.dll`; `git diff HEAD~1 HEAD -- src/` shows the original DLL edits that these patches reproduce.
