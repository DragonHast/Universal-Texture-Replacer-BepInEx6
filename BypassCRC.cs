using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[BepInPlugin("com.mod.universalreplacer", "Universal Texture Replacer", "4.0.0")]
public class UniversalTextureReplacer : BasePlugin
{
    public static Dictionary<string, Texture2D> CustomTextures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
    public static HashSet<int> PatchedIds = new HashSet<int>();

    [DllImport("gdiplus.dll", CharSet = CharSet.Unicode)]
    private static extern int GdiplusStartup(out IntPtr token, ref StartupInput input, out IntPtr output);

    [DllImport("gdiplus.dll", CharSet = CharSet.Unicode)]
    private static extern int GdipCreateBitmapFromFile(string filename, out IntPtr bitmap);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGetImageWidth(IntPtr image, out uint width);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGetImageHeight(IntPtr image, out uint height);

    [DllImport("gdiplus.dll")]
    private static extern int GdipBitmapLockBits(IntPtr bitmap, ref Rect rect, uint flags, int format, out BitmapData lockedData);

    [DllImport("gdiplus.dll")]
    private static extern int GdipBitmapUnlockBits(IntPtr bitmap, ref BitmapData lockedData);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDisposeImage(IntPtr image);

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInput
    {
        public uint Version;
        public IntPtr Callback;
        public bool SuppressBackgroundThread;
        public bool SuppressExternalCodecs;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int X, Y, Width, Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapData
    {
        public uint Width, Height;
        public int Stride, PixelFormat;
        public IntPtr Scan0, Reserved;
    }

    public override void Load()
    {
        var log = BepInEx.Logging.Logger.CreateLogSource("TexReplacer");
        string modsDir = Path.Combine(Paths.GameRootPath, "Mods");

        if (!Directory.Exists(modsDir))
        {
            Directory.CreateDirectory(modsDir);
        }
        else
        {
            foreach (string filePath in Directory.GetFiles(modsDir, "*.png", SearchOption.AllDirectories))
            {
                string keyName = Path.GetFileNameWithoutExtension(filePath);
                Texture2D tex = LoadPngViaGdiPlus(filePath);
                if (tex != null)
                {
                    CustomTextures[keyName] = tex;
                    log.LogInfo($"[+] Загружен мод: '{keyName}.png' ({tex.width}x{tex.height})");
                }
            }
        }

        // Моментальный перехват назначения спрайта для 2D-объектов и UI-картинок
        var harmony = new Harmony("com.mod.universalreplacer");
        var setSpriteMethod = typeof(SpriteRenderer).GetProperty("sprite")?.GetSetMethod();
        if (setSpriteMethod != null)
        {
            harmony.Patch(setSpriteMethod, postfix: new HarmonyMethod(typeof(UniversalTextureReplacer), nameof(OnSetSpriteRenderer)));
        }

        var setUiSpriteMethod = typeof(Image).GetProperty("sprite")?.GetSetMethod();
        if (setUiSpriteMethod != null)
        {
            harmony.Patch(setUiSpriteMethod, postfix: new HarmonyMethod(typeof(UniversalTextureReplacer), nameof(OnSetUiImage)));
        }

        ClassInjector.RegisterTypeInIl2Cpp<UniversalReplacerBehaviour>();
        var go = new GameObject("UniversalTextureReplacerObj");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.DontUnloadUnusedAsset;
        go.AddComponent<UniversalReplacerBehaviour>();

        Log.LogInfo("=== Universal Texture Replacer v4.0.0 ЗАПУЩЕН! (Поддержка 2D + UI, защита от зависаний) ===");
    }

    public static void OnSetSpriteRenderer(SpriteRenderer __instance)
    {
        try { TryApplyToSpriteRenderer(__instance, true); } catch { }
    }

    public static void OnSetUiImage(Image __instance)
    {
        try { TryApplyToUiImage(__instance, true); } catch { }
    }

    public static string CleanName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }

