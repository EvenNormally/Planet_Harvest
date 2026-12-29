# Spielfiguren: Formen (im Spiel seit #574)

Fünf Figuren im Plattenanzug (`panzer.py`, Entscheidungen #572 und #573): **Rot, Orange, Blau, Gelb, Gruen**. Farben, Statur,
Ausrüstung (`gear`) und Temperament stehen in `wesen.py`; gemeinsame Teile und das Skelett in `figur.py`.

```
B=/Applications/Blender.app/Contents/MacOS/Blender
$B -b --factory-startup --python bau.py -- --figur Rot --fein 1.15 --clips --pruefung --blend Figur_Rot.blend --bilder vorn,schraeg,seite,hinten,helm
$B -b --factory-startup --python gruppe.py -- bild $PWD/out/Gruppe.png   # alle fünf, braucht die Enddateien
$B -b out/Rot.fern.blend --python film.py -- bild Gehen:1            # Einzelbilder nach out/film
$B -b --factory-startup --python film.py -- film ZIEL.mp4 Gehen:3    # Bilder zu MP4
```

`--fein` 1.0 ist die feinste Stufe, 1.8 reicht für Prüfungen. `--nah Clip:Bild:Knochen:x/y/z` rendert ein Gelenk aus der Nähe.

- **Clips** (30 Bilder/s): Stehen, Gehen, Rennen, Springen, Winken, Aufheben. Skelett wie die Spielfiguren, zusätzlich `Fingers_*`,
  `Thumb_*` und `Knee_*`.
- **`--pruefung`** misst Sohlen im Boden, schnellste Gelenkdrehung und Durchdringung (Handschuhe, Platten, Behälter, Helm, Stiefel).
- **Gebrauchsspuren:** `stoffe.worn` (Blender-Knoten, Attribut `edge` = Kante/Fuge); Menge je Material in `panzer.materials`
  (`chips`, `amount`, `dust`). Für Unity müssen sie gebacken oder im Shader nachgebaut werden.
- **Ins Spiel:** `spiel.py` (aufgerufen von `../charaktere/build_characters.py`) reduziert, backt und exportiert. Die sechs Clips oben sind nur
  für Bilder und Film; die Clips des Spiels stehen in `../charaktere/char_anims.py`.
