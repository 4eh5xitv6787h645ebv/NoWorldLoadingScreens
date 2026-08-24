using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace NoWorldLoadingScreens;

/// <summary>Stores one last rendered frame per local screen while a remote location is requested.</summary>
internal static class FrozenWorldFrame
{
    private static readonly Dictionary<int, Texture2D> Frames = new();
    private static readonly HashSet<int> ArmedScreens = new();

    /// <summary>Request a capture after the current screen's next complete draw.</summary>
    public static void ArmCurrentScreen()
    {
        ArmedScreens.Add(Context.ScreenId);
    }

    /// <summary>Capture the current back buffer if this screen is awaiting its post-warp-request frame.</summary>
    public static void CaptureIfArmed(Game1 game)
    {
        int screenId = game.instanceId;
        if (!ArmedScreens.Remove(screenId))
            return;

        // A local destination can finish before the next draw during catch-up updates. In that
        // case no multiplayer loading fallback is needed.
        if (Game1.locationRequest is null || Game1.currentLocation is null)
            return;

        GraphicsDevice device = Game1.graphics.GraphicsDevice;
        PresentationParameters presentation = device.PresentationParameters;
        Rectangle bounds = Context.IsSplitScreen
            ? game.localMultiplayerWindow
            : new Rectangle(0, 0, presentation.BackBufferWidth, presentation.BackBufferHeight);

        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;

        Color[] pixels = new Color[bounds.Width * bounds.Height];
        device.GetBackBufferData(bounds, pixels, 0, pixels.Length);

        Texture2D frame = new(device, bounds.Width, bounds.Height, false, SurfaceFormat.Color);
        frame.SetData(pixels);

        if (Frames.Remove(screenId, out Texture2D? previous))
            previous.Dispose();
        Frames[screenId] = frame;
    }

    /// <summary>Get a captured frame for a local screen.</summary>
    public static Texture2D? Get(int screenId)
    {
        return Frames.TryGetValue(screenId, out Texture2D? frame)
            ? frame
            : null;
    }

    /// <summary>Release the current screen's frame once no location request is outstanding.</summary>
    public static void ReleaseCompletedWarp()
    {
        if (Game1.locationRequest is null && Game1.currentLocation is not null)
        {
            if (!Game1.eventUp && Frames.ContainsKey(Context.ScreenId))
                Game1.player.CanMove = true;
            ClearCurrentScreen();
        }
    }

    /// <summary>Release the current local screen's captured frame.</summary>
    public static void ClearCurrentScreen()
    {
        int screenId = Context.ScreenId;
        ArmedScreens.Remove(screenId);
        if (Frames.Remove(screenId, out Texture2D? frame))
            frame.Dispose();
    }

    /// <summary>Release every captured frame.</summary>
    public static void ClearAll()
    {
        foreach (Texture2D frame in Frames.Values)
            frame.Dispose();
        Frames.Clear();
        ArmedScreens.Clear();
    }
}