    public static Texture2D FindMatchingTexture(Texture t, string sprName, Transform tr)
    {
        if (CustomTextures.Count == 0 || t == null) return null;

        string texN = CleanName(t.name);
        if (string.IsNullOrEmpty(texN)) return null;

        string sprN = CleanName(sprName);
        string sceneN = CleanName(SceneManager.GetActiveScene().name);
        string rootN = (tr != null && tr.root != null) ? CleanName(tr.root.name) : "";
        string sizeStr = $"{t.width}x{t.height}";

        string keyRootSized = $"{texN}@{rootN}_{sizeStr}";
        string keySceneSized = $"{texN}@{sceneN}_{sizeStr}";
        string keySceneRoot = $"{texN}@{sceneN}_{rootN}";
        string keyScene = $"{texN}@{sceneN}";
        string keyRoot = $"{texN}@{rootN}";
        string keyExact = $"{texN}#{sprN}_{sizeStr}";
        string keySized = $"{texN}_{sizeStr}";
        string keySimple = texN;

        Texture2D customTex = null;
        if (!CustomTextures.TryGetValue(keyRootSized, out customTex) &&
            !CustomTextures.TryGetValue(keySceneSized, out customTex) &&
            !CustomTextures.TryGetValue(keySceneRoot, out customTex) &&
            !CustomTextures.TryGetValue(keyScene, out customTex) &&
            !CustomTextures.TryGetValue(keyRoot, out customTex) &&
            !CustomTextures.TryGetValue(keyExact, out customTex) &&
            !CustomTextures.TryGetValue(keySized, out customTex))
        {
            CustomTextures.TryGetValue(keySimple, out customTex);
        }
        return customTex;
    }

    public static void TryApplyToSpriteRenderer(SpriteRenderer sr, bool force = false)
    {
        if (sr == null || sr.sprite == null) return;
        int id = sr.GetInstanceID();
        if (!force && PatchedIds.Contains(id)) return;

        var t = sr.sprite.texture;
        if (t == null || t.width <= 4 || t.height <= 4) return;

        Texture2D customTex = FindMatchingTexture(t, sr.sprite.name, sr.transform);
        if (customTex != null)
        {
            var mpb = new MaterialPropertyBlock();
            sr.GetPropertyBlock(mpb);
            mpb.SetTexture("_MainTex", customTex);
            sr.SetPropertyBlock(mpb);
            PatchedIds.Add(id);
        }
    }

    public static void TryApplyToUiImage(Image img, bool force = false)
    {
        if (img == null || img.sprite == null) return;
        int id = img.GetInstanceID();
        if (!force && PatchedIds.Contains(id)) return;

        var t = img.sprite.texture;
        if (t == null || t.width <= 4 || t.height <= 4) return;

        Texture2D customTex = FindMatchingTexture(t, img.sprite.name, img.transform);
        if (customTex != null)
        {
            // Для UI-оверлеев создаём лёгкий спрайт с нашей текстурой
            var oldSp = img.sprite;
            var newSp = Sprite.Create(
                customTex,
                new UnityEngine.Rect(0, 0, customTex.width, customTex.height),
                new Vector2(0.5f, 0.5f),
                oldSp.pixelsPerUnit,
                0,
                SpriteMeshType.FullRect
            );
            newSp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            img.sprite = newSp;
            PatchedIds.Add(id);
        }
    }

    private static Texture2D LoadPngViaGdiPlus(string path)
    {
        var input = new StartupInput { Version = 1 };
        GdiplusStartup(out _, ref input, out _);
        if (GdipCreateBitmapFromFile(path, out IntPtr bmp) != 0 || bmp == IntPtr.Zero) return null;

        GdipGetImageWidth(bmp, out uint w);
        GdipGetImageHeight(bmp, out uint h);
        var rect = new Rect { X = 0, Y = 0, Width = (int)w, Height = (int)h };
        if (GdipBitmapLockBits(bmp, ref rect, 1, 0x26200A, out BitmapData data) != 0)
        {
            GdipDisposeImage(bmp);
            return null;
        }

        int byteCount = (int)(w * h * 4);
        byte[] raw = new byte[byteCount];
        for (int y = 0; y < h; y++)
        {
            IntPtr srcRow = IntPtr.Add(data.Scan0, (int)((h - 1 - y) * data.Stride));
            int dstOffset = (int)(y * w * 4);
            Marshal.Copy(srcRow, raw, dstOffset, (int)(w * 4));
            for (int x = 0; x < w * 4; x += 4)
            {
                byte b = raw[dstOffset + x];
                raw[dstOffset + x] = raw[dstOffset + x + 2];
                raw[dstOffset + x + 2] = b;
            }
        }

        GdipBitmapUnlockBits(bmp, ref data);
        GdipDisposeImage(bmp);

        var tex = new Texture2D((int)w, (int)h, TextureFormat.RGBA32, false);
        tex.LoadRawTextureData(raw);
        tex.Apply(false, false);
        tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return tex;
    }
}

