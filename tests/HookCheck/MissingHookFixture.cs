// C# 7.3; Cuphead 1.3.4 GOG x64 / Unity 2017.4.9, deliberately invalid build-gate fixture only.
using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(SpriteRenderer), "__CupheadProtocolChecks_DeliberatelyMissingMethod__")]
internal static class MissingHookFixture
{
    private static void Prefix() { }
}
