# Mini projet Fruit Ninja VR — Part 2
## Gestion des ressources et optimisation mémoire
ST2VAAS | S9 Majeure T2IA | 2026-2027

**Membres du groupe :** [Nom Prénom – Nom Prénom]
**Dépôt GitHub :** https://github.com/Quivenn/FruitNinjaVRMiniProjet_ModelisationEtOptimisation3D
**Version de référence Part 1 :** commit `3be137e` (avant pooling et Addressables)

> Brouillon. Les passages entre crochets sont à compléter après les tests sur casque et les mesures au Profiler.

---

## 1. Point de départ

À la fin de la Part 1, chaque objet lancé était créé par `Instantiate` puis détruit par `Destroy(obj, 1,5 s)`. Les effets de jus et d'explosion suivaient le même schéma. Sur une partie de 60 s, cela fait environ 60 à 90 créations et destructions de fruits et de bombes, plus une par coupe pour le jus. Ces appels allouent de la mémoire gérée et finissent par déclencher le ramasse-miettes (GC), ce qui provoque des à-coups visibles dans le casque.

Seule optimisation déjà présente : le pool des morceaux de fruits coupés (`FruitPiecePool`, TP précédent). Nous l'avons conservé tel quel (voir 2.4).

Les règles de jeu sont inchangées : 1 point par fruit, 5 par fruit bonus, −3 et nettoyage des fruits en vol pour une bombe, 60 s par partie, meilleur score en PlayerPrefs.

## 2. Object Pooling

### 2.1 Organisation des pools (Task 1)

`PoolManager` tient un `UnityEngine.Pool.ObjectPool<GameObject>` par prefab, soit 15 pools : 10 fruits, le fruit bonus, la bombe, le jus et l'explosion. La règle est la même pour tous :

1. `Spawn(prefab, position, rotation)` prend une instance inactive de ce prefab. Il n'en crée une que si aucune n'est libre.
2. Après une coupe, une explosion, la fin de la durée de vie (sortie de la zone de jeu) ou le nettoyage provoqué par une bombe, l'objet retourne au pool (`PooledObject.Release` ou `ReleaseAfter`). Il est désactivé, pas détruit.
3. La **destruction définitive** est une opération séparée (`DestroyPool`, `DestroyAllPools`). Elle détruit les instances actives et inactives d'un prefab quand celui-ci ne sert plus : fin de scène, retour au menu, libération d'un prefab Addressables.
4. Chaque pool garde au plus 32 instances inactives (`maxSizePerPool`). Au-delà, l'objet rendu est détruit.

**Stock initial**, créé au chargement de la scène et non pendant la partie :

| Pool | Stock | Justification |
|---|---|---|
| Chaque fruit (×10) | 2 | Une vague lance 1 à 3 objets toutes les ~1,5 s et chacun vit 1,5 s : au plus ~6 objets en vol, répartis au hasard sur 10 fruits. Deux exemplaires du même fruit en vol est rare, trois très rare. |
| Fruit bonus | 2 | 10 % des tirages. |
| Bombe | 2 | 15 % des tirages. |
| Jus | 6 | Deux sabres et des vagues de 3 fruits : jusqu'à ~6 jus visibles en même temps (durée ≈ 1,5 s). |
| Explosion | 2 | Le fruit de départ et une bombe. L'explosion dure ≈ 15 s à cause de son système racine. |

Si le stock est dépassé, le pool crée une instance de plus. Elle est gardée pour la suite : le stock s'ajuste tout seul au pic réel de la partie.

### 2.2 Réinitialisation à chaque réactivation

`PooledObject` relève l'état d'origine de l'instance une seule fois, à sa création. Il le restaure ensuite à chaque sortie du pool :