public class UniversalReplacerBehaviour : MonoBehaviour
{
    public UniversalReplacerBehaviour(IntPtr ptr) : base(ptr) { }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private const int VK_F6 = 0x75;

    public void Update()
    {
        if ((GetAsyncKeyState(VK_F6) & 1) != 0)
        {
            DumpSceneAssetsSafe();
        }

        if (UniversalTextureReplacer.CustomTextures.Count == 0) return;

        try
        {
            foreach (var sr in FindObjectsOfType<SpriteRenderer>())
            {
                UniversalTextureReplacer.TryApplyToSpriteRenderer(sr, false);
            }
            foreach (var img in FindObjectsOfType<Image>())
            {
                UniversalTextureReplacer.TryApplyToUiImage(img, false);
            }
        }
        catch { }
    }

    private void DumpSceneAssetsSafe()
    {
        var log = BepInEx.Logging.Logger.CreateLogSource("TexReplacer");
        try
        {
            string sceneN = UniversalTextureReplacer.CleanName(SceneManager.GetActiveScene().name);
            var sb = new StringBuilder();
            sb.AppendLine($"=== АССЕТЫ СЦЕНЫ: {sceneN} ===");
            sb.AppendLine();

            var printed = new HashSet<string>();

            // 1. Обычные 2D-спрайты
            sb.AppendLine("--- [2D Спрайты (SpriteRenderer)] ---");
            foreach (var sr in FindObjectsOfType<SpriteRenderer>())
            {
                try
                {
                    if (sr == null || sr.sprite == null) continue;
                    var t = sr.sprite.texture;
                    if (t == null || t.width <= 4 || t.height <= 4) continue;

                    string texN = UniversalTextureReplacer.CleanName(t.name);
                    if (string.IsNullOrEmpty(texN)) continue;

                    string rootN = (sr.transform != null && sr.transform.root != null) ? UniversalTextureReplacer.CleanName(sr.transform.root.name) : "";
                    string line = $"Имя файла: {texN}@{rootN}_{t.width}x{t.height}.png | Объект: {sr.gameObject.name}";
                    if (printed.Add(line)) sb.AppendLine(line);
                }
                catch { }
            }

            // 2. Интерфейс и оверлеи (UI.Image)
            sb.AppendLine();
            sb.AppendLine("--- [Интерфейс и Оверлеи (UI.Image)] ---");
            foreach (var img in FindObjectsOfType<Image>())
            {
                try
                {
                    if (img == null || img.sprite == null) continue;
                    var t = img.sprite.texture;
                    if (t == null || t.width <= 4 || t.height <= 4) continue;

                    string texN = UniversalTextureReplacer.CleanName(t.name);
                    if (string.IsNullOrEmpty(texN)) continue;

                    string rootN = (img.transform != null && img.transform.root != null) ? UniversalTextureReplacer.CleanName(img.transform.root.name) : "";
                    string line = $"Имя файла: {texN}@{rootN}_{t.width}x{t.height}.png | UI-Объект: {img.gameObject.name}";
                    if (printed.Add(line)) sb.AppendLine(line);
                }
                catch { }
            }

            // 3. Полноэкранные текстуры (UI.RawImage)
            sb.AppendLine();
            sb.AppendLine("--- [Полноэкранные текстуры (UI.RawImage)] ---");
            foreach (var raw in FindObjectsOfType<RawImage>())
            {
                try
                {
                    if (raw == null || raw.texture == null) continue;
                    var t = raw.texture;
                    if (t.width <= 4 || t.height <= 4) continue;

                    string texN = UniversalTextureReplacer.CleanName(t.name);
                    if (string.IsNullOrEmpty(texN)) continue;

                    string line = $"Текстура RawImage: {texN} ({t.width}x{t.height}) | Объект: {raw.gameObject.name}";
                    if (printed.Add(line)) sb.AppendLine(line);
                }
                catch { }
            }

            string dumpPath = Path.Combine(Paths.GameRootPath, "Mods", "scene_dump.txt");
            File.WriteAllText(dumpPath, sb.ToString(), Encoding.UTF8);
            log.LogInfo($"[ГОТОВО] Безопасный дамп сохранён в: {dumpPath}");
        }
        catch (Exception ex)
        {
            log.LogError($"Ошибка при создании дампа: {ex.Message}");
        }
    }
}
