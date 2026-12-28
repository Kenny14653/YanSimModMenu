# Custom items (looks and abilities)

You can put your own 3D item on any weapon in the game: make it in Unity, build it into a file the
game can load, and choose which weapon it replaces. The weapon keeps everything else: picking it up,
killing with it, blood and evidence. Only its look changes, plus any abilities you give it.

## What you need
- **Unity 6000.2.8f1** (the same version the game uses), installed with Unity Hub. Any 3D project
  using the Built-in render pipeline works.
- The two scripts in `unity/Assets/Editor` from this repo, copied into your project's `Assets/Editor` folder.
  They add a **Yan Sim** menu to Unity.

## Making an item
1. Put your item in `Assets/Items` as a prefab. It should point along **+Z** (blade or tip forward);
   size doesn't matter much, because the mod resizes it to fit the weapon.
2. Select the prefab and, at the bottom of the Inspector, set **AssetBundle** to `yansimitems`.
3. Click **Yan Sim > Build Item Bundles**. It builds `yansimitems` and copies it into
   `BepInEx\config\CustomItems` in the game folder (set it once with **Yan Sim > Set Game Folder...**).
4. In the game, press **Reload items** on the mod menu's Weapons tab, or restart.

**Yan Sim > Make Smooth Training Blade** builds an example knife (curved blade, bolster, handle and rivets)
so you can see how an item is put together.

## items.json
`BepInEx\config\CustomItems\items.json` decides which item goes on which weapon. The mod writes an
example the first time it runs.

```json
{
  "items": [
    {
      "id": "training_blade",
      "prefab": "TrainingBlade",
      "replaces": "Knife",
      "enabled": true,
      "fit": true,
      "offset": [0, 0, 0],
      "rotation": [0, 0, 0],
      "scale": 1,
      "abilities": ["self_clean", "no_blood_on_you"]
    }
  ]
}
```

| Setting | What it does |
|---|---|
| `prefab` | The prefab's name in Unity. |
| `replaces` | Which weapons get it: a weapon name (`Knife`), an object name (`KitchenKnife`, only that one), or a weapon ID number. `weapons.txt` next to it lists all three for every weapon in the scene you were last in. |
| `fit` | Turn and resize your item to match the original weapon automatically. |
| `offset`, `rotation`, `scale` | Fine-tuning after fitting: metres, degrees, and a size multiplier. |
| `enabled` | `false` switches the entry off. |
| `abilities` | See below. |

## Abilities
| Ability | What it does |
|---|---|
| `self_clean` | 2 seconds after the weapon gets bloody, it cleans itself the way washing it at a sink does. Fingerprints stay. |
| `no_blood_on_you` | While Yandere-chan holds it, she doesn't get bloody. |

Kill methods (Burning, Electrocution and the other Life Note deaths) work with every weapon and are switched with **L**; see the README.
