using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using Microsoft.Xna.Framework;
using NoWorldLoadingScreens;
using StardewValley;
using StardewValley.BellsAndWhistles;

const string owner = "Jake.NoWorldLoadingScreens.Verifier";

MethodInfo Require(Type type, string name, BindingFlags flags, params Type[] parameters)
{
    MethodInfo? method = type.GetMethod(name, flags, binder: null, parameters, modifiers: null);
    return method ?? throw new MissingMethodException(type.FullName, name);
}

MethodInfo performWarp = Require(
    typeof(Game1),
    "performWarpFarmer",
    BindingFlags.Static | BindingFlags.NonPublic,
    typeof(LocationRequest), typeof(int), typeof(int), typeof(int)
);
MethodInfo draw = Require(
    typeof(Game1),
    "Draw",
    BindingFlags.Instance | BindingFlags.NonPublic,
    typeof(GameTime)
);
MethodInfo updateFade = Require(
    typeof(ScreenFade),
    nameof(ScreenFade.UpdateFade),
    BindingFlags.Instance | BindingFlags.Public,
    typeof(GameTime)
);
MethodInfo drawLoadScreen = Require(
    typeof(Game1),
    nameof(Game1.DrawLoadScreen),
    BindingFlags.Instance | BindingFlags.Public,
    typeof(GameTime), typeof(Microsoft.Xna.Framework.Graphics.RenderTarget2D)
);

Harmony harmony = new(owner);
try
{
    harmony.PatchAll(typeof(ModEntry).Assembly);

    foreach (MethodInfo target in new[] { performWarp, draw, updateFade, drawLoadScreen })
    {
        Patches? patches = Harmony.GetPatchInfo(target);
        if (patches is null || !patches.Owners.Contains(owner))
            throw new InvalidOperationException($"Harmony didn't apply a patch to {target.DeclaringType?.FullName}.{target.Name}.");

        Console.WriteLine($"verified {target.DeclaringType?.FullName}.{target.Name}");
    }

    PropertyInfo worldReady = typeof(StardewModdingAPI.Context).GetProperty(nameof(StardewModdingAPI.Context.IsWorldReady))
        ?? throw new MissingMemberException(typeof(StardewModdingAPI.Context).FullName, nameof(StardewModdingAPI.Context.IsWorldReady));
    FieldInfo playerField = typeof(Game1).GetField("_player", BindingFlags.Static | BindingFlags.NonPublic)
        ?? throw new MissingFieldException(typeof(Game1).FullName, "_player");

    worldReady.SetValue(null, true);
    Game1.game1 = (Game1)FormatterServices.GetUninitializedObject(typeof(Game1));
    playerField.SetValue(null, FormatterServices.GetUninitializedObject(typeof(Farmer)));
    Game1.eventUp = false;
    Game1.eventOver = false;
    Game1.newDay = false;
    Game1.warpingForForcedRemoteEvent = false;
    Game1.currentLocation = (GameLocation)FormatterServices.GetUninitializedObject(typeof(GameLocation));
    Game1.locationRequest = new LocationRequest("VerifierDestination", false, (GameLocation)FormatterServices.GetUninitializedObject(typeof(GameLocation)));

    int ordinaryHandoffs = 0;
    ScreenFade ordinaryFade = new(
        onFadeToBlack: () =>
        {
            ordinaryHandoffs++;
            Game1.currentLocation = Game1.locationRequest!.Location;
            Game1.locationRequest = null;
            return true;
        },
        onFadeIn: () => { }
    )
    {
        fadeToBlack = true,
        fadeIn = true,
        fadeToBlackAlpha = 0f
    };

    bool ordinaryResult = ordinaryFade.UpdateFade(new GameTime(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16)));
    if (!ordinaryResult || ordinaryHandoffs != 1 || ordinaryFade.fadeToBlack || ordinaryFade.fadeToBlackAlpha != 0f || !Game1.player.CanMove)
        throw new InvalidOperationException("The patched ordinary warp did not complete invisibly in one update.");
    Console.WriteLine("verified ordinary warp completes without a black fade");

    Game1.eventUp = true;
    Game1.locationRequest = new LocationRequest("VerifierEventDestination", false, (GameLocation)FormatterServices.GetUninitializedObject(typeof(GameLocation)));
    int eventHandoffs = 0;
    ScreenFade eventFade = new(
        onFadeToBlack: () =>
        {
            eventHandoffs++;
            return true;
        },
        onFadeIn: () => { }
    )
    {
        fadeToBlack = true,
        fadeIn = true,
        fadeToBlackAlpha = 0f
    };

    bool eventResult = eventFade.UpdateFade(new GameTime(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16)));
    if (eventResult || eventHandoffs != 0 || !eventFade.fadeToBlack || eventFade.fadeToBlackAlpha >= 1f)
        throw new InvalidOperationException("The mod incorrectly skipped a gameplay event fade.");
    Console.WriteLine("verified gameplay event fade is preserved");

    Game1.eventUp = false;
    Game1.locationRequest = null;
    Game1.currentLocation = null;
    worldReady.SetValue(null, false);
}
finally
{
    harmony.UnpatchAll(owner);
}
