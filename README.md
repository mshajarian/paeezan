# TrickyRing

TrickyRing is a Unity 6 orbit game. Switch lanes to collect stars and avoid hazards, then spend the coins you earn on themes and powerups.

## Unity versions and branches

| Branch | Unity version |
| --- | --- |
| `main` (default) | Unity 6000.0.58f2 |
| Alternative branch | Unity 6000.6.6f1 |

The default `main` branch uses Unity 6000.0.58f2. A separate branch is available for Unity 6000.6.6f1.

Make sure to use the correct Unity Editor version for your selected branch to avoid compatibility issues.

## Open and play

1. Checkout the branch corresponding to your Unity version.
2. In Unity Hub, add this project folder and open it with the corresponding Unity Editor version. [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)
3. Open `Scene_Splash` and press Play. On first launch, enter and save a player name when prompted. [Scene_Splash.unity](Assets/Scenes/Scene_Splash.unity)
4. Select **Home → Start**. Tap the playfield or click with the mouse to switch between the inner and outer lanes. Use the HUD buttons to activate powerups.

Each star is worth 1,000 base points and earns one coin when you finish the run. You have one second of automatic protection at every start. During a run, **Shield** protects against one hit after that protection wears off, and **Double Score** doubles star points for ten seconds. Activating either spends one item. At game over you can retry, return to Menu, or share a screenshot on supported devices. Leaderboard ranks your saved best against scores generated locally.

## Shop and saves

Buy powerups in the Shop and activate them from the gameplay HUD. Buying a theme unlocks it. Use **Equip** to select one player theme for the ball and one world theme for the ring and background. Classic is always owned in both categories. The Shop shows a message if you cannot afford an item.

The Shop’s **Free test coin** button adds one coin per tap and saves it immediately. Set `allowFreeTestCoin` to `false` in the catalog to hide the button. Your coin balance, owned themes, equipment, unused powerups, player name, and best score persist locally between sessions. Closing the app mid-run forfeits unbanked coins.

## Edit the catalog

Edit `ShopCatalogConfig.asset` in the UI configs’ `Resources/Shop` folder to change sections, item IDs, categories, prices, bundle quantities, sale availability, ordering, icons, and theme colors in the Unity Inspector. Keep IDs stable. The asset is the default catalog source and ships in Android builds. Click **Overwrite ShopCatalog.json from this asset** in its Inspector to export the current catalog and update icon mappings. Set **Use JSON Catalog** on the asset to use that JSON instead. New powerup effects also need runtime and HUD code.

[ShopCatalogConfig.asset](Assets/ScriptableObjects/ScriptableObject_UIConfigs/Resources/Shop/ShopCatalogConfig.asset) · [ShopCatalog.json](Assets/ScriptableObjects/ScriptableObject_UIConfigs/Resources/Shop/ShopCatalog.json) · [ShopVisuals.asset](Assets/ScriptableObjects/ScriptableObject_UIConfigs/Resources/Shop/ShopVisuals.asset)

See [ARCHITECTURE.md](ARCHITECTURE.md) for the code and asset boundaries.