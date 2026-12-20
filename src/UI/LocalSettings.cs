// C# 7.3, Cuphead GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Globalization;
using HarmonyLib;
using BepInEx.Configuration;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using UnityEngine;

namespace CupheadOnline.UI
{
    internal static class LocalSettings
    {
        private enum Page { Closed, Controls, Display }
        private sealed class Binding
        {
            public string label;
            public ConfigEntry<KeyCode> first, second;
            public int action;
            public bool Held { get { return Input.GetKey(first.Value) || Input.GetKey(second.Value); } }
            public bool Down { get { return Input.GetKeyDown(first.Value) || Input.GetKeyDown(second.Value); } }
        }
        private static readonly List<Binding> bindings = new List<Binding>();
        private static readonly VirtualPad keyboard = new VirtualPad(), blocked = new VirtualPad();
        private static Binding controls, display, pause, unequip;
        private static Binding zoomOut, zoomIn, zoomReset;
        private static ConfigEntry<bool> custom, mouseAim, mouseDash, showCursor;
        internal static ConfigEntry<float> TeammateOpacity;
        internal static ConfigEntry<bool> LocalArrow;
        internal static ConfigEntry<int> ArrowSize, CrosshairSize;
        internal static ConfigEntry<bool> HideTeammates, HideTeammateShots, ShowRevive, PinkShots, MercyEnergy, SmoothFriends;
        internal static ConfigEntry<float> TeammateShotOpacity;
        private static string teammatePercent, shotPercent;
        private static ConfigEntry<string> graphics;
        private static Page page;
        private static ConfigEntry<KeyCode> capture;
        private static bool ownsFreeze, suppressUntilRelease;
        private static int mask, sampleFrame = -1, captureFrame;
        private static Rect window;
        private static Vector2 scroll;
        private static Vector2 displayScroll;
        private static string width, height, graphicsError;
        private static bool fullscreen, vsync;
        internal static bool Capturing { get { return capture != null || captureFrame == Time.frameCount; } }
        internal static bool Open { get { return page != Page.Closed; } }
        internal static bool PointerEnabled { get { return mouseAim!=null && (mouseAim.Value || mouseDash.Value) && !Blocked &&
            NativeMenus.InLevel && Level.Current!=null && Level.Current.playerMode==PlayerMode.Level &&
            !NativeMenus.BackContext && !SceneLoader.CurrentlyLoading; } }
        internal static bool AimCursor { get { return PointerEnabled && showCursor.Value; } }
        internal static bool EscapeDown {get {return Input.GetKeyDown(KeyCode.Escape);}}
        internal static bool EscapeHeld {get {return Input.GetKey(KeyCode.Escape);}}
        internal static bool NativePauseDown {get {return EscapeDown && custom!=null && !custom.Value && !Blocked &&
            NativeMenus.InLevel && !NativeMenus.BackContext && NativeMenus.AllowPause;}}
        internal static bool BlocksNativePause {get {return Open || PrivatePause.Open || mask!=0 || Intermission.Holding || RoomPanel.Modal || Capturing || suppressUntilRelease;}}
        internal static bool CanUseMenu {get {return !Open && !Capturing && !RoomPanel.Modal && !Overlay.Visible && !suppressUntilRelease && !NativeOnlineMenu.IsOpen;}}
        internal static bool OtherPause {get {return (mask & ~(1<<((Session.Role==Role.Client?Session.NativeSlot:1)-1)))!=0;}}
        internal static bool MenuButton(CupheadButton button,bool down)
        {
            if(!CanUseMenu || !Application.isFocused)return false;
            if(button==CupheadButton.Cancel && (down?EscapeDown:EscapeHeld))return true;
            if(button==CupheadButton.Pause && !custom.Value && (down?EscapeDown:EscapeHeld))return true;
            if(custom.Value) {
                foreach(var binding in bindings)if(binding.action==(int)button)return down?binding.Down:binding.Held;
                return false;
            }
            if(!Rewired.ReInput.isReady)return false;
            bool before=RemoteInput.Sampling;
            try {
                RemoteInput.Sampling=true;
                var local=Rewired.ReInput.players.GetPlayer(0);
                return local!=null && (down?local.GetButtonDown((int)button):local.GetButton((int)button));
            } finally {RemoteInput.Sampling=before;}
        }
        internal static bool NativeBackDown {get {return EscapeDown && !Open && !Overlay.Visible && !Capturing && !suppressUntilRelease && NativeMenus.BackContext;}}
        internal static bool NativeBackHeld {get {return EscapeHeld && !Open && !Overlay.Visible && !Capturing && !suppressUntilRelease && NativeMenus.BackContext;}}
        private static bool Blocked { get { return Open || PrivatePause.Open || mask != 0 || Intermission.Holding || RoomPanel.Modal || Overlay.Visible || !Application.isFocused || suppressUntilRelease; } }
        internal static bool NativeMenuDirection(int action,bool down)
        {
            if(custom==null || custom.Value || Blocked || !NativeMenus.BackContext)return false;
            KeyCode key=action==(int)CupheadButton.MenuLeft?KeyCode.LeftArrow:action==(int)CupheadButton.MenuRight?KeyCode.RightArrow:KeyCode.None;
            return key!=KeyCode.None && (down?Input.GetKeyDown(key):Input.GetKey(key));
        }

