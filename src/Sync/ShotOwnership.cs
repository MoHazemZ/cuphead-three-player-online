// C# 7.3; Cuphead GOG 1.3.4 x64; BepInEx 5 / Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using CupheadOnline.Net;

namespace CupheadOnline.Sync
{
    internal static class ShotOwnership
    {
        internal static readonly List<WeaponExploderProjectileExplosion> PendingExplosions=new List<WeaponExploderProjectileExplosion>();
        internal static readonly Dictionary<Transform,byte> Roots=new Dictionary<Transform,byte>();
        private static readonly List<Transform> dead=new List<Transform>();
        private static readonly Dictionary<Type,FieldInfo> playerFields=new Dictionary<Type,FieldInfo>();
        private static readonly Dictionary<Type,FieldInfo> capturedFields=new Dictionary<Type,FieldInfo>();
        internal static readonly FieldInfo ExplosionWeapon=AccessTools.Field(typeof(WeaponExploderProjectileExplosion),"weapon");
        internal static bool Combat(Type type)
        {
            return typeof(AbstractProjectile).IsAssignableFrom(type) || typeof(AbstractLevelWeapon).IsAssignableFrom(type) ||
                typeof(AbstractPlaneWeapon).IsAssignableFrom(type) || typeof(AbstractPlayerSuper).IsAssignableFrom(type) ||
                typeof(AbstractPlaneSuper).IsAssignableFrom(type);
        }
        internal static byte Seat(PlayerId id) {return (int)id>=0 && (int)id<3?(byte)((int)id+1):(byte)0;}
        internal static byte Player(object source)
        {
            var player=source as AbstractPlayerController;if(player!=null)return Seat(player.id);
            var projectile=source as AbstractProjectile;
            if(projectile!=null) {
                if(!projectile.CompareTag("PlayerProjectile"))return 0;
                byte seat=Seat(projectile.PlayerId);return seat!=0?seat:Find(projectile.transform);
            }
            var component=source as Component;
            if(component!=null && Combat(component.GetType())) {
                FieldInfo field;
                if(!playerFields.TryGetValue(component.GetType(),out field)) {field=AccessTools.Field(component.GetType(),"player");playerFields[component.GetType()]=field;}
                player=field==null?null:field.GetValue(component) as AbstractPlayerController;
                return player==null?Find(component.transform):Seat(player.id);
            }
            if(source!=null && component==null) {
                // Coroutine MoveNext methods hold the weapon/projectile in a compiler-generated field.
                FieldInfo field;
                if(!capturedFields.TryGetValue(source.GetType(),out field)) {
                    field=null;
                    foreach(var candidate in source.GetType().GetFields(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance))
                        if(Combat(candidate.FieldType)){field=candidate;break;}
                    capturedFields[source.GetType()]=field;
                }
                if(field!=null)return Player(field.GetValue(source));
            }
            return 0;
        }
        internal static byte Find(Transform transform)
        {
            for(var current=transform;current!=null;current=current.parent) {byte owner;if(Roots.TryGetValue(current,out owner))return owner;}
            return 0;
        }
        internal static T Mark<T>(T result,object source) where T:Component
        {
            if(result==null || Session.Role==Role.None)return result;
            var projectile=result as AbstractProjectile;
            if(projectile!=null && !projectile.CompareTag("PlayerProjectile"))return result;
            byte owner=Player(source);
            if(owner!=0)Roots[result.transform]=owner;
            return result;
        }
        internal static void Prune()
        {
            for(int i=PendingExplosions.Count-1;i>=0;i--) {
                var effect=PendingExplosions[i];
                if(effect==null){PendingExplosions.RemoveAt(i);continue;}
                byte owner=Player(ExplosionWeapon.GetValue(effect));
                if(owner!=0){Roots[effect.transform]=owner;PendingExplosions.RemoveAt(i);}
            }
            dead.Clear();foreach(var item in Roots)if(item.Key==null)dead.Add(item.Key);
            foreach(var item in dead)Roots.Remove(item);
        }
    }

    [HarmonyPatch(typeof(Effect),"Create",new Type[]{typeof(Vector3),typeof(Vector3)})]
    internal static class LobberExplosionVisibility
    {
        private static void Postfix(Effect __result)
        {
            var explosion=__result as WeaponExploderProjectileExplosion;
            if(explosion!=null && Session.Role!=Role.None)ShotOwnership.PendingExplosions.Add(explosion);
        }
    }

    [HarmonyPatch(typeof(PlayerJoinEffect),"Create")]
    internal static class ReviveJoinVisibility
    {
        private static void Postfix(PlayerJoinEffect __result,PlayerId playerId) {PlayerPresentation.Track(__result,playerId);}
    }

    // Annotate the factory result at its actual weapon/projectile call site. No gameplay owner is changed,
    // and enemy callbacks do not inherit a global/thread-local "current player" context.
    [HarmonyPatch]
    internal static class ShotFactoryOwnership
    {
        private static bool Factory(MethodInfo method)
        {
            return method!=null && method.Name=="Create" && !method.ContainsGenericParameters &&
                (typeof(AbstractProjectile).IsAssignableFrom(method.ReturnType) || typeof(Effect).IsAssignableFrom(method.ReturnType));
        }
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach(Type type in typeof(AbstractProjectile).Assembly.GetTypes()) {
                if(!ShotOwnership.Combat(type) && !(type.DeclaringType!=null && ShotOwnership.Combat(type.DeclaringType)))continue;
                foreach(var method in type.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly)) {
                    if(method.IsAbstract || method.ContainsGenericParameters || method.GetMethodBody()==null)continue;
                    foreach(var instruction in PatchProcessor.GetOriginalInstructions(method))
                        if(Factory(instruction.operand as MethodInfo)){yield return method;break;}
                }
            }
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var mark=AccessTools.Method(typeof(ShotOwnership),"Mark");
            foreach(var instruction in instructions) {
                yield return instruction;
                var factory=instruction.operand as MethodInfo;
                if((instruction.opcode==OpCodes.Call || instruction.opcode==OpCodes.Callvirt) && Factory(factory)) {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call,mark.MakeGenericMethod(factory.ReturnType));
                }
            }
        }
    }
}
