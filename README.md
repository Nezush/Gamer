# 🌲 PixelFarm Survival

A 2.5D pixel-art sandbox survival game for Android, inspired by Stardew Valley + Terraria.

## 🎮 Features
| System | Details |
|---|---|
| **World Gen** | Perlin-noise terrain, caves, ores, trees, biomes |
| **Building** | Place & break blocks with hand-breaking animation |
| **Survival** | Health · Hunger · Stamina stats |
| **Crafting** | Table-based recipe system |
| **Combat** | Melee attacks, enemy AI (slimes + more) |
| **Day/Night** | Full sky cycle with dynamic lighting |
| **Save/Load** | JSON delta-save (only changed blocks) + auto-save |
| **Minimap** | Live texture-based minimap |
| **Mobile UI** | Virtual joystick, action buttons, pinch-to-zoom |

---

## 🛠 Setup (Unity)

### Requirements
- **Unity 2023.2 LTS** (URP template)
- **Android Build Support** module installed
- **TextMeshPro** (via Package Manager)
- **Universal RP** package

### Steps
1. Open Unity Hub → **Add project from disk** → select `/PixelFarm`
2. Switch platform: *File → Build Settings → Android → Switch Platform*
3. Install packages via Package Manager:
   - `com.unity.render-pipelines.universal`
   - `com.unity.textmeshpro`
4. Create the two scenes: **MainMenu** and **Game**
5. Add all scripts to the Game scene following the hierarchy below

### Scene Hierarchy (Game scene)
```
[GameManager]       → GameManager.cs
[WorldGenerator]    → WorldGenerator.cs
[ChunkRenderer]     → ChunkRenderer.cs
[DayNightCycle]     → DayNightCycle.cs
[SaveManager]       → SaveManager.cs
[CombatSystem]      → CombatSystem.cs

Player              → PlayerController.cs, Rigidbody2D, BoxCollider2D
  └── Sprite        → SpriteRenderer, Animator

Main Camera         → IsometricCamera.cs
  └── [DayNightCycle feeds sky color here]

Canvas (UI)
  ├── [MobileInputUI]
  ├── HUD
  │    ├── HealthBar
  │    ├── HungerBar
  │    ├── StaminaBar
  │    └── Hotbar
  ├── InventoryPanel
  ├── CraftingPanel
  ├── MinimapFrame   → MinimapRenderer.cs
  └── Toast
```

---

## 🔑 Keystore Setup

### Generate keystore
```bash
keytool -genkey -v \
  -keystore pixelfarm.keystore \
  -alias pixelfarm \
  -keyalg RSA -keysize 2048 \
  -validity 10000
```

### Add GitHub Secrets
Go to **Settings → Secrets and variables → Actions** in your repo and add:

| Secret | Value |
|---|---|
| `UNITY_LICENSE` | Contents of your `.ulf` file |
| `UNITY_EMAIL` | Your Unity account email |
| `UNITY_PASSWORD` | Your Unity account password |
| `ANDROID_KEYSTORE_BASE64` | `base64 -w0 pixelfarm.keystore` output |
| `ANDROID_KEYSTORE_PASS` | Keystore password |
| `ANDROID_KEY_ALIAS` | `pixelfarm` |
| `ANDROID_KEY_PASS` | Key password |

### Get Unity License
1. Push to main without the license first
2. Run the **Request Unity Activation File** workflow manually
3. Download the `.alf` file artifact
4. Upload to [license.unity3d.com](https://license.unity3d.com/manual)
5. Download the `.ulf` file and paste its contents into `UNITY_LICENSE` secret

---

## 🚀 CI/CD Pipeline

```
Push to main
      │
      ▼
 ┌──────────┐    ┌────────────┐    ┌─────────────┐
 │   Test   │───▶│ Build APK  │───▶│  Release    │
 │ EditMode │    │ + Sign APK │    │ GitHub Rel. │
 └──────────┘    └────────────┘    └─────────────┘
```

The APK is **automatically signed** with your keystore and uploaded as a GitHub Release asset on every push to `main`.

---

## 🎨 Adding Sprites
1. Import 16×16 pixel sprites into `Assets/Sprites/Blocks/`
2. Set **Pixels Per Unit = 16**, Filter Mode = **Point**
3. Assign in `ChunkRenderer.blockSprites[]` array (index = block ID)

Block ID reference:
```
0=Air  1=Grass  2=Dirt   3=Stone  4=Wood   5=Leaves
6=Sand 7=Water  8=IronOre 9=Coal  10=Planks 11=Crafting 12=Furnace
```

---

## 📱 Controls
| Action | Mobile | PC |
|---|---|---|
| Move | Left joystick | WASD / Arrow keys |
| Jump | Jump button | Space |
| Sprint | Sprint button | Shift |
| Break block | Hold Break button | Left mouse (hold) |
| Place block | Tap Place button | Right mouse |
| Inventory | E button | E |
| Craft | C button | C |
| Zoom | Pinch gesture | Scroll wheel |
| Pause | P button | Escape |