        private static Binding Bind(string name, int id, KeyCode key, KeyCode alt = KeyCode.None)
        {
            Binding b = new Binding { label = name, action = id,
                first = Plugin.Instance.Config.Bind("Local controls", name, key, "Primary binding."),
                second = Plugin.Instance.Config.Bind("Local controls", name + " alternate", alt, "Alternate binding.") };
            bindings.Add(b); return b;
        }
        internal static void Init()
        {
            var config = Plugin.Instance.Config;
            custom = config.Bind("Local controls", "Use custom keyboard", false, "Use the F10 bindings for the local seat.");
            mouseAim = config.Bind("Local controls", "Aim at cursor", false, "Choose a shooting direction on foot. Planes use the original controls.");
            mouseDash = config.Bind("Local controls", "Dash toward cursor", false, "On foot, dash left or right toward the mouse even while running the other way. Does not steer shots or planes.");
            TeammateOpacity=config.Bind("Local display","Teammate opacity",.4f,"Other characters opacity on this computer, from 0 to 1.");
            LocalArrow=config.Bind("Local display","Arrow below my character",true,"Mark the character controlled on this computer.");
            ArrowSize=config.Bind("Local display","Player marker size",52,"Arrow height in pixels (24 to 120).");
            CrosshairSize=config.Bind("Local display","Crosshair size",44,"Crosshair diameter in pixels (16 to 120).");
            HideTeammates=config.Bind("Local display","Hide teammates",false,"Hide other living characters on this computer only. Your own character stays visible.");
            HideTeammateShots=config.Bind("Local display","Hide teammate shots",false,"Hide friends' bullets and owned weapon effects on this computer. Your own shots and enemy attacks stay visible.");
            TeammateShotOpacity=config.Bind("Local display","Teammate shot opacity",1f,"Other players' bullets opacity on this computer, from 0 to 1.");
            PinkShots=config.Bind("Local display","Mercy pink shots",false,"Add a pink ki glow to Mercy's shots on this screen.");
            MercyEnergy=config.Bind("Local display","Mercy energy effects",true,"Show Mercy's cosmetic entrance, death and revival effects.");
            SmoothFriends=config.Bind("Local display","Smooth teammate movement",false,"Gently smooth remote characters when updates arrive unevenly.");
            ShowRevive=config.Bind("Local display","Always show revive ghosts",true,"Show other players' death ghosts at their native opacity even when teammates are hidden or faded to zero.");
            showCursor = config.Bind("Local controls", "Show aim cursor", true, "Show the cursor when aiming.");
            Bind("Move left", -1, KeyCode.A, KeyCode.LeftArrow); Bind("Move right", -2, KeyCode.D, KeyCode.RightArrow);
            Bind("Move up", -3, KeyCode.W, KeyCode.UpArrow); Bind("Move down", -4, KeyCode.S, KeyCode.DownArrow);
            Bind("Jump or parry", 2, KeyCode.Space, KeyCode.Z); Bind("Shoot", 3, KeyCode.Mouse0, KeyCode.X);
            Bind("EX or super", 4, KeyCode.Mouse1, KeyCode.V); Bind("Switch weapon", 5, KeyCode.Tab, KeyCode.Mouse2);
            Bind("Lock aim", 6, KeyCode.LeftControl); Bind("Dash or shrink plane", 7, KeyCode.LeftShift);
            unequip=Bind("Unequip item",-11,KeyCode.LeftShift);
            pause = Bind("Pause", 8, KeyCode.Escape); Bind("Next page", 11, KeyCode.E); Bind("Previous page", 12, KeyCode.Q);
            Bind("Confirm", 13, KeyCode.Return, KeyCode.Z); Bind("Back", 14, KeyCode.Escape, KeyCode.X);
            Bind("Equip menu", 15, KeyCode.Backspace); Bind("Menu up", 16, KeyCode.UpArrow, KeyCode.W);
            Bind("Menu left", 18, KeyCode.LeftArrow, KeyCode.A); Bind("Menu down", 19, KeyCode.DownArrow, KeyCode.S);
            Bind("Menu right", 20, KeyCode.RightArrow, KeyCode.D); Bind("Swap", 26, KeyCode.C);
            controls = Bind("Controls menu", -5, KeyCode.F10); display = Bind("Display menu", -6, KeyCode.F11);

            zoomOut=Bind("Camera zoom out",-8,KeyCode.F6); zoomIn=Bind("Camera zoom in",-9,KeyCode.F7);
            zoomReset=Bind("Reset camera zoom",-10,KeyCode.Home);
            graphics = config.Bind("Local display", "Mode", "", "Local width,height,fullscreen,vsync.");
            string[] parts = graphics.Value.Split(',');
            int w,h;
            if (parts.Length == 4 && int.TryParse(parts[0],out w) && int.TryParse(parts[1],out h) && ValidSize(w,h))
            { Screen.SetResolution(w,h,parts[2]=="1"); QualitySettings.vSyncCount = parts[3]=="1" ? 1 : 0; }
        }
        private static bool ValidSize(int w,int h) { return w >= 640 && w <= 16384 && h >= 360 && h <= 16384; }
        internal static Vector2 AimPoint(out Rect area)
        {
            area=Letterbox.Pixels();
            if(Session.Role!=Role.Client && CupheadLevelCamera.Current!=null && CupheadLevelCamera.Current.camera!=null)
                area=CupheadLevelCamera.Current.camera.pixelRect;
            Vector2 point=Input.mousePosition;
            return new Vector2(Mathf.Clamp(point.x,area.xMin,area.xMax),Mathf.Clamp(point.y,area.yMin,area.yMax));
        }
        internal static void SampleAim(PadState pad)
        {
            pad.MouseAim = pad.MouseDash = false;
            if (!PointerEnabled || Screen.width < 1 || Screen.height < 1) return;
            Rect area;
            Vector2 point=AimPoint(out area);
            if(area.width<=0 || area.height<=0)return;
            pad.MouseViewport = new Vector2((point.x-area.x)/area.width,(point.y-area.y)/area.height);
            pad.MouseAim = mouseAim.Value;
            pad.MouseDash = mouseDash.Value;
        }
        private static void SampleKeyboard()
        {
            if (sampleFrame == Time.frameCount) return;
            sampleFrame = Time.frameCount;
            var pad = keyboard.Latest;
            pad.Held = 0;
            foreach (var b in bindings)
            {
                if (b.action < 0 || (b.action == 8 && Session.Role != Role.None && !NativeMenus.AllowPause)) continue;
                if (b.Held) pad.Held |= 1u << b.action;
                if (b.Down) pad.Presses[b.action]++;
            }
            if(NativeBackHeld)pad.Held|=1u<<(int)CupheadButton.Cancel;
            if(NativeBackDown && !Input.GetKeyDown(bindings.Find(b=>b.action==(int)CupheadButton.Cancel).first.Value) &&
                !Input.GetKeyDown(bindings.Find(b=>b.action==(int)CupheadButton.Cancel).second.Value))pad.Presses[(int)CupheadButton.Cancel]++;
            // Shift is native Equip/Unequip in cards, and Dash in levels.
            if(NativeMenus.Equipment) {
                if(unequip.Held)pad.Held|=1u<<15;
                if(unequip.Down)pad.Presses[15]++;
            }
            pad.Axes[0] = (bindings[1].Held?1:0) - (bindings[0].Held?1:0);
            pad.Axes[1] = (bindings[2].Held?1:0) - (bindings[3].Held?1:0);
            pad.Axes[2] = Bit(pad,20)-Bit(pad,18); pad.Axes[3] = Bit(pad,16)-Bit(pad,19);
            SampleAim(pad);
        }
        private static int Bit(PadState pad,int id) { return (int)((pad.Held >> id) & 1); }
        internal static bool CameraShortcut(KeyCode original)
        {
            if (Blocked || Capturing || controls.Down || display.Down || NativeOnlineMenu.IsOpen || Input.GetKeyDown(Plugin.OnlineKey)) return false;
            switch (original)
            {
                case KeyCode.F5: return false;
                case KeyCode.F8: return zoomOut.Down;
                case KeyCode.F9: return zoomIn.Down;
                case KeyCode.F10: return zoomReset.Down;
                default: return Input.GetKeyDown(original);
            }
        }
        internal static VirtualPad LocalPad()
        {
            if (custom == null) return null;
            if (Blocked) return blocked;
            if (!custom.Value) return null;
            SampleKeyboard(); return keyboard;
        }
        internal static PadState GuestInput()
        {
            if(PersonalMenus.LocalOpen || ClientMirror.Loading || SceneLoader.CurrentlyLoading)return blocked.Latest;
            var pad = LocalPad();
            return pad == null ? null : pad.Latest;
        }
        internal static bool ClearEquipmentDown {get {return custom.Value ? unequip.Down : MenuButton(CupheadButton.EquipMenu,true);}}
        internal static bool CustomKeys {get {return custom.Value;}}
        internal static string PromptKey(CupheadButton action) {
            string key=null;
            if(custom.Value) {
                var binding=action==CupheadButton.EquipMenu?unequip:bindings.Find(b=>b.action==(int)action);
                if(binding!=null) {
                    var code=binding.first.Value!=KeyCode.None?binding.first.Value:binding.second.Value;
                    if(code!=KeyCode.None)key=code.ToString().ToUpperInvariant();
                }
            } else if(Rewired.ReInput.isReady) {
                // Guests send local player zero's input even when assigned to P2 or P3.
                key=CupheadInput.InputDisplayForButton(action,0).text;
            }
            if(string.IsNullOrEmpty(key))return action==CupheadButton.Cancel?"ESC":"UNBOUND";
            switch(key) {
                case "RETURN":return "ENTER";
                case "ESCAPE":return "ESC";
                case "LEFTSHIFT":return "L SHIFT";
                case "RIGHTSHIFT":return "R SHIFT";
                case "MOUSE0":return "LMB";
                case "MOUSE1":return "RMB";
                case "MOUSE2":return "MMB";
                default:return key;
            }
        }
        internal static bool SharedPause {get {return mask!=0 || Intermission.Holding;}}
        internal static bool PartyPaused {get {return SharedPause || PrivatePause.Open || Open;}}
        private static void Freeze(bool value)
        {
            // PrivatePause opens the native card immediately, bypassing the game's
            // OnPauseSound coroutine. Apply the same mix once per shared pause.
            // AudioSync delivers these calls to the guests with the world pause.
            if (value && PauseManager.state == PauseManager.State.Unpaused)
            {
                // The native join banner may have just released its own freeze.
                if (!ownsMix && !SceneLoader.CurrentlyLoading && (NativeMenus.InLevel || Map.Current != null))
                {
                    PauseMix(true);
                    ownsMix = true;
                }
                PauseManager.Pause();
                ownsFreeze = true;
            }
            if (!value && ownsFreeze)
            {
                ownsFreeze = false;
                if (ownsMix) { ownsMix = false; PauseMix(false); }
                PauseManager.Unpause();
            }
        }
        private static bool ownsMix;
        internal static void PauseMix(bool paused)
        {
            if (paused)
            {
                AudioManager.HandleSnapshot(AudioManager.Snapshots.Paused.ToString(), .15f);
                AudioManager.PauseAllSFX();
            }
            else
            {
                if (!SceneLoader.CurrentlyLoading)
                    AudioManager.SnapshotReset(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, .1f);
                AudioManager.UnpauseAllSFX();
            }
        }
        internal static void SendMask(Connection connection)
        {
            var w = new NetWriter(1); w.U8((byte)mask); connection.SendReliable(MsgType.PrivatePause,w);
        }
        internal static void SetSlotPaused(int slot, bool value)
        {
            if (Session.Role != Role.Host) return;
            int bit = 1 << (slot-1), next = value ? (mask|bit) : (mask & ~bit);
            if (next == mask) return;
            mask = next; TickPause();
            if (Session.SecondConnected && Session.Connection != null) SendMask(Session.Connection);
            if (Session.ThirdConnected && Session.ThirdConnection != null) SendMask(Session.ThirdConnection);
        }
        internal static void TickPause()
        {
            if(Session.Role!=Role.Host)return;
            bool live=NativeMenus.InLevel && !SceneLoader.CurrentlyLoading && Level.Current.Started && !Level.Current.Ending;
            Intermission.Tick(Time.realtimeSinceStartup,mask,live,HostSync.CurrentSerial);
            Freeze(SharedPause);
        }
        internal static void ReceiveMask(int value) { mask = value & 7; }
        internal static void ClientConnected()
        {
            if (!Open && !PrivatePause.Open) return;
            var request=new NetWriter(1); request.Bool(true);
            Session.Connection.SendReliable(MsgType.PrivatePause,request);
        }
        internal static void OpenControls() { SetPage(Page.Controls); }
        internal static void OpenDisplay() { SetPage(Page.Display); }
        internal static void EndSession()
        {
            Intermission.Reset();
            PrivatePause.Reset();
            mask = 0; page = Page.Closed; capture = null; Freeze(false); NativeMenus.Reset();
        }
        private static void SetPage(Page next)
        {
            bool before = Open;
            page = next; capture = null; scroll = Vector2.zero;
            if (next == Page.Display)
            {
                width = Screen.width.ToString(); height = Screen.height.ToString(); fullscreen = Screen.fullScreen;
                teammatePercent=Percent(TeammateOpacity.Value);shotPercent=Percent(TeammateShotOpacity.Value);
                vsync = QualitySettings.vSyncCount > 0; graphicsError = null;
            }
            if (before == Open) return;
            if (Open) { Overlay.Visible = false; keyboard.Reset(); }
            else suppressUntilRelease = true;
            UpdatePause();
        }
        internal static void UpdatePause()
        {
            bool paused=Open || PrivatePause.Open;
            if(!paused)suppressUntilRelease=true;
            if (Session.Role == Role.Host) SetSlotPaused(1,paused);
            else if (Session.Role == Role.None) Freeze(paused);
            else if (Session.State == LinkState.Connected)
            { var w = new NetWriter(1); w.Bool(paused); Session.Connection.SendReliable(MsgType.PrivatePause,w); }
        }
        internal static void Tick()
        {
            if (suppressUntilRelease && !EscapeHeld && !controls.Held && !display.Held && !Input.GetMouseButton(0)) suppressUntilRelease = false;
            PrivatePause.CheckScene();
            if(RoomPanel.HandleKeys()){suppressUntilRelease=true;return;}
            if (Capturing || !Application.isFocused) return;
            if(EscapeDown) {
                if(Open){SetPage(Page.Closed);return;}
                if(Overlay.Visible){Overlay.Visible=false;suppressUntilRelease=true;return;}
            }
            if (!EscapeDown && !NativeOnlineMenu.TypingAddress)
            {
                if (controls.Down) { SetPage(page == Page.Controls ? Page.Closed : Page.Controls); return; }
                if (display.Down) { SetPage(page == Page.Display ? Page.Closed : Page.Display); return; }
            }
            PrivatePause.Tick();
            if(!Blocked && !NativeOnlineMenu.IsOpen && !EscapeDown && Session.Role!=Role.Client) {
                if(zoomOut.Down)Cuphead8Mod.ChangeCameraScale(.1f);
                if(zoomIn.Down)Cuphead8Mod.ChangeCameraScale(-.1f);
                if(zoomReset.Down)Cuphead8Mod.ResetCameraScale();
            }
            // A settings shortcut never toggles a second menu underneath it.
            if (Open && pause.Down) SetPage(Page.Closed);
        }
        internal static void Draw()
        {
            if (!Open)
            {
                if (mask != 0 && (!PrivatePause.Open || OtherPause))
                {
                    string who = "";
                    for (int i=0;i<3;i++) if ((mask & (1<<i))!=0) who += (who.Length==0?"":", ")+"P"+Session.Number(i+1);
                    GUI.Box(new Rect((Screen.width-235)/2,18,235,30),"Paused by " + who);
                }
                return;
            }
            float w=Mathf.Min(490,Screen.width-16), h=Mathf.Min(page == Page.Controls ? 590 : page == Page.Display ? 590 : 250,Screen.height-16);
            window=new Rect((Screen.width-w)/2,(Screen.height-h)/2,w,h);
            GUI.depth=-100;
            Color previous=GUI.color; GUI.color=new Color(.08f,.075f,.075f,.96f);
            GUI.DrawTexture(window,Texture2D.whiteTexture); GUI.color=previous;
            GUISkin previousSkin=GUI.skin;GUI.skin=MenuTheme.Skin;
            GUI.ModalWindow(0x143CA9,window,DrawWindow,"YOUR SETTINGS");
            GUI.skin=previousSkin;
        }
        private static void DrawWindow(int id)
        {
            GUILayout.BeginArea(new Rect(12,52,window.width-24,window.height-61));
            if (capture != null)
            {
                GUILayout.Label("Press a keyboard key or mouse button.");
                Rect clearRect=GUILayoutUtility.GetRect(120,28), cancelRect=GUILayoutUtility.GetRect(120,28);
                Event e=Event.current;
                if (GUI.Button(clearRect,"Clear this binding")) { capture.Value=KeyCode.None; capture=null; captureFrame=Time.frameCount; }
                else if (GUI.Button(cancelRect,"Cancel rebinding")) { capture=null; captureFrame=Time.frameCount; }
                else if (captureFrame != Time.frameCount && (e.type == EventType.KeyDown && e.keyCode != KeyCode.None || e.type == EventType.MouseDown && e.button>=0 && e.button<=6 && !clearRect.Contains(e.mousePosition) && !cancelRect.Contains(e.mousePosition)))
                {
                    KeyCode key=e.type==EventType.MouseDown ? (KeyCode)((int)KeyCode.Mouse0+e.button) : e.keyCode;
                    bool menuShortcut=capture==Plugin.MenuKey || capture==controls.first || capture==controls.second ||
                        capture==display.first || capture==display.second;
                    if(key!=KeyCode.Escape || !menuShortcut)capture.Value=key;
                    capture=null; captureFrame=Time.frameCount; e.Use();
                }
            }
            else
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Controls")) SetPage(Page.Controls);
                if (GUILayout.Button("Display")) SetPage(Page.Display);
                if (GUILayout.Button("Resume")) SetPage(Page.Closed);
                GUILayout.EndHorizontal();
                if (page==Page.Controls)
                {
                    custom.Value=GUILayout.Toggle(custom.Value,"Use custom keyboard and mouse bindings");
                    mouseAim.Value=GUILayout.Toggle(mouseAim.Value,"Aim weapons at cursor");
                    mouseDash.Value=GUILayout.Toggle(mouseDash.Value,"Dash toward cursor");
                    GUILayout.Label("On foot, the mouse picks the dash direction. Run controls stay the same.");
                    showCursor.Value=GUILayout.Toggle(showCursor.Value,"Show aim cursor");
                    scroll=GUILayout.BeginScrollView(scroll);
                    SizeSlider("Crosshair",CrosshairSize,16);
                    foreach (var b in bindings)
                    {
                        GUILayout.BeginHorizontal(); GUILayout.Label(b.label,GUILayout.Width(151));
                        BindButton(b.first); BindButton(b.second); GUILayout.EndHorizontal();
                    }
                    GUILayout.BeginHorizontal(); GUILayout.Label("Online menu",GUILayout.Width(151)); BindButton(Plugin.MenuKey); GUILayout.EndHorizontal();
                    GUILayout.EndScrollView();
                }
                else if (page==Page.Display)
                {
                    displayScroll=GUILayout.BeginScrollView(displayScroll);
                    PartyOptions.Draw();
                    LocalArrow.Value=GUILayout.Toggle(LocalArrow.Value,"Arrow below my character");
                    SizeSlider("Player marker",ArrowSize,24);
                    SizeSlider("Crosshair",CrosshairSize,16);
                    GUILayout.BeginHorizontal(); GUILayout.Label("Resolution"); width=GUILayout.TextField(width,5); GUILayout.Label("×"); height=GUILayout.TextField(height,5); GUILayout.EndHorizontal();
                    GUILayout.Label("Mercy on your screen");
                    PinkShots.Value=GUILayout.Toggle(PinkShots.Value,"Pink projectile glow (auto-saved)");
                    MercyEnergy.Value=GUILayout.Toggle(MercyEnergy.Value,"Entrance, death and revival effects");
                    GUILayout.Label("Other players - only on your screen");
                    HideTeammates.Value=GUILayout.Toggle(HideTeammates.Value,"Hide teammates");
                    OpacityField("Teammate opacity",TeammateOpacity,ref teammatePercent);
                    SmoothFriends.Value=GUILayout.Toggle(SmoothFriends.Value,"Smooth teammate movement on uneven connections");
                    ShowRevive.Value=GUILayout.Toggle(ShowRevive.Value,"Always show teammates needing revival");
                    HideTeammateShots.Value=GUILayout.Toggle(HideTeammateShots.Value,"Hide friends' bullets and weapon effects");
                    OpacityField("Friends' bullet opacity",TeammateShotOpacity,ref shotPercent);
                    GUILayout.Label("Your own character, shots and enemy attacks stay visible.");
                    fullscreen=GUILayout.Toggle(fullscreen,"Fullscreen"); vsync=GUILayout.Toggle(vsync,"VSync");
                    if (GUILayout.Button("Apply resolution, fullscreen and VSync"))
                    {
                        int w,h;
                        if (int.TryParse(width,out w) && int.TryParse(height,out h) && ValidSize(w,h))
                        { Screen.SetResolution(w,h,fullscreen); QualitySettings.vSyncCount=vsync?1:0; graphics.Value=w+","+h+","+(fullscreen?"1":"0")+","+(vsync?"1":"0"); graphicsError=null; }
                        else graphicsError="Enter a resolution from 640 × 360 through 16384 × 16384.";
                    }
                    if (graphicsError!=null) GUILayout.Label(graphicsError);
                    GUILayout.EndScrollView();
                }
            }
            GUILayout.EndArea();
        }
        private static void SizeSlider(string label,ConfigEntry<int> setting,int min)
        {
            int size=Mathf.Clamp(setting.Value,min,120);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label+"  "+size+" px",GUILayout.Width(200));
            int next=Mathf.RoundToInt(GUILayout.HorizontalSlider(size,min,120));
            GUILayout.EndHorizontal();
            if(next!=setting.Value)setting.Value=next;
        }
        private static string Percent(float value) {return (Mathf.Clamp01(value)*100f).ToString("0.####",CultureInfo.InvariantCulture);}
        private static void OpacityField(string label,ConfigEntry<float> setting,ref string text)
        {
            GUILayout.BeginHorizontal();GUILayout.Label(label);
            string previous=text;
            text=GUILayout.TextField(text ?? Percent(setting.Value),12,GUILayout.Width(76));
            GUILayout.Label("%",GUILayout.Width(24));GUILayout.EndHorizontal();
            float number;
            if(float.TryParse((text??"").Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out number) && !float.IsNaN(number) && !float.IsInfinity(number) && number>=0 && number<=100) {if(text!=previous)setting.Value=number/100f;}
            else GUILayout.Label("Enter a percentage from 0 to 100.");
            float value=GUILayout.HorizontalSlider(Mathf.Clamp01(setting.Value),0f,1f);
            if(!Mathf.Approximately(value,setting.Value)){setting.Value=value;text=Percent(value);}
        }
        private static void BindButton(ConfigEntry<KeyCode> key)
        { if (GUILayout.Button(key.Value.ToString(),GUILayout.MinWidth(75))) { capture=key; captureFrame=Time.frameCount; } }
    }

    // The original multiplayer patch also binds F8 and F10 to camera scale even with its debug panel closed.
    [HarmonyPatch(typeof(Cuphead8Debug),"Update")]
    internal static class CameraKeys
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var original=AccessTools.Method(typeof(Input),"GetKeyDown",new[]{typeof(KeyCode)});
            var replacement=AccessTools.Method(typeof(LocalSettings),"CameraShortcut");
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(original)) instruction.operand=replacement;
                yield return instruction;
            }
        }
    }
    [HarmonyPatch(typeof(Cuphead8Debug),"OnGUI")]
    internal static class CameraLabels
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var instruction in instructions)
            {
                switch (instruction.operand as string)
                {
                    case "CUPHEAD 8P DEBUG  |  F5: HIDE": instruction.operand="MULTIPLAYER DEBUG"; break;
                    case "Hide (F5)": instruction.operand="Hide"; break;
                    case "Zoom Out (F8)": instruction.operand="Zoom out"; break;
                    case "Zoom In (F9)": instruction.operand="Zoom in"; break;
                    case "Reset (F10)": instruction.operand="Reset zoom"; break;
                }
                yield return instruction;
            }
        }
    }
}
