using UnityEngine;
using UnityEngine.UI;

namespace MachWorks.MouseAim
{
    internal sealed class Sight
    {
        Texture2D ring, cross, arrow;
        Canvas canvas;
        CanvasGroup opacity;
        RawImage target, aircraft;


        public void Dispose()
        {
            if (canvas) Object.Destroy(canvas.gameObject);
            if (ring) Object.Destroy(ring);
            if (cross) Object.Destroy(cross);
            if (arrow) Object.Destroy(arrow);
        }

        // Generate the small antialiased HUD sprites once. The dark edge stays visible on clouds.
        static Texture2D Sprite(int type)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
                { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp,
                  filterMode = FilterMode.Trilinear };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float a = Mathf.Abs(x - 63.5f), b = Mathf.Abs(y - 63.5f);
                float r = Mathf.Sqrt(a * a + b * b);
                // A fine hollow ring and four short dark ticks. A narrow contrasting edge
                // keeps both legible when they overlap the sky, terrain or one another.
                float stroke = Mathf.Max(Mathf.Min(a, b) - 4.2f,
                    Mathf.Abs(Mathf.Max(a, b) - 32f) - 18f);
                float d = type == 0 ? Mathf.Abs(r - 49f) - 2.35f
                    : type == 1 ? stroke
                    : Mathf.Max(Mathf.Abs(x - 92f + b * 1.1f) - 6f, b - 42f);
                Color pale = new Color(.99f, 1f, .96f);
                Color dark = new Color(.09f, .11f, .10f);
                bool ticks = type == 1;
                float core = Mathf.Clamp01(.5f - d);
                Color pixel = Color.Lerp(ticks ? pale : dark, ticks ? dark : pale, core);
                pixel.a = Mathf.Clamp01((ticks ? 5f : 3.4f) - d) *
                    Mathf.Lerp(ticks ? .63f : .47f, ticks ? .94f : .88f, core);
                pixels[y*n+x] = pixel;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        static T Element<T>(Transform parent, string name) where T : Graphic
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var graphic = obj.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        void Create()
        {
            if (!ring) { ring = Sprite(0); cross = Sprite(1); arrow = Sprite(2); }
            var root = new GameObject("Mouse Aim", typeof(RectTransform), typeof(Canvas));
            root.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(root);
            canvas = root.GetComponent<Canvas>();
            opacity = root.AddComponent<CanvasGroup>();
            opacity.blocksRaycasts = false;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            target = Element<RawImage>(root.transform, "Target");
            aircraft = Element<RawImage>(root.transform, "Aircraft");
        }

        public void Hide()
        {
            if (canvas && canvas.enabled) canvas.enabled = false;
        }

        public void FadeOut(float dt)
        {
            if (!canvas || !canvas.enabled) return;
            opacity.alpha = Mathf.MoveTowards(opacity.alpha, 0f, dt / .16f);
            if (opacity.alpha <= 0f) Hide();
        }

        public void Draw(Camera cam, Vector3 nose, Vector3 aim, float scale, bool markers, float alpha)
        {
            if (!markers) { Hide(); return; }
            if (!canvas) Create();
            canvas.enabled = true;
            opacity.alpha = alpha;
            float unit = Mathf.Clamp(Screen.height / 1080f, .84f, 2.8f) * scale;
            Marker(cam, aim, target, ring, 31f * unit);
            Marker(cam, nose, aircraft, cross, 19f * unit);
        }
        void Marker(Camera cam, Vector3 direction, RawImage image, Texture2D texture, float width)
        {
            Vector3 local = cam.transform.InverseTransformDirection(direction);
            float focal = cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f));
            Vector2 v = new Vector2(local.x, local.y) * (focal / Mathf.Max(.001f, local.z));
            Vector2 centre = cam.pixelRect.center - new Vector2(Screen.width, Screen.height) * .5f;
            Vector2 extent = new Vector2(cam.pixelWidth, cam.pixelHeight) * .47f - Vector2.one * (width * .5f);
            float edge = Mathf.Max(Mathf.Abs(v.x) / Mathf.Max(1f, extent.x),
                                   Mathf.Abs(v.y) / Mathf.Max(1f, extent.y));
            bool offscreen = edge > 1f || local.z <= 0f;
            if (offscreen && edge < .001f) { image.enabled = false; return; }
            image.enabled = true;
            image.texture = offscreen ? arrow : texture;
            image.color = offscreen && texture == cross ? new Color(.78f, .80f, .77f, .9f) : Color.white;
            var rect = image.rectTransform;
            rect.anchoredPosition = centre + (offscreen ? v / edge : v);
            rect.sizeDelta = Vector2.one * (offscreen ? width * .77f : width);
            rect.localRotation = offscreen ? Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg)
                                           : Quaternion.identity;
        }
    }
}

