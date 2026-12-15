# Universal-Texture-Replacer-BepInEx6
Runtime 2D &amp; UI texture replacement plugin for Unity 6 / IL2CPP games (BepInEx 6)
# Universal Texture Replacer (BepInEx 6 IL2CPP)

A lightweight runtime texture replacement plugin for **Unity 6 / Unity 2022+ (IL2CPP)** games. Swap 2D character sprites, backgrounds, and UI overlays on the fly without repacking game archives (`.bundle` / `.assets`) or triggering Addressables integrity checks (`CRC32` and `Hash128`).

> 💡 **Note:** This plugin was **coded with AI assistance** to solve real-time texture modding on Unity 6 IL2CPP without dealing with broken bundle re-packers.

---

## ✨ Key Features

* **Zero-Flicker Instant Replacement:** Hooks directly into sprite assignment via `Harmony` (`SpriteRenderer.sprite` and `Image.sprite`) and applies custom textures using `MaterialPropertyBlock`. Original textures never flash on screen for even a single frame, while 2D bone animations (`SpriteSkin`) and physics remain completely intact.
* **2D & UI Support:** Works seamlessly with both world-space sprites (`SpriteRenderer`) and canvas overlays (`UnityEngine.UI.Image`).
* **Smart Conflict Resolution:** Prevents texture collisions when different scenes or characters share the same asset name by filtering via scene name, root object, sprite slice name, or exact pixel resolution.
* **Built-in Safe Asset Dumper (`F6`):** Press `F6` in any scene to export a full list of active textures, resolutions, and ready-to-use filenames directly to `Mods\scene_dump.txt`.
* **Native GDI+ PNG Loader:** Decodes PNGs directly via Windows `gdiplus.dll`, bypassing Unity 6 IL2CPP `ReadOnlySpan` restrictions.

---

## 📦 Installation

1. Install **[BepInEx 6 (IL2CPP x64)](https://bepinex.dev)** into your game's root directory and run the game once to generate the `BepInEx` folder structure.
2. Download the latest `BypassCRC.dll` from the **[Releases](../../releases)** page and place it inside:
   ```text
   <GameRoot>\BepInEx\plugins\BypassCRC.dll
   ```
3. Create a `Mods` folder in your game's root directory (next to the `.exe` file):
   ```text
   <GameRoot>\Mods\
   ```

---

## 🎨 How to Extract Original Textures for Editing

1. **Find the Texture Name In-Game:**
   * Launch the game, enter the target scene, and press **`F6`**.
   * Open the generated `<GameRoot>\Mods\scene_dump.txt` file to find the exact texture name and its dimensions (e.g., `Blake BelladonnaHeadFront` at `2048x2048`).
2. **Extract the Original Asset:**
   * Open **[UABEANext](https://github.com)** (or **AssetStudio**).
   * Click **File → Open** and load the game archives from `*_Data\StreamingAssets\aa\StandaloneWindows64\` (`.bundle` files) or `*_Data\` (`sharedassets*.assets` / `resources.assets`). *(Tip: You can select multiple `.bundle` files at once).*
   * Filter by **Texture2D** (`View → Search by name`) and locate the texture name from `scene_dump.txt`.
3. **Export and Edit:**
   * Select the asset and click **Plugins → Export texture** (UABEANext) or **Export → Selected assets** (AssetStudio) to save it as a `.png`.
   * Edit the texture in Photoshop, Krita, or Paint.NET, **preserving the exact original resolution and alpha transparency**.

---

## 🚀 Usage & Naming Rules

Place your edited `.png` files anywhere inside `<GameRoot>\Mods\` (subfolders are supported). The plugin matches files using the following priority order (from most specific to general):

| Priority | Filename Pattern | Example | Behavior |
| :--- | :--- | :--- | :--- |
| **1** | `Texture@RootObject_WidthxHeight.png` | `OutfitTex@HeroCharacter_1024x512.png` | Replaces only on a specific root object with matching resolution. |
| **2** | `Texture@SceneName_WidthxHeight.png` | `OutfitTex@MainScene_1024x512.png` | Replaces only inside a specific scene with matching resolution. |
| **3** | `Texture@SceneName_RootObject.png` | `OutfitTex@MainScene_HeroCharacter.png` | Replaces on a specific object inside a specific scene. |
| **4** | `Texture@SceneName.png` | `Background@BedroomScene.png` | Replaces inside a specific scene regardless of size. |
| **5** | `Texture@RootObject.png` | `BodyTex@HeroCharacter.png` | Replaces on a specific root object across all scenes. |
| **6** | `Texture#SpriteName_WidthxHeight.png` | `Atlas#HeadSlice_2048x2048.png` | Targets a specific sprite slice inside an atlas. |
| **7** | `Texture_WidthxHeight.png` | `Overlay_1920x1080.png` | Global replacement for textures matching both name and size. |
| **8** | `Texture.png` | `CharacterHeadFront.png` | Global replacement across the entire game. |

---

## 🛠️ Building from Source

1. Ensure you have **.NET 6.0 SDK** installed.
2. Point the `<Reference>` paths in `BypassCRC.csproj` to your game's `BepInEx\interop\` and `BepInEx\core\` assemblies (`Il2CppInterop.Runtime.dll`, `UnityEngine.CoreModule.dll`, `UnityEngine.UI.dll`, `0Harmony.dll`, `BepInEx.Unity.IL2CPP.dll`).
3. Run:
   ```bash
   dotnet build -c Release
   ```

---

## ⚠️ Compatibility & Limitations

* **Supported:** Windows x64 games built with **Unity 6** or **Unity 2022.3+ (IL2CPP)** using standard `SpriteRenderer` or `UnityEngine.UI.Image` components.
* **Not Supported:** Mono builds (use BepInEx 5 instead), 3D `MeshRenderer` / `SkinnedMeshRenderer` materials, Spine/Live2D custom shaders, or games protected by kernel-level anti-cheats.
