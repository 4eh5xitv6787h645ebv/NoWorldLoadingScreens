using System;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;

namespace NoWorldLoadingScreens;

/// <summary>Removes the visual loading transition around ordinary world warps.</summary>
public sealed class ModEntry : Mod
{
    private Harmony? Harmony;

    /// <inheritdoc />
    public override void Entry(IModHelper helper)
    {
        try
        {
            WarpTransitionPatches.Initialize(this.Monitor);

            this.Harmony = new Harmony(this.ModManifest.UniqueID);
            this.Harmony.PatchAll(typeof(ModEntry).Assembly);

            helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
            helper.Events.GameLoop.ReturnedToTitle += this.OnReturnedToTitle;

            this.Monitor.Log("World warp loading screens are disabled.", LogLevel.Info);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"Couldn't apply the no-loading-screen patches. The mod will be disabled.\n{ex}", LogLevel.Error);
            this.Harmony?.UnpatchAll(this.ModManifest.UniqueID);
            FrozenWorldFrame.ClearAll();
        }
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        FrozenWorldFrame.ReleaseCompletedWarp();
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
    {
        FrozenWorldFrame.ClearAll();
    }
}
