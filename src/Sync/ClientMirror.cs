// C# 7.3; Cuphead 1.3.4 GOG x64 with multiplayer assembly; BepInEx 5 on Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CupheadOnline.Sync
{
    /// <summary>
    /// Client side of the mirror. The client loads the host's scene through Cuphead's own SceneLoader (which also
    /// loads the sprite atlas / music asset bundles), freezes every gameplay script in it, and draws what the host
    /// sends: SpriteRenderers, SpriteMasks, cameras, UGUI graphics (with mask clipping) and runtime material
    /// parameters. Its own controller input goes to the host as player 2.
    /// </summary>
    public static partial class ClientMirror
    {
        public static bool Mirroring { get; private set; }
        public static ushort LoadedSerial { get; private set; }
        public static bool Loading { get; private set; }
        public static string LoadedScene { get; private set; }
        /// <summary>Lets our own SceneLoader calls through the block on locally-initiated scene loads.</summary>
        public static bool AllowSceneLoad;

        private static string targetScene;
        private static ushort targetSerial;
        private static int targetLevel, targetMode;
        private static bool loadPending;

        private static GameObject root;
        private static Transform spriteRoot;
        private static Transform cameraRoot;
        private static GameObject uiRoot;

        public static readonly ClientAssetTable<Sprite> Sprites = new ClientAssetTable<Sprite>(AssetKeys.SpriteWithAtlas, AtlasSprite) { Usable = s => s.texture != null };

        private static readonly Dictionary<string, float> atlasRequests = new Dictionary<string, float>();
        private static readonly Dictionary<string, float> atlasNextCheck = new Dictionary<string, float>();
        private static readonly Dictionary<string, UnityEngine.U2D.SpriteAtlas> atlases = new Dictionary<string, UnityEngine.U2D.SpriteAtlas>();

        /// <summary>
        /// The host's sprite lives in a late-bound SpriteAtlas the frozen client never asked for (Cuphead loads atlases
        /// from asset bundles on demand). Ask the game's own loader for it, then take the sprite from the atlas.
        /// </summary>
        private static Sprite AtlasSprite(string key)
        {
            // Legacy Rose_ beam keys contain '#512' before the dimensions. Only a suffix
            // after the pivot can denote a packed sprite atlas.
            int bar = key.LastIndexOf('|');
            if (bar < 0) return null;
            int hash = key.IndexOf('#',bar+1);
            if (hash < 0 || hash == key.Length-1 || key.IndexOf('@',bar+1)>=0) return null;
            string tag = key.Substring(hash + 1);
            string name = key.Substring(0, key.IndexOf('|'));
            UnityEngine.U2D.SpriteAtlas atlas;
            if (!atlases.TryGetValue(tag, out atlas) || atlas == null)
            {
                float next;
                if (atlasNextCheck.TryGetValue(tag, out next) && Time.unscaledTime < next) return null;
                atlasNextCheck[tag] = Time.unscaledTime + 0.3f;
                atlas = null;
                try { atlas = AssetLoader<UnityEngine.U2D.SpriteAtlas>.GetCachedAsset(tag); }
                catch (Exception) { } // not cached yet
                if (atlas == null)
                {
                    if(Loading || loadPending || SceneLoader.CurrentlyLoading)return null;
                    float last;
                    if (!atlasRequests.TryGetValue(tag, out last) || Time.unscaledTime - last > 5f)
                    {
                        atlasRequests[tag] = Time.unscaledTime;
                        try
                        {
                            AssetLoader<UnityEngine.U2D.SpriteAtlas>.LoadAsset(tag, AssetLoaderOption.None());
                            Plugin.Log.LogInfo("Requested sprite atlas " + tag);
                        }
                        catch (Exception ex) { Plugin.Log.LogWarning("Atlas " + tag + " load failed: " + ex.Message); }
                    }
                    return null;
                }
                atlases[tag] = atlas;
            }
            Sprite sprite = atlas.GetSprite(name);
            if (sprite == null && name.EndsWith("(Clone)", StringComparison.Ordinal))
            {
                while (name.EndsWith("(Clone)", StringComparison.Ordinal)) name = name.Substring(0, name.Length-7).TrimEnd();
                sprite = atlas.GetSprite(name);
            }
            // GetSprite creates a new native sprite. Only release our own clones.
            if (sprite != null) ownedAssets.Add(sprite);
            return sprite;
        }
        public static readonly ClientAssetTable<Material> Materials = new ClientAssetTable<Material>(AssetKeys.Material, FallbackMaterial);
        public static readonly ClientAssetTable<Font> Fonts = new ClientAssetTable<Font>(f => AssetKeys.Font(f));
        public static readonly ClientAssetTable<TMPro.TMP_FontAsset> TmpFonts = new ClientAssetTable<TMPro.TMP_FontAsset>(f => AssetKeys.Font(f));

        private sealed class MirrorSprite
        {
            public GameObject Go;
            public SpriteRenderer Sr;   // KindSprite
            public SpriteMask Mask;     // KindMask
            public byte BuiltKind = 255;
            public SpriteState St;
            public Vector3 Start,Goal;
            public float Begin,Duration,LastMove;
            public bool Moving;
            public uint LastFrame;
            public uint DespawnFrame;
            public bool Shown;
        }

        private sealed class MirrorGraphic
        {
            public GameObject Go;
            public RectTransform Rt;
            public Graphic G;
            public UiState St;
            public byte BuiltKind = 255;
            public uint LastFrame, LastTextFrame;
            public uint DespawnFrame;
            public bool Shown;
            public bool ClipApplied;
            public bool ClipDirty;
            public bool LayoutDirty = true;
            public bool LayoutValid;
            public Rect LayoutBox, LayoutParentRect, LayoutClip;
            public RectTransform LayoutParent;
            public Vector2 LayoutPosition, LayoutSize;
            public float LayoutAngle;
        }

        private sealed class MirrorCamera
        {
            public Camera Cam;
            public bool CupheadLetterbox;
            public uint LastFrame;
        }

        private static readonly Dictionary<ushort, MirrorSprite> sprites = new Dictionary<ushort, MirrorSprite>();
        private static readonly Dictionary<ushort, MirrorGraphic> graphics = new Dictionary<ushort, MirrorGraphic>();
        private static readonly Dictionary<byte, MirrorCamera> cameras = new Dictionary<byte, MirrorCamera>();
        private static readonly Dictionary<short, Canvas> canvases = new Dictionary<short, Canvas>();
        private static readonly HashSet<short> dirtyCanvases = new HashSet<short>();
        private struct UpdateEntry<T>
        {
            public ushort Id;
            public uint Mask;
            public T State;
        }

        private static readonly List<UpdateEntry<SpriteState>> spriteUpdates = new List<UpdateEntry<SpriteState>>();
        private static readonly List<UpdateEntry<UiState>> uiUpdates = new List<UpdateEntry<UiState>>();
        private static readonly List<ushort> removedIds = new List<ushort>();
        private static readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>();

        public static void Install()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // ------------------------------------------------------------------ lifecycle

        public static void OnConnected()
        {
            Mirroring = true;returnToTitle=false;AwaitScene();
            RemoteInput.BlockLocalGame = true;
            GhostWatch.Reset();UI.BossBar.Reset();UI.PartyHud.Reset();UI.TeamResults.Reset();
            LoadedSerial = 0;
            targetSerial = 0;
            ClearAssets();
            EnsureRoot();
        }

        // The Welcome datagram can arrive well before the new scene, camera and
        // atlas definitions. Keep the last good picture separate from the new
        // connection's IDs until the replacement can actually be drawn.
        private sealed class PreviousView
        {
            internal readonly GameObject Root = root;
            internal readonly Dictionary<byte, MirrorCamera> Cameras = new Dictionary<byte, MirrorCamera>(cameras);
            internal readonly HashSet<UnityEngine.Object> Assets = new HashSet<UnityEngine.Object>(ownedAssets);
            internal float AssetDeadline;
            internal bool SameScene;
        }
        private static PreviousView previousView;

        internal static bool RetiringAsset(UnityEngine.Object asset)
        {
            return previousView != null && previousView.Assets.Contains(asset);
        }

        public static void OnReconnected()
        {
            AwaitScene();
            if (previousView != null)
            {
                // A second outage can happen before the first rebuild finishes.
                // Discard only the invisible candidate, keeping the last good view.
                previousView.SameScene = false;
                previousView.AssetDeadline = 0f;
                ClearMirror(true);
            }
            else if (!Loading && LoadedSerial != 0 && root != null && HasCamera())
            {
                previousView = new PreviousView();
                ownedAssets.Clear();
                MaterialSync.DetachClones(previousView.Assets);
                root = null;
                uiCamera = null;
                ResetTracking();
                EnsureRoot();
                root.SetActive(false);
            }
            else ClearMirror();
            ClearAssets();
        }

        private static bool HasCamera()
        {
            foreach (var camera in cameras.Values)
                if (camera.Cam != null && camera.Cam.enabled) return true;
            return false;
        }

        private static bool ReplacementReady()
        {
            // Start the optional-asset grace period only after the ordered scene
            // and a usable camera transform arrive. Network delay can exceed it.
            if (!previousView.SameScene || !HasCamera()) return false;
            float now = Time.realtimeSinceStartup;
            if (previousView.AssetDeadline == 0f) previousView.AssetDeadline = now + 2f;
            if (now >= previousView.AssetDeadline) return true;
            bool visible = false;
            foreach (var s in sprites.Values)
            {
                if (!s.Shown || s.St.Sprite == 0) continue;
                if (Sprites.NeedsRetry(CurrentSprite(s))) return false;
                visible = true;
            }
            foreach (var g in graphics.Values)
            {
                Image img = g.G as Image;
                if (g.Shown && img != null && g.St.Sprite != 0 && Sprites.NeedsRetry(img.sprite)) return false;
            }
            return visible;
        }

        private static void FinishReconnect()
        {
            if (previousView == null) return;
            if (previousView.Root != null)
            {
                previousView.Root.SetActive(false);
                UnityEngine.Object.Destroy(previousView.Root);
            }
            foreach (var asset in previousView.Assets)
                if (asset != null) UnityEngine.Object.Destroy(asset);
            previousView = null;
            if (root != null) root.SetActive(true);
            foreach (var g in graphics.Values) g.LayoutDirty = g.ClipDirty = true;
        }

        private static void ReleaseSceneAssets()
        {
            atlasRequests.Clear();
            atlasNextCheck.Clear();
            atlases.Clear();
            foreach (UnityEngine.Object asset in ownedAssets)
                if (asset != null) UnityEngine.Object.Destroy(asset);
            ownedAssets.Clear();
        }

        private static void ClearAssets()
        {
            MaterialSync.ClearClient();
            ReleaseSceneAssets();
            Sprites.ClearAll();
            Materials.ClearAll();
            Fonts.ClearAll();
            TmpFonts.ClearAll();
            AudioSync.ClearWaiting();
        }

        public static void OnSessionEnded()
        {
            if (!Mirroring) return;
            AudioSync.RestorePause(false);
            Mirroring = false;
            RemoteInput.BlockLocalGame = false;
            ClearMirror();
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
            ClearAssets();
            waitingForScene=loadPending = Loading = false;loadingSerial=0;
            LoadedSerial = targetSerial = 0;
            LoadedScene = targetScene = null;
            // The local scene is frozen: return to the title screen so the game is usable again.
            // SceneLoader ignores requests mid-load, so wait for any load in progress (see Update).
            returnToTitle = true;
            Update();
        }

        private static bool returnToTitle;

        /// <summary>Runs every frame, connected or not.</summary>
        public static void Update()
        {
            if (!returnToTitle || Mirroring || SceneLoader.CurrentlyLoading) return;
            returnToTitle = false;
            try
            {
                AudioManager.StopAll();
                PauseManager.Reset();
                AllowSceneLoad = true;
                SceneLoader.LoadScene(Scenes.scene_title, SceneLoader.Transition.Fade, SceneLoader.Transition.Fade, SceneLoader.Icon.None);
            }
            catch (Exception ex) { Plugin.Log.LogWarning("Return to title failed: " + ex.Message); }
            finally { AllowSceneLoad = false; }
        }

        private static void EnsureRoot()
        {
            if (root != null) return;
            root = new GameObject("CupheadOnline.Mirror");
            UnityEngine.Object.DontDestroyOnLoad(root);
            spriteRoot = new GameObject("Sprites").transform;
            spriteRoot.SetParent(root.transform, false);
            cameraRoot = new GameObject("Cameras").transform;
            cameraRoot.SetParent(root.transform, false);
            uiRoot = new GameObject("UI");
            uiRoot.transform.SetParent(root.transform, false);
        }

        private static void ClearMirror(bool keepPrevious = false)
        {
            if (!keepPrevious) FinishReconnect();
            foreach (MirrorSprite s in sprites.Values) if (s.Go != null) UnityEngine.Object.Destroy(s.Go);
            foreach (MirrorGraphic g in graphics.Values) {if (g.Go != null) UnityEngine.Object.Destroy(g.Go);}
            foreach (MirrorCamera c in cameras.Values) if (c.Cam != null) UnityEngine.Object.Destroy(c.Cam.gameObject);
            foreach (Canvas c in canvases.Values) if (c != null) UnityEngine.Object.Destroy(c.gameObject);
            if (uiCamera != null) uiCamera.rect = new Rect(0f, 0f, 1f, 1f);
            ResetTracking();
        }

        private static void ResetTracking()
        {
            moving.Clear();
            sprites.Clear();
            spriteUpdates.Clear();
            uiUpdates.Clear();
            removedIds.Clear();
            graphics.Clear();
            cameras.Clear();
            canvases.Clear();
            dirtyCanvases.Clear();
            sortBuckets.Clear();
            layoutParentRects.Clear();
            lastBox = default(Rect);
        }

        // ------------------------------------------------------------------ per frame

        public static void Tick(Connection connection)
        {
            RemoteInput.SampleAndSend(connection);

            SceneWatch(connection);
            if(!Mirroring)return;
            AdvancePlayers();

            RefreshAssets();

            MaterialSync.Update();
            if (MaterialSync.Rebind.Count > 0) RebindMaterials();
            if (previousView != null && ReplacementReady()) {
                FinishReconnect();
                SendReady();
            }

            foreach (MirrorCamera c in cameras.Values)
            {
                if (c.Cam != null && c.Cam.enabled && c.CupheadLetterbox) c.Cam.rect = Letterbox.Viewport();
            }

            if (dirtyCanvases.Count > 0) SortCanvases();
            LayoutGraphics();
            if (Time.unscaledTime - lastDiag > 5f) Diagnostics();
        }

        // Reliable definitions and the UDP updates referring to them can arrive
        // in either order. Resolve late fonts, sprites and materials immediately.
        private static void RefreshAssets()
        {
            bool retry = Time.unscaledTime - lastRetry > 0.25f;
            if (!retry && Sprites.Changed.Count == 0 && Materials.Changed.Count == 0 && Fonts.Changed.Count == 0) return;
            if (retry) lastRetry = Time.unscaledTime;
            foreach (MirrorSprite s in sprites.Values)
            {
                if (!s.Shown || s.Go == null) continue;
                if (s.St.Sprite != 0 && (Sprites.Changed.Contains(s.St.Sprite) ||
                    (retry && Sprites.NeedsRetry(CurrentSprite(s))))) ApplySpriteAsset(s);
                if (s.Sr != null && Materials.Changed.Contains(s.St.Material)) ApplyMaterial(s);
            }
            foreach (MirrorGraphic g in graphics.Values)
            {
                if (!g.Shown || g.G == null) continue;
                uint mask = 0;
                Image img = g.G as Image;
                if (img != null && g.St.Sprite != 0 && (Sprites.Changed.Contains(g.St.Sprite) ||
                    (retry && Sprites.NeedsRetry(img.sprite)))) mask |= UiState.SpriteId;
                if (Fonts.Changed.Contains(g.St.Font)) mask |= UiState.TextBit;
                if (Materials.Changed.Contains(g.St.Material)) mask |= UiState.Mat;
                if (mask != 0) ApplyGraphic(g, mask, g.St.CanvasOrder, g.St.Depth);
            }
            Sprites.Changed.Clear();
            Materials.Changed.Clear();
            Fonts.Changed.Clear();
            TmpFonts.Changed.Clear();
        }

        private static float lastDiag;
        private static float lastRetry;

        /// <summary>Some materials switched to a clone carrying the host's runtime parameters; point their users at it.</summary>
        private static void RebindMaterials()
        {
            foreach (MirrorSprite s in sprites.Values)
            {
                if (s.Sr != null && s.St.Material != 0 && MaterialSync.Rebind.Contains(s.St.Material)) ApplyMaterial(s);
            }
            foreach (MirrorGraphic g in graphics.Values)
            {
                if (g.G != null && g.St.Material != 0 && MaterialSync.Rebind.Contains(g.St.Material)) ApplyGraphic(g, UiState.ColorBit, g.St.CanvasOrder, g.St.Depth);
            }
            MaterialSync.Rebind.Clear();
        }

        private static Sprite CurrentSprite(MirrorSprite s)
        {
            if (s.Sr != null) return s.Sr.sprite;
            if (s.Mask != null) return s.Mask.sprite;
            return null;
        }

        private static void Diagnostics()
        {
            lastDiag = Time.unscaledTime;
            if (DebugDump.Enabled)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder("[mirror] entities:\n");
                foreach (KeyValuePair<ushort, MirrorSprite> kv in sprites)
                {
                    MirrorSprite s = kv.Value;
                    Sprite sp = CurrentSprite(s);
                    sb.AppendFormat("  #{0} shown={1} key={2} sprite={3} tex={4} pos=({5:0.0},{6:0.0},{7:0.0}) scale=({8:0.00},{9:0.00}) color={10} sort={11}/{12} layer={13} mat={14}\n",
                        kv.Key, s.Shown, Sprites.KeyOf(s.St.Sprite), sp != null ? sp.name : "null", sp != null && sp.texture != null ? sp.texture.name : "null",
                        s.St.X, s.St.Y, s.St.Z, s.St.SX, s.St.SY, s.St.Color, s.St.SortingLayer, s.St.SortingOrder, s.St.Layer, s.Sr != null && s.Sr.sharedMaterial != null ? s.Sr.sharedMaterial.name : "-");
                }
                foreach (KeyValuePair<byte, MirrorCamera> kv in cameras)
                {
                    Camera c = kv.Value.Cam;
                    if (c != null) sb.AppendFormat("  cam{0} en={1} pos={2} size={3} rect={4} mask={5:X} depth={6} clear={7}\n", kv.Key, c.enabled, c.transform.position, c.orthographicSize, c.rect, c.cullingMask, c.depth, c.clearFlags);
                }
                Plugin.Log.LogInfo(sb.ToString());
            }
            Plugin.Log.LogInfo("[mirror] " + Summary());
        }

        public static string Summary()
        {
            int shown = 0, missing = 0, masks = 0;
            string sample = null;
            foreach (MirrorSprite s in sprites.Values)
            {
                if (!s.Shown) continue;
                shown++;
                if (s.Mask != null) masks++;
                if (s.Go != null && s.St.Sprite != 0 && Sprites.NeedsRetry(CurrentSprite(s)))
                {
                    missing++;
                    if (sample == null) sample = Sprites.KeyOf(s.St.Sprite);
                }
            }
            int ui = 0, uiMissing = 0, clipped = 0;
            string uiSample = null;
            foreach (MirrorGraphic g in graphics.Values)
            {
                if (!g.Shown) continue;
                ui++;
                if (g.St.Clip) clipped++;
                Image img = g.G as Image;
                if (img != null && g.St.Sprite != 0 && Sprites.NeedsRetry(img.sprite))
                {
                    uiMissing++;
                    if (uiSample == null) uiSample = Sprites.KeyOf(g.St.Sprite);
                }
            }
            int cams = 0;
            foreach (MirrorCamera c in cameras.Values) if (c.Cam != null && c.Cam.enabled) cams++;
            return string.Format("scene={0} serial={1} loading={2} sprites={3} masks={8} unresolved={4}{5} ui={6} clipped={9} cameras={7} {10}",
                targetScene, LoadedSerial, Loading, shown, missing, sample != null ? " (e.g. " + sample + ")" : "", ui + (uiMissing > 0 ? " uiUnresolved=" + uiMissing + " (e.g. " + uiSample + ")" : ""), cams,
                masks, clipped, MaterialSync.ClientSummary());
        }

        public static void OnMessage(MsgType type, NetReader r)
        {
            switch (type)
            {
                case MsgType.GhostState: GhostWatch.Receive(r);break;
                case MsgType.PartyInfo: UI.PartyHud.Receive(r);break;
                case MsgType.TeamSummary: UI.TeamResults.Receive(r);break;
                case MsgType.BossHealth: UI.BossBar.Receive(r);break;
                case MsgType.Scene: OnScene(r); break;
                case MsgType.MenuTurn: NativeMenus.ReceiveTurn(r); break;
                case MsgType.SpriteDef: Sprites.ReadDefs(r); break;
                case MsgType.MaterialDef: Materials.ReadDefs(r); break;
                case MsgType.FontDef:
                {
                    NetReader copy = r.Slice();
                    Fonts.ReadDefs(r);
                    TmpFonts.ReadDefs(copy);
                    break;
                }
                case MsgType.Snapshot: OnSnapshot(r); break;
                case MsgType.Despawn: OnDespawn(r); break;
                case MsgType.CameraDef: OnCameraDef(r); break;
                case MsgType.Camera: OnCamera(r); break;
                case MsgType.UiSnapshot: OnUiSnapshot(r); break;
                case MsgType.UiDespawn: OnUiDespawn(r); break;
                case MsgType.Audio: AudioSync.OnAudioMessage(r, r.Remaining); break;
                case MsgType.MaterialLayout: MaterialSync.OnLayout(r); break;
                case MsgType.MaterialProps: MaterialSync.OnProps(r); break;
            }
        }

        internal static bool Live(ushort serial)
        {
            return !Loading && serial == LoadedSerial && LoadedSerial != 0;
        }

        // ------------------------------------------------------------------ scenes

        private static void OnScene(NetReader r)
        {
            ushort serial = r.U16();
            string scene = r.Str();
            int level = r.I32();
            int mode = r.I32();
            r.Bool(); // host multiplayer flag
            if (serial == 0 || string.IsNullOrEmpty(scene) || r.Remaining != 0)
                throw new FormatException("Invalid scene");
            if (!waitingForScene && (Loading || previousView!=null) && serial == targetSerial && scene == targetScene) return;
            bool joining=waitingForScene;
            waitingForScene=false;
            attempts=requests=0;retryAt=Time.realtimeSinceStartup;requestAt=retryAt+7f;
            targetSerial = serial;
            targetScene = scene;
            targetLevel = level;
            targetMode = mode;
            if (!Loading && targetSerial == LoadedSerial && targetScene == LoadedScene && SceneManager.GetActiveScene().name == LoadedScene)
            {
                // A second guest's arrival broadcasts Scene to the first one.
                // Only a reconnect is rebuilding behind the previous picture.
                if (joining) AudioSync.RestorePause(UI.LocalSettings.SharedPause);
                if (previousView != null) previousView.SameScene = true;
                loadPending = false;
                if(previousView==null)SendReady();
                return;
            }
            ClearMirror();
            Loading = true;
            loadPending = true;
            if (!SceneLoader.CurrentlyLoading && AssetBundleLoader.loadCounter==0) StartLoad();
        }

        private static void StartLoad()
        {
            loadPending = false;
            loadingSerial=targetSerial;attempts++;
            retryAt=Time.realtimeSinceStartup+8f;
            Plugin.Log.LogInfo("Loading host scene " + targetScene);
            try
            {
                try { SceneLoader.SetCurrentLevel((Levels)targetLevel); } catch { }
                try { Level.SetCurrentMode((Level.Mode)targetMode); } catch { }
                AudioSync.RestorePause(false);
                PauseManager.Reset();
                AllowSceneLoad = true;
                SceneLoader.LoadScene(targetScene, SceneLoader.Transition.Fade, SceneLoader.Transition.Fade, SceneLoader.Icon.Hourglass);
            }
            catch (Exception ex)
            {
                loadPending=true;
                retryAt=Time.realtimeSinceStartup+attempts;
                Plugin.Log.LogWarning("Retrying host scene "+targetScene+" after load error: "+ex.Message);
            }
            finally
            {
                AllowSceneLoad = false;
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Mirroring || scene.name == HostSync.LoadHelperScene || UI.NativeShop.IsPrivate(scene,mode)) return;
            // Every scene that loads while mirroring is frozen, even a stale one the host has already left.
            Freeze(scene);
            // A newer order can be for the very same level (retry). Never bind
            // that new serial to a load started by the discarded connection.
            if(waitingForScene || scene.name!=targetScene || (loadingSerial!=0 && loadingSerial!=targetSerial)) {
                if(!waitingForScene && Loading){loadPending=true;retryAt=Time.realtimeSinceStartup+.15f;}
                return;
            }
            loadingSerial=0;attempts=0;
            loadPending = false;
            ReleaseSceneAssets();
            Sprites.Invalidate();
            Materials.Invalidate();
            MaterialSync.OnClientSceneChanged();
            Fonts.Invalidate();
            TmpFonts.Invalidate();
            LoadedSerial = targetSerial;
            LoadedScene = scene.name;
            Loading = false;
            AudioSync.FlushWaiting(LoadedSerial);
            if (UI.LocalSettings.SharedPause) AudioSync.RestorePause(true);
            SendReady();
            Plugin.Log.LogInfo("Mirroring host scene " + scene.name);
        }

        private static readonly HashSet<string> KeepEnabled = new HashSet<string>
        {
            "AudioManagerComponent", "LevelAudio", "DeferredAudioSource",
        };

        private static readonly Dictionary<Type, bool> imageEffectCache = new Dictionary<Type, bool>();

        private static bool IsImageEffect(Type t)
        {
            bool result;
            if (imageEffectCache.TryGetValue(t, out result)) return result;
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            result = t.GetMethod("OnRenderImage", all) != null;
            imageEffectCache[t] = result;
            return result;
        }

        /// <summary>
        /// Stop the local simulation: sceneLoaded runs after Awake/OnEnable but before Start, so disabling every
        /// gameplay MonoBehaviour here means Level.Start / Map.Start (players, HUD, bosses) never run locally.
        /// </summary>
        private static void Freeze(Scene scene)
        {
            // Keep the inactive card's authored flags. The private card is cloned from this
            // template and enabling every graphic would also show the hidden animation layers.
            Transform template=null;
            if(AbstractEquipUI.Current!=null && AbstractEquipUI.Current.gameObject.scene==scene) {
                var source=(MapEquipUICard)HarmonyLib.AccessTools.Field(typeof(AbstractEquipUI),"playerFour").GetValue(AbstractEquipUI.Current);
                if(source!=null && !source.gameObject.activeSelf)template=source.transform;
            }
            int behaviours = 0;
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || (template!=null && mb.transform.IsChildOf(template))) continue;
                    Type t = mb.GetType();
                    if (KeepEnabled.Contains(t.Name)) continue;
                    if (IsImageEffect(t)) continue;
                    try { ((MonoBehaviour)mb).StopAllCoroutines(); } catch { }
                    mb.enabled = false;
                    behaviours++;
                }
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (Animator a in go.GetComponentsInChildren<Animator>(true)) if(template==null || !a.transform.IsChildOf(template))a.enabled = false;
                foreach (Camera c in go.GetComponentsInChildren<Camera>(true)) c.enabled = false;
                foreach (Canvas c in go.GetComponentsInChildren<Canvas>(true)) c.enabled = false;
                foreach (Collider2D c in go.GetComponentsInChildren<Collider2D>(true)) c.enabled = false;
                foreach (Rigidbody2D rb in go.GetComponentsInChildren<Rigidbody2D>(true)) rb.simulated = false;
            }
            // Level.Start would have created the level's AudioManagerComponent prefab (all level + player SFX).
            try
            {
                if (Level.Current != null && Level.Current.gameObject.scene == scene) LevelAudio.Create();
            }
            catch (Exception ex) { Plugin.Log.LogWarning("LevelAudio.Create failed: " + ex.Message); }
            Plugin.Log.LogInfo("Froze " + behaviours + " behaviours in " + scene.name);
        }

        // ------------------------------------------------------------------ sprites

        private static ushort EntityId(NetReader r)
        {
            uint id = r.VarU();
            if (id == 0 || id >= ushort.MaxValue) throw new FormatException("Invalid entity ID");
            return (ushort)id;
        }

        private static void OnSnapshot(NetReader r)
        {
            if (!Live(r.U16())) return;
            uint frame = r.U32();
            spriteUpdates.Clear();
            // Stage the entire chunk first. A truncated tail must not change
            // what the next delta sees as its baseline or spawn half an actor.
            while (r.Remaining > 0)
            {
                ushort id = EntityId(r);
                uint mask = r.VarU();
                if ((mask & ~SpriteState.All) != 0) throw new FormatException("Invalid sprite mask");
                MirrorSprite s;
                sprites.TryGetValue(id, out s);
                SpriteState next = s == null ? default(SpriteState) : s.St;
                next.Read(r, mask);
                if (mask == 0 || frame == 0 || (s != null && (frame < s.LastFrame || frame <= s.DespawnFrame))) continue;
                if ((s == null || !s.Shown) && mask != SpriteState.All) continue;
                if (next.Layer > 31 || next.Kind > SpriteState.KindMask || next.Material < 0 || next.Sprite < 0)
                    throw new FormatException("Invalid sprite fields");
                spriteUpdates.Add(new UpdateEntry<SpriteState> { Id = id, Mask = mask, State = next });
            }
            foreach (var update in spriteUpdates)
            {
                MirrorSprite s;
                if (!sprites.TryGetValue(update.Id, out s)) sprites[update.Id] = s = new MirrorSprite();
                uint mask=update.Mask;
                // A pooled renderer can become a local sprite or a projectile
                // without moving. Retire any pending eased pose immediately.
                if(s.Moving && (s.St.Owner!=update.State.Owner || s.St.Presentation!=update.State.Presentation)) {
                    s.Duration=s.LastMove=0;
                    mask|=SpriteState.PosXY;
                }
                s.St = update.State;
                s.LastFrame = frame;
                Apply(s, mask);
            }
        }

        private static void Apply(MirrorSprite s, uint mask)
        {
            bool fresh=!s.Shown || s.Go==null || s.BuiltKind!=s.St.Kind;
            if (s.Go == null || s.BuiltKind != s.St.Kind)
            {
                if (s.Go != null) UnityEngine.Object.Destroy(s.Go);
                s.Go = new GameObject(s.St.Kind == SpriteState.KindMask ? "mask" : "m");
                s.Go.transform.SetParent(spriteRoot, false);
                s.Sr = null;
                s.Mask = null;
                if (s.St.Kind == SpriteState.KindMask) s.Mask = s.Go.AddComponent<SpriteMask>();
                else s.Sr = s.Go.AddComponent<SpriteRenderer>();
                s.BuiltKind = s.St.Kind;
                s.Shown = true;
                mask = SpriteState.All;
            }
            if (!s.Shown) { s.Go.SetActive(true); s.Shown = true; }
            Transform t = s.Go.transform;
            SpriteState st = s.St;
            if ((mask & (SpriteState.PosXY | SpriteState.PosZ)) != 0) Position(s,t,st,fresh);
            if ((mask & SpriteState.Rot) != 0) t.eulerAngles = st.Euler;
            if ((mask & SpriteState.Scale) != 0) t.localScale = new Vector3(st.SX, st.SY, 1f);
            if ((mask & SpriteState.SpriteId) != 0) ApplySpriteAsset(s);
            if (s.Mask != null)
            {
                ApplyMask(s, mask);
                return;
            }
            if ((mask & SpriteState.OwnerBit) != 0) PlayerPresentation.Guest(s.Sr, st.Owner, st.Anchor, st.Presentation);
            if ((mask & SpriteState.ColorBit) != 0) s.Sr.color = st.Color;
            if ((mask & SpriteState.Flags) != 0)
            {
                s.Sr.flipX = (st.Bits & 1) != 0;
                s.Sr.flipY = (st.Bits & 2) != 0;
                s.Sr.drawMode = (SpriteDrawMode)((st.Bits >> 2) & 3);
                s.Sr.maskInteraction = (SpriteMaskInteraction)((st.Bits >> 4) & 3);
            }
            if ((mask & SpriteState.Sort) != 0)
            {
                s.Sr.sortingLayerID = st.SortingLayer;
                s.Sr.sortingOrder = st.SortingOrder;
                s.Go.layer = st.Layer;
            }
            if ((mask & SpriteState.Mat) != 0) ApplyMaterial(s);
            if ((mask & SpriteState.Size) != 0 && s.Sr.drawMode != SpriteDrawMode.Simple) s.Sr.size = new Vector2(st.W, st.H);
        }

        private static void ApplyMaterial(MirrorSprite s)
        {
            if (s.St.Material == 0) return;
            Material m = MaterialSync.Resolve(s.St.Material);
            if (m != null) s.Sr.sharedMaterial = m;
        }

        private static void ApplyMask(MirrorSprite s, uint mask)
        {
            SpriteState st = s.St;
            SpriteMask m = s.Mask;
            if ((mask & SpriteState.Sort) != 0)
            {
                m.sortingLayerID = st.SortingLayer;
                m.sortingOrder = st.SortingOrder;
                s.Go.layer = st.Layer;
            }
            if ((mask & SpriteState.MaskBit) != 0)
            {
                m.alphaCutoff = st.Cutoff;
                m.isCustomRangeActive = st.CustomRange;
                if (st.CustomRange)
                {
                    m.frontSortingLayerID = st.FrontLayer;
                    m.frontSortingOrder = st.FrontOrder;
                    m.backSortingLayerID = st.BackLayer;
                    m.backSortingOrder = st.BackOrder;
                }
            }
        }

        private static void ApplySpriteAsset(MirrorSprite s)
        {
            Sprite sprite = Sprites.Get(s.St.Sprite);
            if (s.Sr != null) s.Sr.sprite = sprite;
            else if (s.Mask != null) s.Mask.sprite = sprite;
        }

        private static void ReadRemovals(NetReader r)
        {
            int count = r.Count(1);
            removedIds.Clear();
            for (int i = 0; i < count; i++) removedIds.Add(EntityId(r));
            if (r.Remaining != 0) throw new FormatException("Invalid removal list");
        }

        private static void OnDespawn(NetReader r)
        {
            if (!Live(r.U16())) return;
            uint frame = r.U32();
            ReadRemovals(r);
            foreach (ushort id in removedIds)
            {
                MirrorSprite s;
                // The reliable removal can overtake even the first UDP snapshot.
                // Keep its frame until a newer snapshot legitimately reuses this ID.
                if (!sprites.TryGetValue(id, out s)) sprites[id] = s = new MirrorSprite();
                if (frame < s.LastFrame || frame <= s.DespawnFrame) continue;
                s.DespawnFrame = frame;
                if (s.Go != null && s.Shown)
                {
                    s.Go.SetActive(false);
                    s.Shown = false;
                    PlayerPresentation.Guest(s.Sr, 0, Vector3.zero, 0);
                }
            }
        }

        private static Material FallbackMaterial(string key)
        {
            int bar = key.LastIndexOf('|');
            if (bar < 0) return null;
            Shader shader = Shader.Find(key.Substring(bar + 1));
            if (shader == null) return null;
            Material m = new Material(shader);
            m.name = key.Substring(0, bar);
            ownedAssets.Add(m);
            return m;
        }

        // ------------------------------------------------------------------ cameras

        private static void OnCameraDef(NetReader r)
        {
            ushort serial = r.U16();
            byte id = r.U8();
            string name = r.Str();
            bool ortho = r.Bool();
            int mask = r.I32();
            CameraClearFlags clear = (CameraClearFlags)r.U8();
            Color32 bg = new Color32(r.U8(), r.U8(), r.U8(), r.U8());
            float depth = r.F32();
            float near = r.F32();
            float far = r.F32();
            float fov = r.F32();
            bool cuphead = r.Bool();
            if (serial != targetSerial) return;
            EnsureRoot();
            MirrorCamera mc;
            if (!cameras.TryGetValue(id, out mc))
            {
                GameObject go = new GameObject("cam " + name);
                go.transform.SetParent(cameraRoot, false);
                mc = new MirrorCamera { Cam = go.AddComponent<Camera>() };
                mc.Cam.enabled = false; // until the first transform update
                cameras[id] = mc;
            }
            Camera c = mc.Cam;
            c.orthographic = ortho;
            c.cullingMask = mask;
            c.clearFlags = clear;
            c.backgroundColor = bg;
            c.depth = depth;
            c.nearClipPlane = near;
            c.farClipPlane = far;
            c.fieldOfView = fov;
            mc.CupheadLetterbox = cuphead;
        }

        private static void OnCamera(NetReader r)
        {
            ushort serial = r.U16();
            uint frame = r.U32();
            int count = r.U8();
            if (!Live(serial)) return;
            if (count > 16 || r.Remaining != count * 49) throw new FormatException("Invalid camera snapshot");
            updatedCameras.Clear();
            for (int i = 0; i < count; i++)
            {
                byte id = r.U8();
                Vector3 p = new Vector3(r.F32(), r.F32(), r.F32());
                Quaternion q = new Quaternion(r.F32(), r.F32(), r.F32(), r.F32());
                float size = r.F32();
                Rect rect = new Rect(r.F32(), r.F32(), r.F32(), r.F32());
                MirrorCamera mc;
                if (!cameras.TryGetValue(id, out mc) || mc.Cam == null || frame < mc.LastFrame) continue;
                Transform t = mc.Cam.transform;
                t.position = p;
                t.rotation = q;
                mc.Cam.orthographicSize = size;
                mc.Cam.rect = mc.CupheadLetterbox ? Letterbox.Viewport() : rect;
                mc.Cam.enabled = true;
                mc.LastFrame = frame;
                updatedCameras.Add(id);
            }
            foreach (KeyValuePair<byte, MirrorCamera> kv in cameras)
            {
                if (!updatedCameras.Contains(kv.Key) && kv.Value.Cam != null && frame >= kv.Value.LastFrame)
                {
                    kv.Value.Cam.enabled = false;
                    kv.Value.LastFrame = frame;
                }
            }
        }

        private static readonly HashSet<byte> updatedCameras = new HashSet<byte>();

        // ------------------------------------------------------------------ UGUI


        /// <summary>Private layer for mirrored UI so no mirrored scene camera draws it twice.</summary>
        private const int UiLayer = 31;
        private static Camera uiCamera;

        /// <summary>
        /// Cuphead draws its HUD through ScreenSpace-Camera canvases (UICamera); some of its UI materials
        /// (e.g. mat_ui_overlay_100, Sprites/Color/Overlay) render white on an Overlay canvas, so do the same.
        /// </summary>
        private static Camera UiCamera()
        {
            if (uiCamera != null) return uiCamera;
            GameObject go = new GameObject("mirror ui camera");
            go.transform.SetParent(uiRoot.transform, false);
            go.transform.position = new Vector3(0f, 0f, -10000f);
            uiCamera = go.AddComponent<Camera>();
            uiCamera.orthographic = true;
            uiCamera.orthographicSize = 360f;
            uiCamera.clearFlags = CameraClearFlags.Depth;
            uiCamera.cullingMask = 1 << UiLayer;
            uiCamera.depth = 11f; // above the mirrored UICamera (10), below SceneLoader (90) and the film renderer (100)
            uiCamera.nearClipPlane = 0.1f;
            uiCamera.farClipPlane = 100f;
            return uiCamera;
        }

        private static Canvas CanvasFor(short order)
        {
            Canvas c;
            if (canvases.TryGetValue(order, out c) && c != null) return c;
            GameObject go = new GameObject("canvas " + order);
            go.layer = UiLayer;
            go.transform.SetParent(uiRoot.transform, false);
            c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = UiCamera();
            c.planeDistance = 10f;
            c.sortingOrder = order;
            canvases[order] = c;
            return c;
        }

        private static void OnUiSnapshot(NetReader r)
        {
            if (!Live(r.U16())) return;
            uint frame = r.U32();
            uiUpdates.Clear();
            while (r.Remaining > 0)
            {
                ushort id = EntityId(r);
                uint mask = r.VarU();
                if ((mask & ~UiState.All) != 0) throw new FormatException("Invalid graphic mask");
                MirrorGraphic g;
                graphics.TryGetValue(id, out g);
                UiState next = g == null ? default(UiState) : g.St;
                next.Read(r, mask);
                if (mask == 0 || frame == 0 || (g != null && frame <= g.DespawnFrame)) continue;
                if (g != null && frame < g.LastFrame)
                {
                    // A reliable label may arrive after a newer transform. Keep
                    // the live layout and apply only genuinely newer text.
                    if (!g.Shown || frame <= g.LastTextFrame || (mask & UiState.TextBit) == 0 || next.Kind != g.St.Kind) continue;
                    var live = g.St;
                    live.Merge(ref next, UiState.TextBit);
                    next = live;
                    mask = UiState.TextBit;
                }
                if ((g == null || !g.Shown) && mask != UiState.All) continue;
                if (next.Kind > UiState.KindRawImage || next.Sprite < 0 || next.Font < 0 || next.Material < 0)
                    throw new FormatException("Invalid graphic fields");
                uiUpdates.Add(new UpdateEntry<UiState> { Id = id, Mask = mask, State = next });
            }
            foreach (var update in uiUpdates)
            {
                MirrorGraphic g;
                if (!graphics.TryGetValue(update.Id, out g)) graphics[update.Id] = g = new MirrorGraphic();
                short oldOrder = g.St.CanvasOrder;
                int oldDepth = g.St.Depth;
                g.St = update.State;
                g.LastFrame = Math.Max(g.LastFrame, frame);
                if ((update.Mask & (UiState.TextBit | UiState.KindBit)) != 0) g.LastTextFrame = frame;
                ApplyGraphic(g, update.Mask, oldOrder, oldDepth);
            }
            uiUpdates.Clear();
        }

        private static void ApplyGraphic(MirrorGraphic g, uint mask, short oldOrder, int oldDepth)
        {
            UiState st = g.St;
            if (g.Go == null || g.BuiltKind != st.Kind)
            {
                if (g.Go != null) UnityEngine.Object.Destroy(g.Go);
                g.Go = new GameObject("ui", typeof(RectTransform));
                g.Go.layer = UiLayer;
                g.Rt = (RectTransform)g.Go.transform;
                g.Rt.SetParent(CanvasFor(st.CanvasOrder).transform, false);
                g.Rt.anchorMin = Vector2.zero;
                g.Rt.anchorMax = Vector2.zero;
                g.Rt.pivot = new Vector2(0.5f, 0.5f);
                switch (st.Kind)
                {
                    case UiState.KindText:
                        Text text = g.Go.AddComponent<Text>();
                        text.horizontalOverflow = HorizontalWrapMode.Overflow;
                        text.verticalOverflow = VerticalWrapMode.Overflow;
                        text.raycastTarget = false;
                        g.G = text;
                        break;
                    case UiState.KindTmp:
                        // Rebuild the host's text with its matching shipped TrueType face. This avoids
                        // SDF atlas/preset mismatches in the frozen client and preserves the game's typefaces.
                        Text mapped = g.Go.AddComponent<Text>();
                        mapped.raycastTarget=false;
                        mapped.horizontalOverflow=HorizontalWrapMode.Overflow;
                        mapped.verticalOverflow=VerticalWrapMode.Overflow;
                        g.G=mapped;
                        break;
                    default:
                        Image img = g.Go.AddComponent<Image>();
                        img.raycastTarget = false;
                        g.G = img;
                        break;
                }
                g.BuiltKind = st.Kind;
                g.Shown = true;
                g.ClipApplied = false;
                g.LayoutValid = false;
                g.ClipDirty = true;
                g.LayoutDirty = true;
                mask = UiState.All;
                dirtyCanvases.Add(st.CanvasOrder);
            }
            if (!g.Shown) { g.Go.SetActive(true); g.Shown = true; g.LayoutDirty = true; g.ClipDirty = true; }
            if ((mask & UiState.Order) != 0 && (st.CanvasOrder != oldOrder || st.Depth != oldDepth))
            {
                if (st.CanvasOrder != oldOrder) g.Rt.SetParent(CanvasFor(st.CanvasOrder).transform, false);
                dirtyCanvases.Add(st.CanvasOrder);
                dirtyCanvases.Add(oldOrder);
                g.LayoutDirty = true;
            }
            if ((mask & (UiState.ColorBit | UiState.Mat)) != 0)
            {
                Material m = st.Material != 0 ? MaterialSync.Resolve(st.Material) : null;
                Color color = st.Color;
                if (m != null && m.shader != null && m.shader.name.IndexOf("Overlay", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // Cuphead's Sprites/Color/Overlay UI materials treat vertex colour 0.5 as "untinted" and do not render
                    // correctly outside their original canvas setup; approximate with the default UI material.
                    m = null;
                    color = new Color(Mathf.Clamp01(color.r * 2f), Mathf.Clamp01(color.g * 2f), Mathf.Clamp01(color.b * 2f), color.a);
                }
                g.G.material=st.Kind==UiState.KindTmp?null:m;
                g.G.color=color;
                // A new/rebound material may rebuild CanvasRenderer state, including clipping.
                g.LayoutDirty = true;
                g.ClipDirty = true;
            }
            Image image = g.G as Image;
            if (image != null)
            {
                if ((mask & UiState.SpriteId) != 0) image.sprite = Sprites.Get(st.Sprite);
                image.enabled=st.Sprite==0 || image.sprite!=null;
                if ((mask & UiState.Fill) != 0)
                {
                    image.type = (Image.Type)st.ImageType;
                    image.fillMethod = (Image.FillMethod)st.FillMethod;
                    image.fillOrigin = st.FillOrigin;
                    image.fillClockwise = st.FillClockwise;
                    image.preserveAspect = st.PreserveAspect;
                    image.fillAmount = st.FillAmount;
                }
            }
            if ((mask & UiState.TextBit) != 0) ApplyText(g);
            // Place it now: snapshots can arrive after this frame's LayoutGraphics, and a new graphic would otherwise
            // draw one frame at the canvas corner (unclipped).
            if ((mask & (UiState.SpriteId | UiState.Fill | UiState.TextBit)) != 0)
            {
                // Asset/text updates can rebuild native UI rendering without changing the replicated rectangle.
                g.LayoutDirty = true;
                g.ClipDirty = true;
            }
            if ((mask & (UiState.RectBit | UiState.ClipBit)) != 0) g.LayoutDirty = true;
            if (g.LayoutDirty) LayoutGraphic(g, Letterbox.Pixels());
        }

        internal static Camera ProjectionCamera(Renderer renderer)
        {
            Camera result=null;
            var visibleCameras = previousView == null ? cameras : previousView.Cameras;
            foreach(var entry in visibleCameras.Values) {
                Camera camera=entry.Cam;
                if(camera==null || !camera.enabled || !entry.CupheadLetterbox ||
                    (camera.cullingMask & (1<<renderer.gameObject.layer))==0)continue;
                Vector3 viewport=camera.WorldToViewportPoint(renderer.bounds.center);
                if(viewport.z<camera.nearClipPlane || viewport.z>camera.farClipPlane)continue;
                if(result==null || camera.depth>result.depth)result=camera;
            }
            return result;
        }
        internal static Font FontForSdf(string key)
        {
            Font best=null;int length=0;
            foreach(FontLoader.FontType type in Enum.GetValues(typeof(FontLoader.FontType))) {
                if(type==FontLoader.FontType.None)continue;
                try {
                    string family=FontLoader.GetFilename(type);
                    if(key.StartsWith(family,StringComparison.Ordinal) && family.Length>length) {
                        best=FontLoader.GetFont(type);length=family.Length;
                    }
                } catch(KeyNotFoundException) { }
            }
            return best!=null?best:Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
        private static Font TmpTrueType(int id)
        {
            string key=TmpFonts.KeyOf(id);
            int bar=key.IndexOf('|');if(bar>=0)key=key.Substring(bar+1);
            return FontForSdf(key);
        }
        private static void ApplyText(MirrorGraphic g)
        {
            UiState st=g.St;
            Text text=g.G as Text;if(text==null)return;
            bool mapped=st.Kind==UiState.KindTmp;
            Font font=mapped?TmpTrueType(st.Font):Fonts.Get(st.Font);
            if(font!=null)text.font=font;
            else if(text.font==null)text.font=Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.text=(st.Text??"").Replace("\\n","\n");
            text.fontSize=Mathf.Max(1,Mathf.RoundToInt(st.FontSize*Letterbox.Pixels().height));
            text.supportRichText=st.RichText;
            if(mapped) {
                int alignment=st.Alignment<HostSync.TmpAlignments.Length?HostSync.TmpAlignments[st.Alignment]:5;
                int row=alignment/4,col=alignment%4;
                int vertical=row==0?0:row==2?2:1;
                text.alignment=(TextAnchor)(vertical*3+Mathf.Min(col,2));
                text.fontStyle=(FontStyle)((st.FontStyle&1)!=0?((st.FontStyle&2)!=0?3:1):((st.FontStyle&2)!=0?2:0));
                text.lineSpacing=1f; // TMP sends an additive offset; Text uses a line-height multiplier.
                text.material=null;
                if((st.FontStyle&16)!=0)text.text=text.text.ToUpperInvariant();
                if((st.FontStyle&8)!=0)text.text=text.text.ToLowerInvariant();
            } else {
                text.alignment=(TextAnchor)st.Alignment;
                text.fontStyle=(FontStyle)st.FontStyle;
                text.lineSpacing=st.LineSpacing;
            }
        }

        private static Rect lastBox;
        private static readonly Dictionary<RectTransform,Rect> layoutParentRects = new Dictionary<RectTransform,Rect>();

        private static void LayoutGraphics()
        {
            Rect box = Letterbox.Pixels();
            bool boxChanged = box != lastBox;
            lastBox = box;
            layoutParentRects.Clear();
            foreach (MirrorGraphic g in graphics.Values)
            {
                if (g.Go == null || !g.Shown) continue;
                RectTransform parent = g.Rt.parent as RectTransform;
                Rect parentRect = default(Rect);
                if (parent != null && !layoutParentRects.TryGetValue(parent, out parentRect))
                {
                    parentRect = parent.rect;
                    layoutParentRects[parent] = parentRect;
                }
                if (boxChanged && g.St.Kind != UiState.KindImage)
                {
                    ApplyText(g);
                    g.LayoutDirty = true;
                    g.ClipDirty = true;
                }
                if (!g.LayoutValid || g.LayoutDirty || boxChanged || box != g.LayoutBox || parent != g.LayoutParent || parentRect != g.LayoutParentRect)
                    LayoutGraphic(g, box);
            }
        }

        private static void LayoutGraphic(MirrorGraphic g, Rect box)
        {
            UiState st = g.St;
            Vector2 position = new Vector2(box.x + st.CX * box.width, box.y + st.CY * box.height);
            Vector2 size = new Vector2(st.W * box.width, st.H * box.height);
            RectTransform parent = g.Rt.parent as RectTransform;
            Rect parentRect = parent == null ? default(Rect) : parent.rect;
            bool rebuild = !g.LayoutValid || parent != g.LayoutParent;
            // Network refreshes can repeat unchanged fields. Avoid redundant native setter/rebuild work.
            if (rebuild || position != g.LayoutPosition) g.Rt.anchoredPosition = position;
            if (rebuild || size != g.LayoutSize) g.Rt.sizeDelta = size;
            if (rebuild || st.Angle != g.LayoutAngle) g.Rt.localEulerAngles = new Vector3(0f, 0f, st.Angle);
            if (st.Clip)
            {
                // Canvas-local rect, as RectMask2D computes it: anchors sit at the canvas' bottom-left corner.
                Rect clip = Rect.MinMaxRect(
                    parentRect.xMin + box.x + st.ClipX0 * box.width, parentRect.yMin + box.y + st.ClipY0 * box.height,
                    parentRect.xMin + box.x + st.ClipX1 * box.width, parentRect.yMin + box.y + st.ClipY1 * box.height);
                if (rebuild || g.ClipDirty || !g.ClipApplied || clip != g.LayoutClip)
                    g.G.canvasRenderer.EnableRectClipping(clip);
                g.LayoutClip = clip;
                g.ClipApplied = true;
            }
            else if (g.ClipApplied)
            {
                g.G.canvasRenderer.DisableRectClipping();
                g.ClipApplied = false;
            }
            g.LayoutPosition = position; g.LayoutSize = size; g.LayoutAngle = st.Angle;
            g.LayoutBox = box; g.LayoutParent = parent; g.LayoutParentRect = parentRect;
            g.LayoutDirty = false; g.LayoutValid = true; g.ClipDirty = false;
        }

        private static readonly Dictionary<short,List<MirrorGraphic>> sortBuckets = new Dictionary<short,List<MirrorGraphic>>();
        private static readonly Comparison<MirrorGraphic> depthComparison = CompareGraphicDepth;
        private static int CompareGraphicDepth(MirrorGraphic a, MirrorGraphic b) { return a.St.Depth.CompareTo(b.St.Depth); }

        private static void SortCanvases()
        {
            foreach (short order in dirtyCanvases)
            {
                List<MirrorGraphic> bucket;
                if (!sortBuckets.TryGetValue(order, out bucket)) { bucket = new List<MirrorGraphic>(); sortBuckets[order] = bucket; }
                bucket.Clear();
            }
            // Group dirty canvases in one dictionary pass, rather than rescanning all graphics for each canvas.
            foreach (MirrorGraphic g in graphics.Values)
            {
                if (g.Go != null && dirtyCanvases.Contains(g.St.CanvasOrder)) sortBuckets[g.St.CanvasOrder].Add(g);
            }
            foreach (short order in dirtyCanvases)
            {
                List<MirrorGraphic> bucket = sortBuckets[order];
                bucket.Sort(depthComparison);
                for (int i = 0; i < bucket.Count; i++) if (bucket[i].Rt.GetSiblingIndex() != i) bucket[i].Rt.SetSiblingIndex(i);
                bucket.Clear();
            }
            dirtyCanvases.Clear();
        }

        private static void OnUiDespawn(NetReader r)
        {
            if (!Live(r.U16())) return;
            uint frame = r.U32();
            ReadRemovals(r);
            foreach (ushort id in removedIds)
            {
                MirrorGraphic g;
                if (!graphics.TryGetValue(id, out g)) graphics[id] = g = new MirrorGraphic();
                if (frame < g.LastFrame || frame <= g.DespawnFrame) continue;
                g.DespawnFrame = frame;
                if (g.Go != null && g.Shown) { g.Go.SetActive(false); g.Shown = false; }
            }
        }
    }

    /// <summary>While mirroring, the client's game must not load scenes or write the save file on its own.</summary>
    [HarmonyPatch]
    internal static class ClientGuards
    {
        [HarmonyPatch(typeof(SceneLoader), "LoadScene", new[] { typeof(Scenes), typeof(SceneLoader.Transition), typeof(SceneLoader.Transition), typeof(SceneLoader.Icon), typeof(SceneLoader.Context) }), HarmonyPrefix]
        private static bool LoadScene()
        {
            return !ClientMirror.Mirroring || ClientMirror.AllowSceneLoad;
        }

        [HarmonyPatch(typeof(SceneLoader), "ReloadLevel"), HarmonyPrefix]
        private static bool ReloadLevel()
        {
            return !ClientMirror.Mirroring || ClientMirror.AllowSceneLoad;
        }

        [HarmonyPatch(typeof(PlayerData), "SaveCurrentFile"), HarmonyPrefix]
        private static bool SaveCurrentFile()
        {
            return !ClientMirror.Mirroring;
        }
    }
}
