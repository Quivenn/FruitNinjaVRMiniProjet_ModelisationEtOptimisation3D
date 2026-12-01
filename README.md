# FruitNinjaVRMiniProjet_ModelisationEtOptimisation3D

Fruit Ninja VR (Unity 6000.4.2f1, URP 17.4, OpenXR) — PCVR Windows et Meta Quest autonome.

- **Scène de démarrage** : `Assets/Scenes/MainScene.unity` (index 0 des Build Profiles).
- **Jouer** : couper le fruit de départ lance une partie de 60 s. Hors partie : `A` / touche `R` fait réapparaître le fruit de départ, `B` / touche `M` revient au menu (rechargement de la scène).

## Part 2 — Pooling et Addressables

### Scripts
| Fichier | Rôle |
|---|---|
| `Assets/Scripts/Pooling/PoolManager.cs` | Un `ObjectPool` par prefab (fruits, fruit bonus, bombe, FX). Préremplissage, retour au pool, destruction définitive, statistiques. |
| `Assets/Scripts/Pooling/PooledObject.cs` | Remise à zéro de l'instance à chaque sortie (transform, Rigidbody, collisions, particules, couleur) et retour différé (`ReleaseAfter`). |
| `Assets/Scripts/Pooling/IPoolable.cs` | Rappels pour les composants de gameplay (`SpawnedItem`, `FruitRotation`). |
| `Assets/Scripts/SpawnedItem.cs` | Type, valeur et état de résolution : un fruit n'est compté qu'une fois, une bombe ne pénalise qu'une fois. |
| `Assets/Scripts/Addressables/PlatformAssetLoader.cs` | Charge les variantes PCVR ou Quest (FX + décor), remplit les pools, libère les handles en fin de scène. |
| `Assets/Editor/Part2Setup.cs` | Menu `Tools > Part 2` : variantes, groupes Addressables, filtrage par plateforme. |

### Mise en place (une seule fois, `MainScene` ouverte)
1. `Tools > Part 2 > 1. Créer les variantes FX PCVR et Quest`
2. `Tools > Part 2 > 2. Créer les variantes du décor PCVR et Quest`
3. `Tools > Part 2 > 3. Configurer les groupes Addressables`
4. Sauvegarder la scène (Ctrl+S).

Groupes créés : `FX_PCVR`, `FX_Quest`, `Decor_PCVR`, `Decor_Quest`. Adresses : `FX_FruitJuice_<PCVR|Quest>`, `FX_BombExplosion_<PCVR|Quest>`, `Decor_Environment_<PCVR|Quest>`. Labels : `PCVR`, `Quest`, `FX`, `Decor`.

### Générer le contenu Addressables et les builds
- Le contenu est généré automatiquement à chaque build du player (`Build Addressables on Player Build` activé). Juste avant, `Part2AddressablesPlatformFilter` n'inclut que les groupes `*_PCVR` (Windows) ou `*_Quest` (Android).
- Pour le générer à la main : basculer la plateforme dans `File > Build Profiles`, puis `Tools > Part 2 > 4. Générer le contenu Addressables (plateforme active)`.
- **Windows PCVR** : Build Profile Windows, `Build`.
- **Quest** : Build Profile Android (Meta Quest), `Build` ou `Build And Run`.
- Test dans l'éditeur : `Window > Asset Management > Addressables > Groups`, Play Mode Script `Use Asset Database` (rapide) ou `Use Existing Build` (comme en build, après l'étape 4). Le champ `Platform` du `PlatformAssetLoader` force PCVR ou Quest ; `Simulate Load Failure` teste le cas d'échec.
