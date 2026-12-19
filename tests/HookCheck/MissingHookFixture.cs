// C# 7.3; Cuphead 1.3.4 GOG x64 / Unity 2017.4.9, deliberately invalid build-gate fixture only.
using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(SpriteRenderer), "__CupheadProtocolChecks_DeliberatelyMissingMethod__")]
internal static class MissingHookFixture
{
    private class Parent
    {
        public int InheritedField = 1;
        public int GetterOnly { get { return InheritedField; } }
    }
    private sealed class Child : Parent { }

    private static void Prefix()
    {
        // These two lookups must succeed through inheritance.
        AccessTools.Field(typeof(Child), "InheritedField");
        AccessTools.PropertyGetter(typeof(Child), "GetterOnly");
        // These require an exact declaration and a setter, respectively.
        AccessTools.DeclaredField(typeof(Child), "InheritedField");
        AccessTools.PropertySetter(typeof(Child), "GetterOnly");
    }
}
