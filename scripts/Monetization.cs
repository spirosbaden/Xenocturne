using Godot;
using System;

namespace Xenocturne;

/// <summary>
/// Monetization stub. In development DebugBypass grants unlocks instantly.
///
/// To ship for real, replace RequestUnlockPack with:
///  - Android: Google Play Billing (e.g. godot-google-play-billing / plugin via GDExtension)
///  - iOS: Apple StoreKit 2 (via a native plugin / GDExtension)
/// The product id "unlock_pack_25" unlocks the next 25 tracks (GameState.PackSize).
/// </summary>
public static class Monetization
{
    public const string UnlockPackProduct = "unlock_pack_25";
    public static bool DebugBypass = true; // TODO: set false once real IAP is wired in

    public static void RequestUnlockPack(Action<bool> onResult)
    {
        if (DebugBypass)
        {
            GD.Print("[Monetization] DEBUG BYPASS: granting unlock pack.");
            onResult?.Invoke(true);
            return;
        }

        // TODO: real store integration goes here.
        GD.PrintErr("[Monetization] No store backend integrated yet.");
        onResult?.Invoke(false);
    }
}
