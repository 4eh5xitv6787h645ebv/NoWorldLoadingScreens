using System;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.BellsAndWhistles;

namespace NoWorldLoadingScreens;

/// <summary>Harmony patches for warp fades and their multiplayer loading fallback.</summary>
internal static class WarpTransitionPatches
{
    private const float FadeCompletionAlpha = 1.2f;
    private static IMonitor Monitor = null!;

    public static void Initialize(IMonitor monitor)
    {
        Monitor = monitor;
    }

    /// <summary>Get whether this is an ordinary world warp whose fade can safely be removed.</summary>
    private static bool IsOrdinaryWorldWarp(ScreenFade fade)
    {
        return Context.IsWorldReady
            && Game1.locationRequest is not null
            && Game1.currentLocation is not null
            && !Game1.eventUp
            && !Game1.eventOver
            && !Game1.newDay
            && !Game1.warpingForForcedRemoteEvent
            && !fade.globalFade
            && !fade.nonWarpFade
            && fade.fadeToBlack
            && fade.fadeIn;
    }

    /// <summary>Capture the current world before the game starts mutating it for a warp.</summary>
    [HarmonyPatch]
    private static class PerformWarpFarmerPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(Game1),
                "performWarpFarmer",
                new[] { typeof(LocationRequest), typeof(int), typeof(int), typeof(int) }
            ) ?? throw new MissingMethodException(typeof(Game1).FullName, "performWarpFarmer");
        }

        private static void Prefix()
        {
            if (!Game1.IsClient || !Context.IsWorldReady || Game1.currentLocation is null || Game1.eventUp || Game1.eventOver || Game1.newDay || Game1.warpingForForcedRemoteEvent)
                return;

            try
            {
                FrozenWorldFrame.ArmCurrentScreen();
            }
            catch (Exception ex)
            {
                Monitor.Log($"Couldn't preserve the last world frame for a delayed multiplayer warp. The warp will still be instant when the destination is locally available.\n{ex}", LogLevel.Warn);
                FrozenWorldFrame.ClearCurrentScreen();
            }
        }
    }

    /// <summary>Capture an armed multiplayer fallback after the complete old world frame is rendered.</summary>
    [HarmonyPatch]
    private static class DrawPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Game1), "Draw", new[] { typeof(GameTime) })
                ?? throw new MissingMethodException(typeof(Game1).FullName, "Draw");
        }

        private static void Postfix(Game1 __instance)
        {
            try
            {
                FrozenWorldFrame.CaptureIfArmed(__instance);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Couldn't preserve the last world frame for a delayed multiplayer warp. The warp will still be instant when the destination is locally available.\n{ex}", LogLevel.Warn);
                FrozenWorldFrame.ClearCurrentScreen();
            }
        }
    }

    /// <summary>Advance a normal warp fade to its handoff point in one update.</summary>
    [HarmonyPatch(typeof(ScreenFade), nameof(ScreenFade.UpdateFade))]
    private static class UpdateFadePatch
    {
        private static void Prefix(ScreenFade __instance, out bool __state)
        {
            __state = IsOrdinaryWorldWarp(__instance);
            if (__state)
                __instance.fadeToBlackAlpha = FadeCompletionAlpha;
        }

        private static void Postfix(ScreenFade __instance, bool __state, bool __result)
        {
            if (!__state || !__result)
                return;

            // A local destination is ready: expose the new world on this same frame and restore
            // the movement state which vanilla normally restores after fading back in.
            if (Game1.locationRequest is null && Game1.currentLocation is not null)
            {
                __instance.fadeToBlackAlpha = 0f;
                __instance.fadeToBlack = false;
                __instance.fadeIn = false;

                if (!Game1.eventUp)
                    Game1.player.CanMove = true;

                FrozenWorldFrame.ClearCurrentScreen();
            }
            // A remote host still owes us the location data. Keep the fade itself transparent;
            // DrawLoadScreenPatch will show the frozen previous world instead of "Loading...".
            else if (Game1.currentLocation is null)
            {
                __instance.fadeToBlackAlpha = 0f;
                __instance.fadeToBlack = false;
                __instance.fadeIn = false;
            }
        }
    }

    /// <summary>Replace the multiplayer location wait screen with the last complete world frame.</summary>
    [HarmonyPatch(typeof(Game1), nameof(Game1.DrawLoadScreen))]
    private static class DrawLoadScreenPatch
    {
        private static bool Prefix(Game1 __instance)
        {
            if (Game1.gameMode != Game1.playingGameMode || Game1.currentLocation is not null)
                return true;

            Texture2D? frame = FrozenWorldFrame.Get(__instance.instanceId);
            if (frame is null || frame.IsDisposed)
                return true;

            GraphicsDevice device = Game1.graphics.GraphicsDevice;
            device.Clear(Color.Black);

            Game1.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp);
            Game1.spriteBatch.Draw(frame, device.Viewport.Bounds, Color.White);
            Game1.spriteBatch.End();
            return false;
        }
    }
}