| Élément | Remise à zéro |
|---|---|
| Position, rotation, échelle | Placées avant l'activation, échelle d'origine restaurée |
| Rigidbody | `position` et `rotation` recalées, vitesses linéaire et angulaire à zéro, `WakeUp` |
| Collisions | Chaque collider retrouve son état `enabled` d'origine |
| Apparence | Couleur de départ des particules restaurée (le jus est teinté selon le fruit à chaque coupe) |
| Effets | `Stop(StopEmittingAndClear)` puis `Play` : aucune particule de l'utilisation précédente |
| Gameplay | Via `IPoolable` : `SpawnedItem` remet `Resolved` à faux, puis le spawner fixe le type et la valeur ; `FruitRotation` réapplique un couple aléatoire (son `Start` n'est appelé qu'une fois) |
| Durée de vie | Minuteur `ReleaseAfter` annulé, puis réarmé par le spawner |

### 2.3 Vérifications du score

- **Fruit touché par les deux sabres :** `SpawnedItem.TryResolve()` ne renvoie vrai qu'une fois par vie de l'objet. Le premier sabre compte le fruit et le rend au pool, le second le trouve déjà résolu et l'ignore.
- **Bombe :** même mécanisme, donc une seule pénalité et une seule explosion.
- **Référence périmée :** l'ancien délai de 0,15 s du sabre (un `HashSet` de GameObjects) pouvait bloquer la vie suivante d'une instance réutilisée. Il ne sert plus que pour le fruit de départ, qui n'est pas poolé.
- **Valeur du fruit bonus :** elle est portée par `SpawnedItem.points` et non plus par un ensemble d'objets dorés, qu'il fallait purger à chaque réutilisation.

Tests réalisés : [à compléter — par ex. 5 parties successives sans retour au menu, coupes avec les deux sabres en même temps, bombe touchée par les deux sabres, score attendu = score affiché ; rapport `[Pool]` de fin de partie copié ci-dessous].

```
[coller ici le rapport [Pool] affiché en console à la fin d'une partie]
```

### 2.4 Effets temporaires (Task 2)

Les prefabs complets de jus et d'explosion sont poolés, avec tous leurs Particle Systems enfants. Au déclenchement : récupération d'une instance libre, placement, remise à zéro des particules et relance. Le retour au pool est programmé à la durée de l'effet, calculée une fois par prefab (`startDelay + duration + startLifetime` maximum).

**Morceaux de fruits :** ils étaient déjà poolés (`FruitPiecePool`, 24 morceaux préremplis, dissolution puis retour au pool). EzySlice crée un maillage neuf à chaque coupe. Le pool réutilise le GameObject, le Rigidbody, le collider et l'instance de matériau, et détruit le maillage au retour du morceau. Nous n'avons pas changé la mécanique de découpe.

## 3. Addressables (Task 3)

### 3.1 Variantes et groupes

Les variantes sont créées par `Tools > Part 2 > 1` sous forme de **Prefab Variants** des effets de la Part 1, dans `Assets/Prefabs/Platform` :

| Paramètre | PCVR | Quest |
|---|---|---|
| Max Particles | référence Part 1 (jus 1000 ; explosion 500/40/500) | × 0,4 |
| Émission (rate et bursts) | référence | × 0,4 |
| Start Lifetime | référence | × 0,7 |
| Collision, Lights, Trails, Noise | tels que Part 1 (désactivés) | forcés à désactivé |
| Ombres des particules | désactivées | désactivées |

| Groupe | Adresses | Labels |
|---|---|---|
| FX_PCVR | `FX_FruitJuice_PCVR`, `FX_BombExplosion_PCVR` | PCVR, FX |
| FX_Quest | `FX_FruitJuice_Quest`, `FX_BombExplosion_Quest` | Quest, FX |
| Decor_PCVR | `Decor_Environment_PCVR` | PCVR, Decor |
| Decor_Quest | `Decor_Environment_Quest` | Quest, Decor |

Chaque groupe est en *Pack Together*, avec des chemins locaux (contenu livré dans le build).

### 3.2 Sélection de la variante

