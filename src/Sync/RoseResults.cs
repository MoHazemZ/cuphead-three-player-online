// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using CupheadOnline.Net;

namespace CupheadOnline.Sync
{
    // WinScreen only supplies one- and two-actor layouts. Preserve the board,
    // score and language-specific title, and position portraits by actual seat.
    [HarmonyPatch(typeof(WinScreen), "Awake")]
    internal static class RoseResults
    {
        private static readonly int[] seats = new int[3], picks = new int[3];
        private static int count;
        private static SpriteRenderer body, blink, rose;
        private static GameObject pendingRoot, nativePair;
        private static bool hideBody;

        private static bool Playing(int seat)
        {
            return seat == 1 || (Session.Role == Role.Host &&
                (seat == 2 ? Session.SecondConnected : Session.ThirdConnected));
        }

        private static SpriteRenderer Find(GameObject root, string name)
        {
            if (root != null)
                foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                    if (sr.name == name) return sr;
            return null;
        }

        private static int Index(int choice)
        {
            for (int i = 0; i < count; i++) if (picks[i] == choice) return i;
            return -1;
        }

        private static void Postfix(GameObject ___OnePlayerCuphead, GameObject ___OnePlayerMugman,
            GameObject ___OnePlayerChalice, GameObject ___TwoPlayerCupheadMugman,
            GameObject ___TwoPlayerMugmanCuphead, GameObject ___TwoPlayerCupheadChalice,
            GameObject ___TwoPlayerChaliceCuphead, GameObject ___TwoPlayerMugmanChalice,
            GameObject ___TwoPlayerChaliceMugman)
        {
            body = blink = rose = null;
            pendingRoot = nativePair = null;
            count = 0;
            if (Session.Role == Role.Client) return;
            for (int pos = 1; pos <= 3; pos++)
            {
                int seat = Session.Number(pos);
                if (!Playing(seat)) continue;
                int pick = Session.Role == Role.Host ? CharacterSelection.Choice(seat)
                    : (CustomP1Selector.Selected ? 2 : -1);
                if ((uint)pick >= 3 || Index(pick) >= 0) return;
                seats[count] = pos;
                picks[count++] = pick;
            }
            if (Index(2) < 0 || !CustomAnimationLibrary.HasResults) return;
            foreach (GameObject root in new[] { ___OnePlayerCuphead, ___OnePlayerMugman, ___OnePlayerChalice,
                ___TwoPlayerCupheadMugman, ___TwoPlayerMugmanCuphead, ___TwoPlayerCupheadChalice,
                ___TwoPlayerChaliceCuphead, ___TwoPlayerMugmanChalice, ___TwoPlayerChaliceMugman })
            {
                if (root == null || !root.activeInHierarchy) continue;
                // Only remember the scene here. Let all native animators and canvases
                // initialize before attaching or enabling anything in their hierarchy.
                pendingRoot = root;
                nativePair = ___TwoPlayerCupheadMugman;
                return;
            }
        }

