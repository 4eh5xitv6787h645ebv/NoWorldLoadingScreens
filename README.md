# No World Loading Screens

Removes Stardew Valley's black fade/loading transition when the player crosses between ordinary world locations.

## What it changes

- Normal world warps hand off directly from the old location to the new one on the next game update.
- If a multiplayer client must wait for location data from the host, the last complete world frame stays visible instead of the vanilla `Loading...` screen.
- Cutscene/event fades, forced remote events, save loading, and overnight transitions are preserved because those fades are part of game logic rather than ordinary map loading.

The game still has to execute each destination's entry/reset code. A very heavy mod can therefore cause a real frame-time hitch, but there is no artificial black fade around it.

## Compatibility target

- Stardew Valley 1.6.15
- SMAPI 4.5.2 fork commit `c852e7b66977f0b03b2a6f974a9807b75329c782`
- That commit is the direct parent of the fork's `.NET 10` commit `42c399fbaf70d6a780ff89eacda0d655cc27dd24`.

## Install

Copy the `NoWorldLoadingScreens` release folder into the game's `Mods` folder, then launch through SMAPI.

## Build and verify

Clone the repository with its pinned SMAPI submodule, then build from the repository root:

```sh
git clone --recurse-submodules https://github.com/4eh5xitv6787h645ebv/NoWorldLoadingScreens.git
cd NoWorldLoadingScreens
dotnet build -c Release -p:CopyToGameFolder=false
```

The SMAPI build automatically detects the local Stardew Valley installation. The verifier applies every Harmony patch against the installed Stardew Valley assembly and checks both the instant ordinary-warp behavior and preservation of event fades:

```sh
dotnet publish verify/NoWorldLoadingScreens.Verify.csproj -c Release -r linux-x64 --self-contained true -p:CopyToGameFolder=false -o /tmp/no-world-loading-verifier
/tmp/no-world-loading-verifier/NoWorldLoadingScreens.Verify
```
