# Character-System – Arbeitsstand

Branch `feature/charaktere` (abgezweigt von `feature/startbildschirm`, dessen Startbildschirm-Änderungen noch unversioniert
im Arbeitsbaum liegen). Nichts committet, nichts gepusht. Entscheidung #261, Statusbericht `Docs/STAND_2026-12-19c.md`.

## Entscheidungen (technisch)

- Blender läuft nicht als MCP-Server; die Modelle entstehen wie alle Modell-Kits des Projekts per Skript im
  Hintergrundmodus (`Tools/Blender/charaktere`, Blender 5.3.1 headless). Reproduzierbar, Renders als PNG zur Kontrolle.
- Koordinaten in den Skripten = Unity-Raum (x rechts, y oben, z vorn), Umrechnung `B()` aus `werkzeug_kit`.
- Ein Skinned Mesh je Charakter und LOD, Teile starr je Knochen gewichtet (überlappende Manschetten an den Gelenken,
  keine Löcher). Farben als Vertexfarben (Field Finish), wenige Materialplätze: Anzug, Leuchte, Visier, Rucksackinhalt, Glas.
- Gleiche Knochennamen für alle vier; jede FBX trägt ihre eigenen Clips (gleiche Animationsdefinition, eigene Proportionen),
  ein AnimatorController + AnimatorOverrideController je weiterer Figur.
- Pixelgesicht: eigener Shader auf dem Visier, Texture2D 16×10 (Point, keine Mipmaps) je Spieler über MaterialPropertyBlock,
  nur bei Änderung neu geschrieben. Auflösung an einer Stelle: `PixelFace.Width/Height`.
- Kosmetik profilbezogen in eigener Datei (nicht im Weltspielstand): Spielstände bleiben unverändert.
- Netz: eigenes Paket `look` (nur bei Beitritt und Übernehmen), kompakt kodiert (Palette + Indizes).

## Phasen

| Phase | Stand |
| --- | --- |
| 1 Analyse und Architektur | erledigt |
| 2 Orange modellieren | erledigt |
| 3 Sichtprüfung gegen die Vorlage | erledigt (`--compare`, Renders in `Docs/Art/Charaktere/blender`) |
| 4 Blau, Gelb, Grün | erledigt |
| 5 Rig und Animationen | erledigt (19 Clips inkl. Schwimmen, Fahren, Winken; eigener Bewegungsstil je Figur; `--clipcheck`: 0 Durchdringungen in allen Clips aller vier Figuren) |
| 6 Unity-Import, Prefabs | erledigt (`CharacterModelImport`, `CharacterAssetBuilder`) |
| 7 Pixelgesicht-Shader | erledigt (`SH_PixelFace`) |
| 8 Charakterauswahl, Editor | erledigt (`UI/CharacterScreen`, Titel und Inventar-Reiter) |
| 9 Rucksack, Gameplay | erledigt (`SH_CharacterPack`, `PackDisplay`, Werkzeug am `ToolSocket`) |
| 10 Mehrspieler | erledigt (`look`-Paket, `act`-Flags, Lobbyraum); über Steam ungetestet |
| 11 Speichern | erledigt (`CharacterProfile`) |
| 12 Tests, QA | erledigt (siehe unten) |

## Polygonzahlen (Dreiecke, gemessen in Unity nach dem Import)

| Figur | LOD0 | LOD1 | LOD2 |
| --- | --- | --- | --- |
| Orange | 11 800 | 4 000 | 1 400 |
| Blau | 11 800 | 4 000 | 1 399 |
| Gelb | 11 800 | 3 999 | 1 400 |
| Grün | 11 800 | 4 000 | 1 399 |

## Pfade

- Blender: `Tools/Blender/charaktere/` (`build_characters.py`, `char_specs.py`, `char_kit.py`, `char_anims.py`,
  `compare.py`, `clipcheck.py`, `blend/CH_Player_*.blend`, `manifest/*.json`)
- FBX: `Assets/_Game/Art/Models/Characters/CH_Player_{Orange,Blue,Yellow,Green}.fbx`
- Prefabs: `Assets/_Game/Prefabs/Characters/PF_PlayerCharacter_{Orange,Blue,Yellow,Green}.prefab`, `PF_CharacterPreview.prefab`
- Daten: `Assets/_Game/ScriptableObjects/Characters/CHR_*.asset`, `CharacterCatalog.asset`
- Materialien: `Assets/_Game/Art/Materials/Characters/MAT_CharacterVisor.mat`, `MAT_CharacterPack.mat`, `MAT_CharacterGlass.mat`
- Animator: `Assets/_Game/Art/Animations/Characters/AC_PlayerCharacter.controller`, `AOC_*.overrideController`, `AM_UpperBody.mask`
- Shader: `Assets/_Game/Art/Shaders/SH_PixelFace.shader`, `SH_CharacterPack.shader`, `SH_CharacterGlass.shader`
- Code: `Assets/_Game/Characters/`, `Assets/_Game/UI/CharacterScreen.cs`
- Renders und Screenshots: `Docs/Art/Charaktere/blender`, `Docs/Art/Charaktere/unity`

## Offene Probleme

- Ego-Sicht: Der lokale Spieler sieht weiter nur das Werkzeug (`FieldEquipment`), keine Handschuhe der Figur.
- Gesten: `Deliver` (Abladen) und `Interact` (Terminal, Werkstatt, Gebäude, Kapsel) laufen im Koop über `act`; andere
  E-Aktionen (Lift, Teleporter, Fahrzeug) zeigen keine Geste.
- Vorlage gegen Modell: leichte Abweichungen bleiben (dunkles Kniebändchen unter dem Polster sichtbar, Gurte etwas
  schmaler als auf der Vorlage, Gelbs Schulterpanzer etwas anders geformt).

## Tests

Siehe `Docs/STAND_2026-12-19c.md`.