        private static void Arrange(GameObject root, GameObject pair)
        {
            SpriteRenderer cup = Find(root, "Cuphead"), mug = Find(root, "Mugman");
            // A cookie can replace either actor in the stock layout. Get the original
            // animated portrait from the same scene when the chosen hero is absent.
            bool needCup = Index(0) >= 0 || (cup == null && mug == null);
            bool needMug = Index(1) >= 0;
            SpriteRenderer extraCup = needCup && cup == null ? Find(pair,"Cuphead") : null;
            SpriteRenderer extraMug = needMug && mug == null ? Find(pair,"Mugman") : null;
            if ((needCup && cup == null && extraCup == null) || (needMug && mug == null && extraMug == null)) return;
            if (extraCup != null) cup = Object.Instantiate(extraCup,root.transform,false);
            if (extraMug != null) mug = Object.Instantiate(extraMug,root.transform,false);

            foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.name == "NAME") sr.gameObject.SetActive(false);
                if (sr.name.IndexOf("chalice",System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                    sr.name.IndexOf("title",System.StringComparison.OrdinalIgnoreCase) < 0)
                    sr.gameObject.SetActive(false);
            }
            body = cup != null ? cup : mug;
            blink = Find(body.gameObject,"BlinkLayer");
            hideBody = Index(body == cup ? 0 : 1) < 0;
            if (mug != null && mug != body && Index(1) < 0) mug.gameObject.SetActive(false);
            var go = new GameObject(CharacterSelection.CustomName + " Results",typeof(SpriteRenderer));
            go.layer = body.gameObject.layer;
            go.transform.SetParent(root.transform,false);
            rose = go.GetComponent<SpriteRenderer>();
            rose.sharedMaterial = body.sharedMaterial;
            rose.sortingLayerID = body.sortingLayerID;
            rose.sortingOrder = body.sortingOrder;
            for (int i = 0; i < count; i++)
            {
                int pick = picks[i];
                SpriteRenderer actor = pick == 2 ? rose : pick == 0 ? cup : mug;
                actor.gameObject.SetActive(true);
                // The native board covers the middle 568 units. Fit two portraits in
                // the left margin for trios, with P3 on the right, in reading order.
                bool trio = count == 3;
                float x = count == 1 ? -304f : !trio ? (i == 0 ? -454f : 454f)
                    : (i == 0 ? -544f : i == 1 ? -375f : 454f);
                float y = count == 1 ? -42f : pick == 2 ? -60f : pick == 0 ? -50f : -60f;
                float size = 1f;
                if (trio)
                {
                    size = pick == 2 ? .615f : pick == 0 ? .53f : .51f;
                    y = pick == 2 ? -33f : pick == 0 ? -42f : -39f;
                }
                Transform t = actor.transform;
                Vector3 scale = t.localScale * size;
                if (pick == 2) rose.flipX = x > 0f;
                else if ((t.position.x > 0f) != (x > 0f)) scale.x *= -1f;
                t.localScale = scale;
                float pivot = pick == 1 ? Mathf.Sign(x)*23f*size : 0f;
                t.position = new Vector3(x-pivot,y,body.transform.position.z);
                AddLabel(root.transform, x, trio ? 134f : count == 1 ? -296f : 207f,
                    (count > 1 ? "P" + seats[i] + "  " : "") + CharacterSelection.DisplayName(pick).ToUpperInvariant());
            }
        }

        private static void AddLabel(Transform parent, float x, float y, string name)
        {
            var go = new GameObject("Results label",typeof(RectTransform),typeof(Canvas));
            go.layer = body.gameObject.layer;
            go.transform.SetParent(parent,false);
            go.transform.position = new Vector3(x,y,body.transform.position.z);
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerID = body.sortingLayerID;
            canvas.sortingOrder = body.sortingOrder+1;
            Vector2 size = count == 3 ? new Vector2(158f,37f) : new Vector2(211f,44f);
            ((RectTransform)canvas.transform).sizeDelta = size;
            var plateObject = new GameObject("Plate",typeof(RectTransform),typeof(Image));
            plateObject.layer = go.layer;
            plateObject.transform.SetParent(go.transform,false);
            var plate = plateObject.GetComponent<Image>();
            plate.rectTransform.sizeDelta = size;
            plate.color = new Color32(24,22,35,212);
            plate.raycastTarget = false;
            var textObject = new GameObject("Name",typeof(RectTransform),typeof(Text));
            textObject.layer = go.layer;
            textObject.transform.SetParent(go.transform,false);
            Text label = textObject.GetComponent<Text>();
            label.rectTransform.sizeDelta = size;
            label.font = FontLoader.GetFont(FontLoader.FontType.CupheadMemphis_Medium_merged);
            label.fontSize = count == 3 ? 20 : 25;
            label.color = new Color32(255,240,189,255);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.text = name;
        }

        internal static void Tick()
        {
            if (pendingRoot != null && !SceneLoader.CurrentlyLoading)
            {
                GameObject root = pendingRoot;
                pendingRoot = null;
                Arrange(root,nativePair);
                nativePair = null;
            }
            if (body == null || rose == null) return;
            Sprite art;
            if ((blink != null && blink.enabled && blink.gameObject.activeInHierarchy &&
                CustomAnimationLibrary.TryGet(blink.sprite,out art)) ||
                CustomAnimationLibrary.TryGet(body.sprite,out art))
                rose.sprite = MercyArt.Victory(art);
            rose.color = body.color;
            if (hideBody)
            {
                // Keep the native animation running as Mercy's clock, including its blink track.
                body.enabled = false;
                if (blink != null) blink.color = Color.clear;
            }
        }
    }
}