`PlatformAssetLoader` détermine la plateforme à la compilation : `UNITY_ANDROID` donne Quest, sinon PCVR. Dans l'éditeur, c'est donc la cible active qui décide, et le champ `Platform` permet de forcer l'une ou l'autre. Le loader construit ensuite l'adresse `clé_PCVR` ou `clé_Quest`.

### 3.3 Cycle chargement → utilisation → libération

1. **Chargement** (au démarrage de la scène) : deux `LoadAssetAsync<GameObject>` lancés en même temps. On attend leur fin et on vérifie `Status == Succeeded`.
2. **Utilisation** : les prefabs chargés remplissent les pools (`Prewarm`). Les sabres prennent l'effet chez le loader, et aucune instanciation n'a lieu pendant la partie.
3. **Libération** (retour au menu, fin de scène) : `DestroyPool` détruit d'abord tous les clones, actifs et inactifs. Les handles sont libérés ensuite par `Addressables.Release`. Tant qu'un clone existe, même inactif dans un pool, le handle reste tenu.
4. **Échec du chargement** : erreur explicite en console, et le jeu reste jouable sans l'effet. Coupes, score et bombes fonctionnent. Ce cas se teste avec `Simulate Load Failure`.

Les sabres ne référencent plus les prefabs FX d'origine. Sans ce changement, la scène chargerait ces prefabs en mémoire avec elle, en plus de la variante Addressables.

## 4. Prefab supplémentaire : le décor (Task 4)

**Choix :** le décor (`ENVIRONMENT`, SimpleNaturePack : arbres, rochers, sol, herbes, fleurs, champignons, branches). C'est la plus grosse partie de la scène en nombre d'objets (la scène compte 300 instances de prefabs, presque toutes dans le décor). Sur un GPU mobile, ce qui coûte, ce sont les draw calls et le surdessin des petits éléments, pas la logique de jeu. Le décor ne touche ni aux fruits, ni aux sabres, ni aux règles : interactions et gameplay sont identiques dans les deux versions.

