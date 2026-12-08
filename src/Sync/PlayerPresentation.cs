// C# 7.3; Cuphead GOG 1.3.4 x64; BepInEx 5 / Unity 2017.4.9.
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using CupheadOnline.Net;
using CupheadOnline.UI;

namespace CupheadOnline.Sync
{
    internal static class PlayerPresentation
    {
        internal const byte Projectile=1, Revive=2;
        private static readonly HashSet<SpriteRenderer> applied=new HashSet<SpriteRenderer>();
        private static readonly List<SpriteRenderer> spriteBuffer=new List<SpriteRenderer>();
        private static readonly List<SpriteRenderer> deadGuests=new List<SpriteRenderer>();
        private static readonly List<SpriteRenderer> arrowSprites=new List<SpriteRenderer>();
        private static readonly Dictionary<SpriteRenderer,byte> guest_kinds=new Dictionary<SpriteRenderer,byte>();
        private struct Original {public SpriteRenderer sprite; public Color color;}
        private struct PlayerRoot {public Component root;public byte owner;}
        private static readonly List<Original> originals=new List<Original>();
        private static readonly List<PlayerRoot> roots=new List<PlayerRoot>();
        private static readonly List<PlayerRoot> shotRoots=new List<PlayerRoot>();
        private static readonly Dictionary<SpriteRenderer,byte> guests=new Dictionary<SpriteRenderer,byte>();
        private static readonly Dictionary<SpriteRenderer,Vector3> guest_anchors=new Dictionary<SpriteRenderer,Vector3>();
        private static Texture2D cursor,arrow;
        private static GUISkin arrowSkin;
        private static GUIStyle arrowStyle;
        private static readonly string[] playerLabels={"P1","P2","P3"};
        private static Vector3 local_bottom;
        private static bool has_local;
        private static int last_camera_frame=-10;
        internal static void Track(Component root,PlayerId id)
        {
            if(root!=null && (int)id>=0 && (int)id<3)roots.Add(new PlayerRoot {root=root,owner=(byte)((int)id+1)});
        }
        internal static byte Owner(Renderer renderer) {byte owner,kind;Describe(renderer,out owner,out kind);return owner;}
        internal static void Describe(Renderer renderer,out byte owner,out byte kind)
        {
            owner=0;kind=0;if(renderer==null)return;
            var projectile=renderer.GetComponentInParent<AbstractProjectile>();
            if(projectile!=null) {
                if(!projectile.CompareTag("PlayerProjectile"))return;
                owner=ShotOwnership.Player(projectile);kind=Projectile;
                if(owner!=0)ShotOwnership.Roots[projectile.transform]=owner;
                return;
            }
            byte attack=ShotOwnership.Find(renderer.transform);
            if(attack!=0){owner=attack;kind=Projectile;return;}
            var explosion=renderer.GetComponentInParent<WeaponExploderProjectileExplosion>();
            if(explosion!=null) {
                var weapon=ShotOwnership.ExplosionWeapon.GetValue(explosion);
                owner=ShotOwnership.Player(weapon);kind=Projectile;if(owner!=0)ShotOwnership.Roots[explosion.transform]=owner;return;
            }
            for(int i=roots.Count-1;i>=0;i--) {
                if(roots[i].root==null)continue;
                Transform root=roots[i].root.transform;
                if(renderer.transform==root || renderer.transform.IsChildOf(root)) {
                    owner=roots[i].owner;
                    if(roots[i].root is PlayerDeathEffect || roots[i].root is PlayerJoinEffect)kind=Revive;
                    else if(roots[i].root is AbstractPlayerSuper || roots[i].root is AbstractPlaneSuper)kind=Projectile;
                    return;
                }
            }
        }
        internal static Vector3 Anchor(Renderer renderer,byte owner)
        {
            if(renderer.GetComponentInParent<PlayerDeathEffect>()!=null) return new Vector3(renderer.bounds.center.x,renderer.bounds.min.y,renderer.bounds.center.z);
            for(int i=roots.Count-1;i>=0;i--) {
                var item=roots[i];
                if(item.owner!=owner || item.root==null)continue;
                var player=item.root as AbstractPlayerController;
                if(player!=null)return new Vector3(player.center.x,player.bottom,player.center.z);
                var map=item.root as MapPlayerController;
                if(map!=null)return map.transform.position;
            }
            return renderer.transform.position;
        }
        internal static void Guest(SpriteRenderer renderer,byte owner,Vector3 anchor,byte kind)
        {
            if(renderer!=null){guests[renderer]=owner;guest_anchors[renderer]=anchor;guest_kinds[renderer]=kind;}
        }
        internal static void Install()
        {
            Camera.onPreCull+=BeforeCamera;
            Camera.onPostRender+=AfterCamera;
        }
        internal static void Uninstall()
        {
            Restore();Camera.onPreCull-=BeforeCamera;Camera.onPostRender-=AfterCamera;guests.Clear();guest_anchors.Clear();guest_kinds.Clear();ShotOwnership.Roots.Clear();
        }
        private static void Restore()
        {
            foreach(var item in originals)if(item.sprite!=null)item.sprite.color=item.color;
            originals.Clear();
        }
        internal static float Multiplier(byte owner,byte kind)
        {
            int local=Session.Role==Role.Client?Session.ClientSlot:1;
            if(owner==0 || owner==local)return 1f;
            if((kind & Projectile)!=0)return LocalSettings.HideTeammateShots.Value?0f:Mathf.Clamp01(LocalSettings.TeammateShotOpacity.Value);
            if((kind & Revive)!=0 && LocalSettings.ShowRevive.Value)return 1f;
            return LocalSettings.HideTeammates.Value?0f:Mathf.Clamp01(LocalSettings.TeammateOpacity.Value);
        }
        private static void Apply(SpriteRenderer sprite,byte owner,byte kind,Camera camera)
        {
            if(owner==0 || sprite==null || !sprite.enabled || !sprite.gameObject.activeInHierarchy ||
                (camera.cullingMask & (1<<sprite.gameObject.layer))==0 || !applied.Add(sprite))return;
            float factor=Multiplier(owner,kind);if(factor>=1)return;
            originals.Add(new Original {sprite=sprite,color=sprite.color});
            Color color=sprite.color;
            color=factor<=0?Color.clear:new Color(color.r,color.g,color.b,color.a*factor);
            sprite.color=color;
        }
        private static void BeforeCamera(Camera camera)
        {
            Restore();applied.Clear();
            if(Session.Role==Role.None || camera.targetTexture!=null)return;
            if(last_camera_frame!=Time.frameCount){has_local=false;last_camera_frame=Time.frameCount;}
            if(Session.Role==Role.Client) {
                var dead=deadGuests;dead.Clear();
                foreach(var item in guests) {
                    if(item.Key==null)dead.Add(item.Key);else {byte kind;guest_kinds.TryGetValue(item.Key,out kind);Apply(item.Key,item.Value,kind,camera);}
                }
                foreach(var item in dead){guests.Remove(item);guest_anchors.Remove(item);guest_kinds.Remove(item);}
                dead.Clear();
            } else {
                for(int i=roots.Count-1;i>=0;i--) {
                    if(roots[i].root==null){roots.RemoveAt(i);continue;}
                    roots[i].root.GetComponentsInChildren<SpriteRenderer>(false,spriteBuffer);
                    foreach(var sprite in spriteBuffer){byte owner,kind;Describe(sprite,out owner,out kind);Apply(sprite,owner,kind,camera);}
                }
                ShotOwnership.Prune();
                shotRoots.Clear();foreach(var shot in ShotOwnership.Roots)shotRoots.Add(new PlayerRoot {root=shot.Key,owner=shot.Value});
                foreach(var shot in shotRoots) {
                    if(shot.root==null)continue;
                    shot.root.GetComponentsInChildren<SpriteRenderer>(false,spriteBuffer);
                    foreach(var sprite in spriteBuffer){byte owner,kind;Describe(sprite,out owner,out kind);Apply(sprite,owner,kind,camera);}
                }
            }
        }
        private static void AfterCamera(Camera camera) {Restore();}
        private static void Locate(SpriteRenderer sprite,byte owner)
        {
            int local=Session.Role==Role.Client?Session.ClientSlot:1;
            if(owner!=local || sprite==null || sprite.sprite==null || !sprite.enabled || !sprite.gameObject.activeInHierarchy)return;
            byte kind=0;
            if(Session.Role==Role.Client)guest_kinds.TryGetValue(sprite,out kind);
            else {byte ignored;Describe(sprite,out ignored,out kind);}
            if((kind & Projectile)!=0)return;
            Camera camera=Session.Role==Role.Client?ClientMirror.ProjectionCamera(sprite):
                CupheadLevelCamera.Current!=null?CupheadLevelCamera.Current.camera:
                CupheadMapCamera.Current!=null?CupheadMapCamera.Current.camera:null;
            if(camera==null)return;
            Vector3 anchor;
            if(Session.Role!=Role.Client || !guest_anchors.TryGetValue(sprite,out anchor))anchor=Anchor(sprite,owner);
            Vector3 point=camera.WorldToScreenPoint(anchor);
            if(float.IsNaN(point.x)||float.IsNaN(point.y)||point.x<0||point.x>Screen.width)return;
            if(!has_local || point.y<local_bottom.y){local_bottom=point;has_local=true;}
        }
        internal static void BeginFrame()
        {
            for(int i=roots.Count-1;i>=0;i--)if(roots[i].root==null)roots.RemoveAt(i);
            if(Session.Role!=Role.None)return;
            Restore();deadGuests.Clear();arrowSprites.Clear();ShotOwnership.Roots.Clear();ShotOwnership.PendingExplosions.Clear();guests.Clear();guest_anchors.Clear();guest_kinds.Clear();
        }
        private static Texture2D Shape(bool is_cursor)
        {
            int size=is_cursor?24:18;var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++) {
                bool ink=is_cursor? ((Mathf.Abs(x-11)<=1 && Mathf.Abs(y-11)>=4 && Mathf.Abs(y-11)<=9) ||
                    (Mathf.Abs(y-11)<=1 && Mathf.Abs(x-11)>=4 && Mathf.Abs(x-11)<=9) ||
                    (Mathf.Abs(x-11)<=1 && Mathf.Abs(y-11)<=1)) : y>=4 && y<=14 && Mathf.Abs(x-8)<=14-y;
                if(ink)pixels[y*size+x]=is_cursor?new Color32(255,125,180,255):new Color32(255,220,70,255);
            }
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            texture.name=is_cursor?"Rose aim cursor":"Local player arrow";texture.filterMode=FilterMode.Point;
            texture.SetPixels32(pixels);texture.Apply();return texture;
        }
        internal static void Draw()
        {
            if(Event.current.type!=EventType.Repaint)return;
            GUI.depth=-200;
            has_local=false;
            bool show_arrow=Session.Role!=Role.None && LocalSettings.LocalArrow.Value && !NativeMenus.BackContext && !LocalSettings.Open && !Overlay.Visible;
            if(show_arrow && Session.Role==Role.Client) {
                foreach(var pair in guests)Locate(pair.Key,pair.Value);
            } else if(show_arrow && Session.Role==Role.Host) {
                foreach(var item in roots)if(item.root!=null && (item.root is AbstractPlayerController || item.root is MapPlayerController)) {
                    item.root.GetComponentsInChildren<SpriteRenderer>(false,arrowSprites);
                    foreach(var sprite in arrowSprites)Locate(sprite,item.owner);
                }
            }
            arrowSprites.Clear();
            if(LocalSettings.AimCursor) {
                if(cursor==null)cursor=Shape(true);
                Vector3 pos=Input.mousePosition;
                GUI.DrawTexture(new Rect(pos.x-10,Screen.height-pos.y-10,20,20),cursor);
            }
            if(show_arrow && has_local) {
                if(arrow==null)arrow=Shape(false);
                float x=Mathf.Clamp(local_bottom.x,14,Screen.width-14);
                float y=Mathf.Clamp(Screen.height-local_bottom.y+5,6,Screen.height-28);
                GUI.DrawTexture(new Rect(x-9,y,18,18),arrow);
                if(arrowStyle==null || arrowSkin!=GUI.skin) {
                    arrowSkin=GUI.skin;arrowStyle=new GUIStyle(arrowSkin.label) {alignment=TextAnchor.MiddleCenter,fontSize=11};
                    arrowStyle.normal.textColor=new Color(1f,.87f,.27f);
                }
                int local=Session.Role==Role.Client?Session.ClientSlot:1;
                GUI.Label(new Rect(x-21,y+17,42,16),playerLabels[Mathf.Clamp(local-1,0,2)],arrowStyle);
            }
        }
    }
}
