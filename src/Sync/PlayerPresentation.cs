// C# 7.3; Cuphead GOG 1.3.4 x64; BepInEx 5 / Unity 2017.4.9.
using System.Collections.Generic;
using UnityEngine;
using CupheadOnline.Net;
using CupheadOnline.UI;

namespace CupheadOnline.Sync
{
    internal static class PlayerPresentation
    {
        private struct Original {public SpriteRenderer sprite; public Color color;}
        private struct PlayerRoot {public Component root;public byte owner;}
        private static readonly List<Original> originals=new List<Original>();
        private static readonly List<PlayerRoot> roots=new List<PlayerRoot>();
        private static readonly Dictionary<SpriteRenderer,byte> guests=new Dictionary<SpriteRenderer,byte>();
        private static readonly Dictionary<SpriteRenderer,Vector3> guest_anchors=new Dictionary<SpriteRenderer,Vector3>();
        private static Texture2D cursor,arrow;
        private static Vector3 local_bottom;
        private static bool has_local;
        private static int last_camera_frame=-10;
        internal static void Track(Component root,PlayerId id)
        {
            if(root!=null && (int)id>=0 && (int)id<3)roots.Add(new PlayerRoot {root=root,owner=(byte)((int)id+1)});
        }
        internal static byte Owner(Renderer renderer)
        {
            if(renderer.GetComponentInParent<AbstractProjectile>()!=null)return 0;
            for(int i=roots.Count-1;i>=0;i--) {
                if(roots[i].root==null){roots.RemoveAt(i);continue;}
                Transform root=roots[i].root.transform;
                if(renderer.transform==root || renderer.transform.IsChildOf(root))return roots[i].owner;
            }
            return 0;
        }
        internal static Vector3 Anchor(Renderer renderer,byte owner)
        {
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
        internal static void Guest(SpriteRenderer renderer,byte owner,Vector3 anchor)
        {
            if(renderer!=null){guests[renderer]=owner;guest_anchors[renderer]=anchor;}
        }
        internal static void Install()
        {
            Camera.onPreCull+=BeforeCamera;
            Camera.onPostRender+=AfterCamera;
        }
        internal static void Uninstall()
        {
            Restore();Camera.onPreCull-=BeforeCamera;Camera.onPostRender-=AfterCamera;guests.Clear();guest_anchors.Clear();
        }
        private static void Restore()
        {
            foreach(var item in originals)if(item.sprite!=null)item.sprite.color=item.color;
            originals.Clear();
        }
        private static void Apply(SpriteRenderer sprite,byte owner,Camera camera)
        {
            if(owner==0 || sprite==null || !sprite.enabled || !sprite.gameObject.activeInHierarchy ||
                (camera.cullingMask & (1<<sprite.gameObject.layer))==0)return;
            int local=Session.Role==Role.Client?Session.ClientSlot:1;
            if(owner==local) {
                Bounds bounds=sprite.bounds;
                Vector3 bottom=camera.WorldToScreenPoint(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
                if(bottom.z>0 && (!has_local || bottom.y<local_bottom.y)){local_bottom=bottom;has_local=true;}
                return;
            }
            originals.Add(new Original {sprite=sprite,color=sprite.color});
            Color color=sprite.color;color.a*=Mathf.Clamp01(LocalSettings.TeammateOpacity.Value);sprite.color=color;
        }
        private static void BeforeCamera(Camera camera)
        {
            Restore();
            if(Session.Role==Role.None || camera.targetTexture!=null)return;
            if(last_camera_frame!=Time.frameCount){has_local=false;last_camera_frame=Time.frameCount;}
            if(Session.Role==Role.Client) {
                var dead=new List<SpriteRenderer>();
                foreach(var item in guests) {
                    if(item.Key==null)dead.Add(item.Key);else Apply(item.Key,item.Value,camera);
                }
                foreach(var item in dead){guests.Remove(item);guest_anchors.Remove(item);}
            } else {
                for(int i=roots.Count-1;i>=0;i--) {
                    if(roots[i].root==null){roots.RemoveAt(i);continue;}
                    foreach(var sprite in roots[i].root.GetComponentsInChildren<SpriteRenderer>(false))
                        if(sprite.GetComponentInParent<AbstractProjectile>()==null)Apply(sprite,roots[i].owner,camera);
                }
            }
        }
        private static void AfterCamera(Camera camera) {Restore();}
        private static void Locate(SpriteRenderer sprite,byte owner)
        {
            int local=Session.Role==Role.Client?Session.ClientSlot:1;
            if(owner!=local || sprite==null || sprite.sprite==null || !sprite.enabled || !sprite.gameObject.activeInHierarchy)return;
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
        internal static void BeginFrame() {}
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
            if(Session.Role==Role.Client) {
                foreach(var pair in guests)Locate(pair.Key,pair.Value);
            } else if(Session.Role==Role.Host) {
                foreach(var item in roots)if(item.root!=null && (item.root is AbstractPlayerController || item.root is MapPlayerController))
                    foreach(var sprite in item.root.GetComponentsInChildren<SpriteRenderer>(false))Locate(sprite,item.owner);
            }
            if(LocalSettings.AimCursor) {
                if(cursor==null)cursor=Shape(true);
                Vector3 pos=Input.mousePosition;
                GUI.DrawTexture(new Rect(pos.x-10,Screen.height-pos.y-10,20,20),cursor);
            }
            if(Session.Role!=Role.None && LocalSettings.LocalArrow.Value && has_local && !NativeMenus.BackContext &&
                !LocalSettings.Open && !Overlay.Visible) {
                if(arrow==null)arrow=Shape(false);
                float x=Mathf.Clamp(local_bottom.x,14,Screen.width-14);
                float y=Mathf.Clamp(Screen.height-local_bottom.y+5,6,Screen.height-28);
                GUI.DrawTexture(new Rect(x-9,y,18,18),arrow);
                var style=new GUIStyle(GUI.skin.label) {alignment=TextAnchor.MiddleCenter,fontSize=11};
                style.normal.textColor=new Color(1f,.87f,.27f);
                GUI.Label(new Rect(x-21,y+17,42,16),"P"+(Session.Role==Role.Client?Session.ClientSlot:1),style);
            }
        }
    }
}