| | PCVR | Quest |
|---|---|---|
| Contenu | décor complet de la Part 1 | sans Grass, Flowers, Mushroom, Branch |
| Ombres projetées / reçues | oui | non |
| Instances supprimées | — | [nombre affiché par l'étape 2 en console] |

Le décor est retiré de la scène. Le loader le charge par Addressables (`Decor_Environment_<plateforme>`) et l'instancie une fois. Il est libéré comme les FX : l'instance est détruite, puis le handle libéré.

**Contenu du build ≠ contenu chargé.** Le nom d'un groupe ne filtre rien.
- *Contenu du build :* avant chaque build du player, `Part2AddressablesPlatformFilter` (callbackOrder −100, avant celui d'Addressables qui vaut 1) coche `Include In Build` sur les groupes `*_PCVR` pour Windows et `*_Quest` pour Android. Les autres sont exclus du contenu généré.
- *Contenu chargé en mémoire :* seules les adresses demandées par le loader sont chargées.

Vérification : [captures de l'Addressables Report / Build Layout montrant les bundles présents dans chaque build, et du Memory Profiler montrant les assets chargés].

## 5. Mesures Part 1 / Part 2 (Task 5)

### 5.1 Protocole

- **Matériel :** [PC : CPU / GPU / RAM — casque PCVR] ; [Meta Quest 2/3, version du système].
- **Logiciels :** Unity 6000.4.2f1, URP 17.4.0, OpenXR 1.16.1, XR Interaction Toolkit 3.4.1, Addressables 2.9.1.
- **Builds :** Development Build + Autoconnect Profiler. Mêmes réglages graphiques (PC_RPAsset / Mobile_RPAsset) dans les deux versions.
- **Part 1 :** build du commit `3be137e`. **Part 2 :** build de la version finale.
- **Séquence :** lancer l'application, attendre 10 s, couper le fruit de départ, jouer la partie complète de 60 s en coupant le plus de fruits possible et au moins 2 bombes, puis revenir au menu. Répéter 3 parties.
- **Fenêtres de mesure :** (a) chargement initial, de l'ouverture de la scène à la fin du préremplissage ; (b) partie, de 10 à 50 s.
- Les mesures en **éditeur** et en **build sur appareil** sont présentées séparément. Seules les secondes servent à conclure.

### 5.2 Résultats

| Indicateur | Unité | Part 1 | Part 2 | Écart |
|---|---|---|---|---|
| Temps CPU moyen par frame (partie) | ms | [ ] | [ ] | [ ] |
| Pic de durée de frame (partie) | ms | [ ] | [ ] | [ ] |
| Saccades observées (frames > budget 11,1 / 13,9 ms) | nombre | [ ] | [ ] | [ ] |
| GC Alloc par frame lors d'une coupe | octets | [ ] | [ ] | [ ] |
| Collectes GC pendant la partie | nombre | [ ] | [ ] | [ ] |
| Mémoire Unity totale (Total Reserved / Used) après chargement | Mo | [ ] | [ ] | [ ] |
| Même mesure après 3 parties + 3 retours au menu | Mo | [ ] | [ ] | [ ] |
| Instances créées sur une partie (fruits + bombes + FX) | nombre | ≈ [ ] | [rapport Pool] | |
| Instances actives / inactives en fin de partie | nombre | — | [ ] / [ ] | |
| Durée du chargement initial | ms | [ ] | [log Addressables] | |

[Captures du Profiler : CPU Usage pendant une coupe, Memory (GC Alloc), Memory Profiler (snapshots Part 1 / Part 2).]

### 5.3 Retours au menu

Un retour au menu (bouton B ou touche M) recharge la scène. Les pools détruisent toutes leurs instances, le loader libère ses handles, puis la nouvelle scène recharge et préremplit les pools. [Vérifier : le nombre d'objets et la mémoire reviennent au même niveau après chaque retour, sans croissance d'un cycle à l'autre.]

Ressources gardées pendant une partie : les prefabs FX et le décor de la plateforme (handles Addressables), le stock des pools et le pool des morceaux. Toutes sont libérées au retour au menu.

### 5.4 Interprétation

[À rédiger d'après les chiffres. Points attendus :]
- Le pooling **garde davantage de mémoire** : environ 30 objets inactifs sont maintenus en permanence. En échange, les allocations pendant la partie disparaissent presque, comme les collectes GC et les à-coups qui en découlent.
- Ce qui alloue encore : le maillage créé par EzySlice à chaque coupe (inévitable sans changer la découpe) et le `WaitForSeconds` du spawner (une allocation par vague).
- Les variantes Quest réduisent le nombre de particules et de draw calls du décor. Le gain se lit surtout côté GPU (Frame Timing), pas dans le temps CPU.
- Mesures indisponibles ou tests non réalisés : [à lister].

## 6. Tests PCVR et Quest, difficultés, limites

| Test | PCVR | Quest |
|---|---|---|
| Bonne variante FX chargée (log `[Addressables] Chargé : …`) | [ ] | [ ] |
| Bonne variante du décor | [ ] | [ ] |
| Échec simulé : jeu jouable, erreur claire | [ ] | [ ] |
| 5 parties successives, score correct | [ ] | [ ] |
| 3 retours au menu, mémoire stable | [ ] | [ ] |

**Difficultés et solutions :**
- Effets d'origine encore référencés par les sabres : ils auraient été chargés en double. Les références ont été retirées.
- Double comptage possible avec deux sabres, et délai de 0,15 s conservé sur une instance réutilisée : remplacés par `SpawnedItem.Resolved`.
- Couleur du jus héritée de la coupe précédente : couleur d'origine restaurée à chaque sortie du pool.
- [autres]

**Limites restantes :**
- Les maillages EzySlice sont toujours créés à chaque coupe.
- Le décor instancié à l'exécution ne peut pas profiter du static batching. Ce n'est pas une perte : aucun objet de la scène Part 1 n'était marqué statique.
- Il n'y a pas de vrai menu : le « retour au menu » recharge la scène.
