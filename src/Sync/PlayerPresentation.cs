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
        private struct GuestSprite {public byte owner,kind; public Vector3 anchor;}
        private struct Original {public SpriteRenderer sprite; public Color color;}
        private struct PlayerRoot {public Component root;public byte owner;}
        private static readonly List<Original> originals=new List<Original>();
        private static readonly List<PlayerRoot> roots=new List<PlayerRoot>();
        private static readonly List<PlayerRoot> shotRoots=new List<PlayerRoot>();
        private static readonly Dictionary<SpriteRenderer,GuestSprite> guests=new Dictionary<SpriteRenderer,GuestSprite>();
        private static Texture2D cursor,arrow;
        private static GUISkin arrowSkin;
        private static GUIStyle arrowStyle;
        private static readonly string[] playerLabels={"P1","P2","P3"};
        private static Vector3 local_bottom;
        private static bool has_local;
        private static int last_camera_frame=-10;
        private static readonly LevelPlayerController[] groundPlayers=new LevelPlayerController[3];
        private static readonly float[] lastGround=new float[3];

        // Reuse the motor's floor cast, including moving platforms. Over a gap keep the last valid floor.
        [HarmonyPatch(typeof(LevelPlayerMotor),"HandleRaycasts")]
        private static class TrackFloor
        {
            private static void Postfix(LevelPlayerMotor __instance,LevelPlayerMotor.DirectionManager ___directionManager)
            {
                if(Session.Role!=Role.Host || ___directionManager==null)return;
                var player=__instance.player;
                if(player==null || (uint)player.id>=3)return;
                int i=(int)player.id;
                var hit=___directionManager.down;
                if(groundPlayers[i]!=player || __instance.Grounded)lastGround[i]=player.transform.position.y;
                if(hit!=null && hit.gameObject!=null && hit.distance>=0 && !__instance.GravityReversed)lastGround[i]=hit.pos.y;
                groundPlayers[i]=player;
            }
        }
        internal static void Track(Component root,PlayerId id)
        {
            if(root==null || (uint)id>=3)return;
            var entry=new PlayerRoot {root=root,owner=(byte)((int)id+1)};
            for(int i=roots.Count-1;i>=0;i--)
                if(roots[i].root==root){roots[i]=entry;return;}
            roots.Add(entry);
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
                    if(roots[i].root is PlayerDeathEffect || roots[i].root is PlayerJoinEffect ||
                        roots[i].root is LevelPlayerDeathEffect)kind=Revive;
                    else if(roots[i].root is AbstractPlayerSuper || roots[i].root is AbstractPlaneSuper)kind=Projectile;
                    return;
                }
            }
        }
        internal static Vector3 Anchor(Renderer renderer,byte owner)
        {
            // The ghost animation includes transparent padding below the character.
            // Its root is also the position the game uses for a revive.
            var ghost = renderer.GetComponentInParent<PlayerDeathEffect>();
            if (ghost != null) return ghost.transform.position;
            // The revive flash fills an 840-unit canvas. Its lower edge is far below the player.
            var join=renderer.GetComponentInParent<PlayerJoinEffect>();
            if(join!=null)return join.transform.position;
            for(int i=roots.Count-1;i>=0;i--) {
                var item=roots[i];
                if(item.owner!=owner || item.root==null)continue;
                var player=item.root as AbstractPlayerController;
                var walking=player as LevelPlayerController;
                if(walking!=null && owner>=1 && owner<=3) {
                    float floor=groundPlayers[owner-1]==walking?lastGround[owner-1]:walking.transform.position.y;
                    return new Vector3(walking.center.x,floor,walking.center.z);
                }
                if(player!=null)return new Vector3(player.center.x,player.bottom,player.center.z);
                var map=item.root as MapPlayerController;
                if(map!=null)return map.transform.position;
            }
            return renderer.transform.position;
        }
        internal static void Guest(SpriteRenderer renderer,byte owner,Vector3 anchor,byte kind)
        {
            if(renderer==null)return;
            // Mirrored renderer IDs can be reused for scenery. A stale owner here
            // would dim an unrelated sprite and make the arrow follow it.
            if(owner<1 || owner>3){guests.Remove(renderer);return;}
            guests[renderer]=new GuestSprite{owner=owner,anchor=anchor,kind=kind};
        }
        internal static void Install()
        {
            Camera.onPreCull+=BeforeCamera;
            Camera.onPostRender+=AfterCamera;
        }
        internal static void Uninstall()
        {
            Restore();Camera.onPreCull-=BeforeCamera;Camera.onPostRender-=AfterCamera;guests.Clear();ShotOwnership.Roots.Clear();
            if(cursor!=null)Object.Destroy(cursor);
            if(arrow!=null)Object.Destroy(arrow);
        }
        private static void Restore()
        {
            foreach(var item in originals)if(item.sprite!=null)item.sprite.color=item.color;
            originals.Clear();
        }
        internal static float Multiplier(byte owner,byte kind)
        {
            int local=Session.Role==Role.Client?Session.NativeSlot:1;
            if(owner==0 || owner==local)return 1f;
            if((kind & Projectile)!=0)return LocalSettings.HideTeammateShots.Value?0f:Mathf.Clamp01(LocalSettings.TeammateShotOpacity.Value);
            if((kind & Revive)!=0 && LocalSettings.ShowRevive.Value)return 1f;
            if((kind & Revive)==0 && GhostWatch.Reveal)return 1f;
            return LocalSettings.HideTeammates.Value?0f:Mathf.Clamp01(LocalSettings.TeammateOpacity.Value);
        }
        private static void Apply(SpriteRenderer sprite,byte owner,byte kind,Camera camera)
        {
            if(owner==0 || sprite==null || !sprite.enabled || !sprite.gameObject.activeInHierarchy ||
                (camera.cullingMask & (1<<sprite.gameObject.layer))==0 || !applied.Add(sprite))return;
            float factor=Session.Role==Role.None?1f:Multiplier(owner,kind);
            if(MercyArt.Cosmetic(sprite.sprite) && !LocalSettings.MercyEnergy.Value)factor=0;
            bool pink=factor>0 && MercyEffects.PinkOwner(owner,kind) && MercyEffects.Collect(sprite,camera,sprite.color.a*factor);
            if(factor>=1 && !pink)return;
            originals.Add(new Original {sprite=sprite,color=sprite.color});
            Color color=sprite.color;
            color=factor<=0?Color.clear:new Color(color.r,color.g,color.b,color.a*factor);
            if(pink)color.g*=.46f;
            sprite.color=color;
        }
        private static void BeforeCamera(Camera camera)
        {
            Restore();applied.Clear();
            if((Session.Role==Role.None && !MercyEffects.Pink && LocalSettings.MercyEnergy.Value) || camera.targetTexture!=null)return;
            if(last_camera_frame!=Time.frameCount){has_local=false;last_camera_frame=Time.frameCount;}
            if(Session.Role==Role.Client) {
                var dead=deadGuests;dead.Clear();
                foreach(var item in guests) {
                    if(item.Key==null)dead.Add(item.Key);
                    else Apply(item.Key,item.Value.owner,item.Value.kind,camera);
                }
                foreach(var item in dead)guests.Remove(item);
                dead.Clear();
            } else {
                ShotOwnership.Prune();
                bool fadeShots=MercyEffects.Pink || LocalSettings.HideTeammateShots.Value || LocalSettings.TeammateShotOpacity.Value<1f;
                if(!fadeShots && LocalSettings.MercyEnergy.Value && !LocalSettings.HideTeammates.Value && LocalSettings.TeammateOpacity.Value>=1f)return;
                for(int i=roots.Count-1;i>=0;i--) {
                    if(roots[i].root==null){roots.RemoveAt(i);continue;}
                    roots[i].root.GetComponentsInChildren<SpriteRenderer>(false,spriteBuffer);
                    foreach(var sprite in spriteBuffer){byte owner,kind;Describe(sprite,out owner,out kind);Apply(sprite,owner,kind,camera);}
                }
                if(!fadeShots)return;
                shotRoots.Clear();foreach(var shot in ShotOwnership.Roots)shotRoots.Add(new PlayerRoot {root=shot.Key,owner=shot.Value});
                foreach(var shot in shotRoots) {
                    if(shot.root==null)continue;
                    shot.root.GetComponentsInChildren<SpriteRenderer>(false,spriteBuffer);
                    foreach(var sprite in spriteBuffer){byte owner,kind;Describe(sprite,out owner,out kind);Apply(sprite,owner,kind,camera);}
                }
            }
        }
        private static void AfterCamera(Camera camera) {Restore();}
        private static void Locate(SpriteRenderer sprite,byte owner,bool names,GuestSprite guest)
        {
            int local=Session.Role==Role.Client?Session.NativeSlot:1;
            if((owner!=local && !names) || sprite==null || sprite.sprite==null || !sprite.enabled || !sprite.gameObject.activeInHierarchy)return;
            if(MercyArt.Cosmetic(sprite.sprite))return;
            byte kind=guest.kind;
            if(Session.Role!=Role.Client){byte ignored;Describe(sprite,out ignored,out kind);}
            if((kind & Projectile)!=0)return;
            Camera camera=Session.Role==Role.Client?ClientMirror.ProjectionCamera(sprite):
                CupheadLevelCamera.Current!=null?CupheadLevelCamera.Current.camera:
                CupheadMapCamera.Current!=null?CupheadMapCamera.Current.camera:null;
            if(camera==null)return;
            if(owner!=local) {
                if(names && (kind & Revive)==0 && Multiplier(owner,kind)>0f)PartyHud.Locate(owner,sprite,camera);
                return;
            }
            Vector3 anchor=Session.Role==Role.Client?guest.anchor:Anchor(sprite,owner);
            Vector3 point=camera.WorldToScreenPoint(anchor);
            // Cuphead uses orthographic cameras with a negative near clip. A visible player can have z == 0.
            if(float.IsNaN(point.x)||float.IsNaN(point.y)||(!camera.orthographic && point.z<=0) ||
                point.x< -64 || point.x>Screen.width+64 || point.y< -64 || point.y>Screen.height+64)return;
            if(!has_local || point.y<local_bottom.y){local_bottom=point;has_local=true;}
        }
        internal static void BeginFrame()
        {
            for(int i=roots.Count-1;i>=0;i--)if(roots[i].root==null)roots.RemoveAt(i);
            if(Session.Role!=Role.None)return;
            Restore();deadGuests.Clear();arrowSprites.Clear();guests.Clear();
            // Solo play has no host capture to rediscover bullets. Keep each live
            // shot's owner until it actually despawns, even across a level retry.
            if (!MercyEffects.Pink) { ShotOwnership.Roots.Clear(); ShotOwnership.PendingExplosions.Clear(); }
        }
        private static Texture2D Shape(bool is_cursor)
        {
            const int size=96;
            var pixels=new Color32[size*size];
            Color32 ink=new Color32(30,13,32,255),paper=new Color32(255,255,235,255);
            Color32 gold=new Color32(255,215,36,255),pink=new Color32(255,69,144,255);
            for(int y=0;y<size;y++)for(int x=0;x<size;x++) {
                float dx=Mathf.Abs(x-47.5f),dy=Mathf.Abs(y-47.5f);
                int i=y*size+x;
                if(is_cursor) {
                    float radius=Mathf.Sqrt(dx*dx+dy*dy),a=Mathf.Min(dx,dy),b=Mathf.Max(dx,dy);
                    float ring=Mathf.Abs(radius-29);
                    if(ring<7 || (a<7 && b>12 && b<47) || radius<9)pixels[i]=ink;
                    if(ring<3 || (a<3 && b>16 && b<44) || radius<5)pixels[i]=paper;
                    if((a<3 && b>20 && b<44) || radius<4)pixels[i]=pink;
                } else {
                    // Unity texture rows start at the bottom. The arrow tip meets the player's feet.
                    float top=95-y;
                    if((top>=0 && top<=49 && dx<=top*.91f+2) || (top>=41 && top<=94 && dx<=15))pixels[i]=ink;
                    if((top>=9 && top<=43 && dx<=(top-8)*.91f) || (top>=39 && top<=88 && dx<=9))pixels[i]=gold;
                    if(top>=14 && top<=39 && dx<=(top-13)*.91f && dx>=(top-20)*.91f)pixels[i]=paper;
                    if(top>=41 && top<=84 && dx<3)pixels[i]=paper;
                }
            }
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            texture.name=is_cursor?CharacterSelection.CustomName+" aim cursor":"Local player arrow";texture.filterMode=FilterMode.Bilinear;
            texture.wrapMode=TextureWrapMode.Clamp;texture.hideFlags=HideFlags.HideAndDontSave;
            texture.SetPixels32(pixels);texture.Apply(false,true);return texture;
        }
        // ThreePlayerHudLayout anchors each native HP readout one third of
        // the way across the play area. Keep the arrow tip at the floor,
        // shortening the shaft and moving the seat label beside it if needed.
        private static float MarkerSpace(float x,float y,float size)
        {
            Rect area=Letterbox.Pixels();
            float scale=area.width/1280f;
            float top=Screen.height-area.y-72*scale;
            if(y>top+42*scale)return Screen.height-y;
            for(int i=0;i<3;i++) {
                if(i>0 && !CharacterSelection.Present(i+1))continue;
                float left=area.x+i*area.width/3;
                if(x+size*.5f>=left+32*scale && x-size*.5f<=left+134*scale)return top-y-2;
            }
            return Screen.height-y;
        }
        private static int MarkerLayout(Vector3 bottom,int requested,out Rect tip,out Rect badge)
        {
            float y=Mathf.Round(Mathf.Clamp(Screen.height-bottom.y,0,Screen.height-36));
            float size=Mathf.Min(Mathf.Clamp(requested,24,120),Screen.height-y-12);
            float edge=Mathf.Ceil(size*.5f);
            float x=Mathf.Round(Mathf.Clamp(bottom.x,edge,Screen.width-edge));
            float nativeSpace=MarkerSpace(x,y,size);
            float space=Mathf.Min(nativeSpace,PartyHud.Clearance(x,y,size));
            bool compact=space<size+Mathf.Clamp(Mathf.RoundToInt(size*.34f),12,26)+7;
            if(compact)size=Mathf.Min(size,Mathf.Max(16,Mathf.Floor(space)));
            tip=new Rect(x-size*.5f,y,size,size);
            badge=default(Rect);
            if(!PartyHud.PlaceMarker(ref tip)) {
                tip=default(Rect);
                return 0;
            }
            int font=Mathf.Clamp(Mathf.RoundToInt(size*.34f),12,26);
            badge=new Rect(x-font,tip.yMax+1,font*2,font+6);
            if(compact) {
                float right=tip.xMax+1;
                badge.x=right+badge.width<=Screen.width?right:tip.x-1-badge.width;
                float baseY=tip.y==y?Mathf.Min(tip.yMax,y+nativeSpace):tip.yMax;
                badge.y=Mathf.Clamp(baseY-badge.height,2,Screen.height-badge.height-2);
            }
            if(!PartyHud.PlaceMarker(ref badge))return 0;
            return font;
        }
        internal static void Draw()
        {
            if(Event.current.type!=EventType.Repaint)return;
            int depth=GUI.depth;
            GUI.depth=-200;
            has_local=false;
            bool show_arrow=Session.Role!=Role.None && LocalSettings.LocalArrow.Value && NativeMenus.InLevel && !GhostWatch.OutOfRange &&
                !NativeMenus.BackContext && !LocalSettings.BlocksNativePause && !Overlay.Visible;
            bool names=PartyHud.NamesVisible;
            if(names)PartyHud.BeginNames();
            if((show_arrow || names) && Session.Role==Role.Client) {
                foreach(var pair in guests)Locate(pair.Key,pair.Value.owner,names,pair.Value);
            } else if((show_arrow || names) && Session.Role==Role.Host) {
                foreach(var item in roots)if(item.root!=null && (item.root is AbstractPlayerController || item.root is MapPlayerController || item.root is PlayerDeathEffect)) {
                    item.root.GetComponentsInChildren<SpriteRenderer>(false,arrowSprites);
                    foreach(var sprite in arrowSprites)Locate(sprite,item.owner,names,default(GuestSprite));
                }
            }
            arrowSprites.Clear();
            Color old=GUI.color;GUI.color=Color.white;
            if(show_arrow && has_local && Screen.width>=160 && Screen.height>=80) {
                Rect tip,badge;
                int font=MarkerLayout(local_bottom,LocalSettings.ArrowSize.Value,out tip,out badge);
                if(tip.width>0) {
                    if(arrow==null)arrow=Shape(false);
                    GUI.DrawTexture(tip,arrow);
                }
                if(font>0) {
                    if(arrowStyle==null || arrowSkin!=GUI.skin) {
                        arrowSkin=GUI.skin;arrowStyle=new GUIStyle(arrowSkin.label) {alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,padding=new RectOffset()};
                        arrowStyle.normal.textColor=new Color(1f,.87f,.27f);
                    }
                    arrowStyle.fontSize=font;
                    int local=Session.Role==Role.Client?Session.ClientSlot:1;
                    GUI.color=new Color32(30,13,32,255);GUI.DrawTexture(badge,Texture2D.whiteTexture);GUI.color=Color.white;
                    GUI.Label(badge,playerLabels[Mathf.Clamp(local-1,0,2)],arrowStyle);
                }
            }
            if(names)PartyHud.DrawNames();
            if(LocalSettings.AimCursor) {
                if(cursor==null)cursor=Shape(true);
                Rect area;Vector2 pos=LocalSettings.AimPoint(out area);
                float size=Mathf.Clamp(LocalSettings.CrosshairSize.Value,16,120);
                GUI.DrawTexture(new Rect(pos.x-size*.5f,Screen.height-pos.y-size*.5f,size,size),cursor);
            }
            GUI.color=old;GUI.depth=depth;
        }
    }
}
